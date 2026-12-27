using Platform.Contracts;
using Adapters.Execution;

namespace Platform.Tests;

public sealed class SharedConsoleTests
{
    private static SharedConsole Create(IServerSession session, InstanceRegistry registry, string subject, IAccess access) =>
        new([new InvokeInstance(), new SaveInstance(), new TransferInstance()],
            new InstanceAccess(session, registry, subject, access));

    [Fact]
    public async Task Separate_addresses_and_aliases_do_not_overwrite_each_other()
    {
        var registry = new InstanceRegistry();
        var stub = new SessionStub();
        var address = new Address("app", "org", "one");
        static Task<Reply> Call(Request r) => Task.FromResult(new Reply(r.Id, 1));
        registry.Add("a", address, stub, Call);
        Assert.Throws<InvalidDataException>(() => registry.Add("a", address with { Instance = "two" }, stub, Call));
        Assert.Throws<InvalidDataException>(() => registry.Add("b", address, stub, Call));
        registry.Add("b", address with { Instance = "two" }, stub, Call);
        var console = Create(stub, registry, "operator", new LocalAccess());
        var request = new Request(Guid.NewGuid(), "ping", "{}");
        var reply = await console.Execute(Wire.Write(new SharedRequest("b", "invoke", request)));
        Assert.Equal(request.Id, Wire.Read<Reply>(reply).Id);
        await console.Execute(Wire.Write(new SharedRequest("a", "save", Path: "sample")));
        Assert.Equal("sample", stub.Saved);
        Assert.Null(stub.Selected);
        var transfer = new SharedRequest("game", "transfer", Destination: "peer", Id: Guid.NewGuid(), Hosted: true);
        Assert.Contains("peer", await console.Execute(Wire.Write(transfer)));
        Assert.Equal("game", stub.Selected);
        await Assert.ThrowsAsync<ArgumentException>(() => console.Execute(Wire.Write(transfer with { Operation = "invoke" })));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            Create(stub, registry, "user", new LocalAccess()).Execute(Wire.Write(transfer)));
        await Assert.ThrowsAsync<ArgumentException>(() => console.Execute(Wire.Write(transfer with { Id = null })));
        await Assert.ThrowsAsync<ArgumentException>(() => console.Execute(Wire.Write(transfer with { Id = Guid.Empty })));
        await Assert.ThrowsAsync<ArgumentException>(() => console.Execute(Wire.Write(transfer with { Destination = " " })));
        await Assert.ThrowsAsync<ArgumentNullException>(() => console.Execute(Wire.Write(new SharedRequest("a", "save"))));
        await Assert.ThrowsAsync<ArgumentException>(() => console.Execute(Wire.Write(new SharedRequest("a", "invoke"))));
    }

    [Fact]
    public async Task Invalid_frame_does_not_disclose_input_or_break_following_commands()
    {
        var console = Create(new SessionStub(), new InstanceRegistry(), "operator", new LocalAccess());
        var output = new StringWriter();
        var save = new SharedRequest("game", "save", Path: "snapshot", Hosted: true);
        await console.Run(new StringReader("secret\n" + Wire.Write(save)), output, default);
        Assert.DoesNotContain("secret", output.ToString());
        Assert.Contains("Saved", output.ToString());
        await console.Run(TextReader.Null, output, new CancellationToken(true));
    }
}
