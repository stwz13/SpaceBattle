using Platform.Contracts;
using Platform.Runtime;

internal sealed class RequestApplication(ProfileScope scope) : IApplicationInstance<IRequestSession>
{
    public Task<IRequestSession> StartAsync(IWorkerHost host, string[] arguments) =>
        scope.Get<StartRequestSession>()(scope, host, arguments);
}
