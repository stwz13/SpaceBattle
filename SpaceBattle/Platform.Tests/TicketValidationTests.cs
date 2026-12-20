using Adapters.Execution;
using Adapters.Extensions;
using Applications.Tickets;
using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    [Fact]
    public async Task Ticket_operations_enforce_visibility_and_close_only_open_assigned_tickets()
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new TicketsModule())
            .Add(new AccessModule()).Build().StartAsync();
        await using var tickets = new Instance(root, Key with { Application = "tickets" }, "v1", First,
            new MemoryStore(), root.Get<IAccess>(), false);
        var selected = new SelectTicket("one");
        Assert.Equal(Failure.Conflict, (await tickets.Invoke("alice", Cmd("Create", new SelectTicket(" ")))).Error);
        Assert.Null((await tickets.Invoke("alice", Cmd("Create", selected))).Error);
        Assert.Equal(Failure.Conflict, (await tickets.Invoke("alice", Cmd("Create", selected))).Error);
        Assert.Equal(Failure.Forbidden,
            (await tickets.Invoke("bob", Cmd("Assign", new SelectTicket("missing")))).Error);
        Assert.Equal(Failure.Forbidden,
            (await tickets.Invoke("bob", Cmd("Close", new SelectTicket("missing")))).Error);
        Assert.Equal(Failure.Forbidden, (await tickets.Invoke("alice", Cmd("Close", selected))).Error);

        async Task<Ticket[]> List(string user)
        {
            var reply = await tickets.Invoke(user, Cmd("List", new ListTickets()));
            return Wire.Read<Ticket[]>(reply.Value!);
        }

        Assert.Equal(new Ticket("one", "alice"), Assert.Single(await List("eve")));
        Assert.Null((await tickets.Invoke("bob", Cmd("Assign", selected))).Error);
        Assert.Equal(new Ticket("one", "alice", "bob"), Assert.Single(await List("alice")));
        Assert.Equal(new Ticket("one", "alice", "bob"), Assert.Single(await List("bob")));
        Assert.Empty(await List("eve"));
        Assert.Null((await tickets.Invoke("bob", Cmd("Close", selected))).Error);
        Assert.Equal(Failure.Forbidden, (await tickets.Invoke("bob", Cmd("Close", selected))).Error);
        Assert.True(Assert.Single(await List("alice")).Closed);
        Assert.Equal(Failure.Forbidden, Assert.Throws<Rejection>(() => tickets.Export("alice")).Reason);
        Assert.Equal(3, tickets.Export("operator").Version);
    }

    [Theory]
    [InlineData("key", "different", "alice", null, false)]
    [InlineData(" ", " ", "alice", null, false)]
    [InlineData("key", "key", "", null, false)]
    [InlineData("key", "key", "alice", null, true)]
    public void Ticket_module_rejects_an_invalid_board(string key, string id, string creator, string? assignee, bool closed)
    {
        using var root = new ProfileBuilder().Add(new TicketsModule()).Build().Start();
        var app = root.Get<IApplication>();
        var board = (Board)app.Create();
        board.Add(key, new Ticket(id, creator, assignee, closed));
        Assert.Equal(Failure.InvalidInput, Assert.Throws<Rejection>(() => app.Validate(board)).Reason);
    }
}
