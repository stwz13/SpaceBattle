using Adapters.Execution;
using Applications.Tickets;
using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed class NamedOperationTests
{
    public sealed class CountOperation : NamedOperation<Board, ListTickets>
    {
        public override string Name => "Count";
        public override bool Query => true;
        protected override bool Allows(Board board, string subject, ListTickets input) => subject == "alice";
        protected override object Apply(Board board, CallContext context, ListTickets input, long version) => board.Count;
    }

    private sealed class ExtraModule : IApplicationModule
    {
        public string Id => "extra";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) =>
            registration.Provide<INamedOperation, CountOperation>(Lifetime.Process, multiple: true);
    }

    [Fact]
    public async Task Registered_command_is_dispatched_without_changing_application()
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new TicketsModule())
            .Add(new ExtraModule()).Build().StartAsync();
        await using var instance = new Instance(root, new Address("tickets", "tenant", "id"), "pkg",
            new Owner("a", 1), new MemoryStore(), new LocalAccess(), false);
        var create = new Request(Guid.NewGuid(), "Create", Wire.Write(new SelectTicket("A")));
        Assert.Null((await instance.Invoke("alice", create)).Error);
        var count = new Request(Guid.NewGuid(), "Count", Wire.Write(new ListTickets()));
        Assert.Equal("1", (await instance.Invoke("alice", count)).Value);
        Assert.Equal(Failure.Forbidden, (await instance.Invoke("bob", count)).Error);
        Assert.Equal(Failure.Conflict, (await instance.Invoke("alice", create with { Id = Guid.NewGuid() })).Error);
    }
}
