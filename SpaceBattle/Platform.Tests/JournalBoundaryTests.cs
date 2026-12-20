using Adapters.Execution;
using Platform.Contracts;
using System.Text.Json.Nodes;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    [Fact]
    public async Task Missing_or_empty_journal_rejects_recovery_without_a_failed_entry()
    {
        var store = new MemoryStore();
        await using var target = Start(store, Second);
        Assert.Equal(Failure.Conflict, (await target.Invoke("alice", Pay(1))).Error);
        Assert.Throws<Rejection>(() => target.Resume("operator", Guid.NewGuid()));
        store.Transact<bool>(Key, _ => (true, new Journal
        {
            Address = Key, Owner = Second, State = "{}", Package = "v1", Quarantined = true
        }));
        Assert.Throws<Rejection>(() => target.Resume("operator", Guid.NewGuid()));
    }

    [Fact]
    public void Application_catalogs_require_a_collection_of_operations()
    {
        Assert.Throws<ArgumentNullException>("operations", () => new Applications.Ledger.Ledger(null!));
        Assert.Throws<ArgumentNullException>("operations", () => new Applications.Tickets.Tickets(null!));
    }

    [Fact]
    public async Task Corrupt_snapshot_cannot_replace_the_live_journal()
    {
        await using var api = Start(new MemoryStore());
        await Seed(api);
        Journal Current() => api.Export("operator");
        var before = Wire.Hash(Current());

        void Reject(Action<Journal> damage)
        {
            var snapshot = Current();
            damage(snapshot);
            Assert.Throws<InvalidDataException>(() => api.Restore("operator", snapshot));
            Assert.Equal(before, Wire.Hash(Current()));
        }

        Reject(j => j.Version = -1);
        Reject(j => j.Version++);
        Reject(j => j.State = "{}");
        Reject(j => j.Entries.Add(j.Entries[0]));
        Reject(j => j.Entries[0] = j.Entries[0] with { Fingerprint = "invalid" });
        Reject(j => j.Entries[0] = j.Entries[0] with { Result = null });
        Reject(j => j.Entries[0] = j.Entries[0] with { Result = j.Entries[1].Result });
        Reject(j => j.Entries[0] = j.Entries[0] with { Result = j.Entries[0].Result! with { Pending = true } });
        Reject(j => j.Entries[0] = j.Entries[0] with { Result = j.Entries[0].Result! with { Value = "forged" } });
        Reject(j => j.Entries[0] = j.Entries[0] with { Result = j.Entries[0].Result! with { Error = Failure.Internal } });
        await Balances(api, 10000, 0);
    }

    [Fact]
    public async Task Invalid_transfer_arguments_and_retries_preserve_the_prepared_move()
    {
        await using var api = Start(new MemoryStore());
        var id = Guid.NewGuid();
        Assert.Throws<Rejection>(() => api.Export("operator"));
        Assert.Throws<Rejection>(() => api.Prepare("operator", id, Second.Node));
        Assert.Throws<Rejection>(() => api.Cancel("operator", id));
        await Seed(api);
        var original = api.Export("operator");
        foreach (var target in new[] { " ", First.Node })
            Assert.Equal(Failure.InvalidInput, Assert.Throws<Rejection>(() => api.Prepare("operator", id, target)).Reason);
        Assert.Throws<Rejection>(() => api.Prepare("operator", Guid.Empty, Second.Node));
        var move = api.Prepare("operator", id, Second.Node);
        Assert.Equal(move, api.Prepare("operator", id, Second.Node));
        Assert.Throws<Rejection>(() => api.Prepare("operator", id, "third"));
        Assert.Throws<Rejection>(() => api.Prepare("operator", Guid.NewGuid(), Second.Node));
        Assert.Throws<Rejection>(() => api.Restore("operator", original));
        Assert.Throws<Rejection>(() => api.ValidateSnapshot("operator", api.Export("operator")));
        Assert.Equal(move, api.Export("operator").Preparing);
        Assert.Throws<Rejection>(() => api.Cancel("operator", Guid.NewGuid()));
        api.Cancel("operator", id);
        original.CanceledTransfers = [id];
        Assert.Equal(Wire.Hash(original), Wire.Hash(api.Export("operator")));
        Assert.Throws<Rejection>(() => api.Cancel("operator", Guid.NewGuid()));
    }

    [Fact]
    public async Task Legacy_reader_rejects_each_incompatible_header_before_restore()
    {
        await using var api = Start(new MemoryStore());
        await Seed(api);
        var path = Path.Combine(_directory, "legacy");
        var codec = new JsonCheckpoint();
        Checkpoints.Save(path, api.Export("operator"), codec);
        var original = File.ReadAllText(path);

        void Reject(Action<JsonNode> edit)
        {
            var document = JsonNode.Parse(original)!;
            edit(document);
            document["Checksum"] = Wire.Hash(document["Section"]!);
            File.WriteAllText(path, document.ToJsonString());
            Assert.Throws<InvalidDataException>(() => Checkpoints.Read(path, codec));
        }

        Reject(doc => doc["Platform"] = 2);
        Reject(doc => doc["Position"] = 0);
        Reject(doc => doc["Section"]!["Module"] = "foreign");
        Reject(doc => doc["Section"]!["Name"] = "other");
        Reject(doc => doc["Section"]!["Required"] = false);
        Reject(doc => doc["Section"]!["Schema"] = 2);
        var altered = JsonNode.Parse(original)!;
        altered["Checksum"] = "tampered";
        File.WriteAllText(path, altered.ToJsonString());
        Assert.Throws<InvalidDataException>(() => Checkpoints.Read(path, codec));
    }

    [Fact]
    public async Task Invalid_requests_and_unauthorized_queries_leave_no_receipt()
    {
        await using var api = Start(new MemoryStore());
        await Seed(api);
        var pay = Pay(1);
        var before = Wire.Hash(api.Export("operator"));
        foreach (var request in new[] { pay with { Arguments = null! }, pay with { Arguments = new string(' ', 65537) },
                     pay with { Arguments = "null" }, pay with { Name = " " } })
            Assert.Equal(Failure.InvalidInput, (await api.Invoke("alice", request)).Error);
        Assert.Equal(Failure.UnknownCommand, (await api.Invoke("alice", pay with { Schema = 2 })).Error);
        Assert.Equal(Failure.InvalidInput, (await api.Invoke(" ", pay)).Error);
        Assert.Equal(Failure.Forbidden, (await api.Invoke("bob", Cmd("GetBalance", new Applications.Ledger.Account("A")))).Error);
        Assert.Equal(Failure.Forbidden, (await api.Invoke("alice", new Request(pay.Id, "GetOperation", "{}"))).Error);
        Assert.Equal(before, Wire.Hash(api.Export("operator")));
    }

    private sealed class FailingJournal(Exception failure) : IJournalStore
    {
        public bool Durable => false;
        public int Attempts { get; private set; }

        public T Transact<T>(Address address, Func<Journal?, (T Result, Journal? Save)> action)
        {
            Attempts++;
            throw failure;
        }
    }

    [Fact]
    public async Task Storage_failures_are_classified_and_only_io_is_retried()
    {
        async Task Check(Exception failure, Failure expected, int attempts)
        {
            var store = new FailingJournal(failure);
            await using var api = Start(store);
            var request = Pay(1);
            Assert.Equal(new Reply(request.Id, 0, Error: expected), await api.Invoke("alice", request));
            Assert.Equal(attempts, store.Attempts);
        }

        await Check(new OverflowException(), Failure.InvalidInput, 1);
        await Check(new IOException(), Failure.Internal, 3);
        await Check(new InvalidOperationException(), Failure.Internal, 1);
        await Check(new OperationCanceledException(), Failure.Canceled, 1);
    }

    [Fact]
    public async Task Recovery_rejects_a_query_in_the_command_queue_without_advancing_the_version()
    {
        var store = new MemoryStore();
        await using var api = Start(store);
        await Seed(api);
        var query = Cmd("GetBalance", new Applications.Ledger.Account("A"));
        store.Transact<bool>(Key, journal =>
        {
            journal!.Entries.Add(new Message("alice", query, Wire.Hash(query)));
            return (true, journal);
        });
        api.Recover();
        var result = api.Export("operator");
        Assert.Equal(3, result.Version);
        Assert.Equal(new Reply(query.Id, 3, Error: Failure.Forbidden), result.Entries.Last().Result);
    }

    [Fact]
    public async Task Invalid_preparation_cannot_change_ownership_or_publish_a_decision()
    {
        var store = new MemoryStore();
        await using var source = Start(store);
        await using var target = Start(store, Second);
        await Seed(source);
        var move = source.Prepare("operator", Guid.NewGuid(), Second.Node);
        Assert.Throws<Rejection>(() => target.ResumeTransfer("operator", Guid.NewGuid()));
        foreach (var invalid in new[] { move with { Position = 4 }, move with { Digest = "broken" } })
        {
            store.Transact<bool>(Key, journal =>
            {
                journal!.Preparing = invalid;
                return (true, journal);
            });
            Assert.Equal(Failure.Conflict, Assert.Throws<Rejection>(() => target.TakeOver("operator", invalid)).Reason);
            var original = source.Export("operator");
            Assert.Equal(First, original.Owner);
            Assert.Empty(original.Decisions);
        }
    }

    [Fact]
    public async Task Restore_requires_unchanged_results_in_the_shared_prefix()
    {
        var store = new MemoryStore();
        await using var api = Start(store);
        await Seed(api);
        var snapshot = api.Export("operator");
        store.Transact<bool>(Key, journal =>
        {
            var entry = journal!.Entries[0];
            journal.Entries[0] = entry with { Result = entry.Result! with { Value = "diverged" } };
            return (true, journal);
        });
        Assert.Equal(Failure.Conflict, Assert.Throws<Rejection>(() => api.Restore("operator", snapshot)).Reason);
        Assert.Equal("diverged", api.Export("operator").Entries[0].Result!.Value);
    }
}
