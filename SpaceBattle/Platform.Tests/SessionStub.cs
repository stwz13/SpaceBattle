using Platform.Contracts;

namespace Platform.Tests;

internal sealed class SessionStub : IServerSession, IInstanceMaintenance, IApplicationInstance, IApplicationModule
{
    public CancellationToken Stopping { get; init; }
    public string[] Arguments { get; private set; } = [];
    public string Id => "session";
    public int SdkVersion => 1;
    public int Releases { get; private set; }
    public bool Disposed => Releases != 0;
    public void Configure(IModuleRegistration registration)
    {
        registration.ProvideFactory<IApplicationInstance, SessionStub>(() => this, Lifetime.Process);
    }
    public Task<IServerSession> StartAsync(IWorkerHost host, string[] arguments)
    {
        Arguments = arguments;
        return Task.FromResult<IServerSession>(this);
    }
    public string? Saved { get; private set; }
    public string? Selected { get; private set; }
    public IInstanceMaintenance ForInstance(string id) { Selected = id; return this; }
    public Task SaveAsync(string path) { Saved = path; return Task.CompletedTask; }
    public Task<TransferReceipt> TransferAsync(Guid request, string destination) => Task.FromResult(new TransferReceipt(request, destination, true));
    public ValueTask DisposeAsync() { Releases++; return ValueTask.CompletedTask; }
}
