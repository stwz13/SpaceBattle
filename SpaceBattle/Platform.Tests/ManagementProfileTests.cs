using Adapters.Execution;
using Applications.Tickets;
using Platform.Contracts;

namespace Platform.Tests;

public sealed class ManagementProfileTests
{
    public sealed class ExtraCommand : IManagementCommand
    {
        public string Name => "extra";
        public void Execute(ManagementContext context, string[] arguments) => context.Output.WriteLine(arguments.Single());
    }

    private sealed class ExtraModule : IApplicationModule
    {
        public string Id => "management.extra";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) =>
            registration.Provide<IManagementCommand, ExtraCommand>(Lifetime.Process, multiple: true);
    }

    [Fact]
    public async Task Management_profile_dispatches_registered_commands_and_preserves_permissions()
    {
        using var root = new ProfileBuilder().Add(new ExecutionModule()).Add(new TicketsModule())
            .Add(ManagementProfile.Create()).Add(new ExtraModule()).Build().Start();
        var dir = Directory.CreateTempSubdirectory().FullName;
        var store = new MemoryStore();
        var address = new Address("tickets", "tenant", "one");
        var access = new LocalAccess();
        var codec = new JsonCheckpoint();
        var snapshots = new ModuleSnapshots(root.Get<IApplication>());
        await using var source = new Instance(root, address, "pkg", new Owner("a", 1), store, access, false);
        await using var target = new Instance(root, address, "pkg", new Owner("b", 2), store, access, false);
        using var output = new StringWriter();
        var context = new ManagementContext(source, "operator", snapshots, codec, access, output);
        var dispatch = root.Get<ManagementCommands>();
        void Run(string name, params string[] args) => dispatch.Execute(name, context, args);
        try
        {
            var request = new Request(Guid.NewGuid(), "Create", Wire.Write(new SelectTicket("A")));
            Assert.Null((await source.Invoke("alice", request)).Error);
            var snapshot = Path.Combine(dir, "snapshot");
            var legacy = Path.Combine(dir, "legacy");
            var migrated = Path.Combine(dir, "migrated");
            Run("save", snapshot);
            Run("restore", snapshot);
            Checkpoints.Save(legacy, source.Export("operator"), codec);
            Run("migrate-v1", legacy, migrated);
            Assert.Throws<Rejection>(() => dispatch.Execute("migrate-v1", context with { Subject = "alice" }, [legacy, migrated]));
            Assert.Throws<Rejection>(() => dispatch.Execute("deliver", context with { Subject = "alice" }, [dir]));
            Run("deliver", Path.Combine(dir, "events"));
            Run("extra", "loaded");
            Assert.Contains("loaded", output.ToString());
            Assert.Throws<ArgumentException>(() => Run("missing"));
            Assert.Throws<Rejection>(() => Run("resume", request.Id.ToString()));
            var canceled = Guid.NewGuid().ToString();
            var before = File.ReadAllBytes(snapshot);
            Run("prepare", canceled, "b");
            Assert.Equal(Failure.Conflict, Assert.Throws<Rejection>(() => Run("save", snapshot)).Reason);
            Assert.Equal(before, File.ReadAllBytes(snapshot));
            Assert.False(File.Exists(snapshot + ".previous"));
            Run("cancel", canceled);
            Run("save", snapshot);
            Run("restore", snapshot);
            output.GetStringBuilder().Clear();
            var transfer = Guid.NewGuid().ToString();
            Run("prepare", transfer, "b");
            var receipt = Path.Combine(dir, "move");
            File.WriteAllText(receipt, output.ToString());
            dispatch.Execute("take", context with { Instance = target }, [receipt]);
            dispatch.Execute("resume-transfer", context with { Instance = target }, [transfer]);
            Assert.Equal(1, target.Export("operator").Version);
            var successor = context with { Instance = target };
            dispatch.Execute("save", successor, [snapshot]);
            dispatch.Execute("restore", successor, [snapshot]);
        }
        finally { Directory.Delete(dir, true); }
    }
}
