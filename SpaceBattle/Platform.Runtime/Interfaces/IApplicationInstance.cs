using Platform.Contracts;

namespace Platform.Runtime;

/// <summary>The host owns the pool and lends execution access for the session.</summary>
public interface IApplicationInstance
{
    Task<IServerSession> StartAsync(IWorkerHost host, string[] arguments);
}
