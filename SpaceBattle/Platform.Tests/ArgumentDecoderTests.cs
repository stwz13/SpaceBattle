using Adapters.Execution;
using Applications.Tickets;
using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed class ArgumentDecoderTests
{
    public sealed class TextArguments : IArgumentDecoder
    {
        public object Decode(string arguments, Type inputType)
        {
            if (inputType == typeof(ListTickets) && arguments.Length == 0) return new ListTickets();
            if (inputType == typeof(SelectTicket) && arguments.StartsWith("ticket:"))
                return new SelectTicket(arguments[7..].Trim());
            if (arguments == "wrong-type") return 1;
            throw new Rejection(Failure.InvalidInput);
        }
    }

    private sealed class TextModule : IApplicationModule
    {
        public string Id => "text";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) =>
            registration.Provide<IArgumentDecoder, TextArguments>(Lifetime.Process);
    }

    [Fact]
    public async Task Alternate_arguments_are_normalized_for_identity_and_replay()
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new TicketsModule())
            .Add(new TextModule()).Build().StartAsync();
        var store = new MemoryStore();
        var address = new Address("tickets", "tenant", "one");
        await using var instance = new Instance(root, address, "pkg", new Owner("node", 1), store, new LocalAccess(), false);
        var request = new Request(Guid.NewGuid(), "Create", "ticket:A");
        var result = await instance.Invoke("alice", request);
        Assert.Null(result.Error);
        Assert.Equal(result, await instance.Invoke("alice", request with { Arguments = "ticket: A " }));
        Assert.Equal(Failure.Conflict, (await instance.Invoke("alice", request with { Arguments = "ticket:B" })).Error);
        Assert.Equal(Failure.InvalidInput, (await instance.Invoke("alice", request with { Arguments = "{}" })).Error);
        Assert.Equal(Failure.InvalidInput, (await instance.Invoke("alice", request with { Arguments = "wrong-type" })).Error);
        Assert.Equal(Failure.Forbidden, (await instance.Invoke("bob", new Request(Guid.NewGuid(), "Close", "ticket:A"))).Error);
        var snapshot = instance.Export("operator");
        Assert.Equal(Wire.Write(new SelectTicket("A")), Assert.Single(snapshot.Entries).Request.Arguments);
        await using var restored = new Instance(root, address, "pkg", new Owner("node", 1), new MemoryStore(), new LocalAccess(), false);
        restored.Restore("operator", snapshot);
        var list = await restored.Invoke("alice", new Request(Guid.NewGuid(), "List", ""));
        Assert.Null(list.Error);
        Assert.Equal("A", Assert.Single(Wire.Read<Ticket[]>(list.Value!)).Id);
        Assert.Equal(result, await restored.Invoke("alice", request));
    }
}
