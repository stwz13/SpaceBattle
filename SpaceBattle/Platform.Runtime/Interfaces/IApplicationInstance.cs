using Platform.Contracts;

namespace Platform.Runtime;

/// <summary>The host owns the pool and lends execution access for the session.</summary>
public interface IApplicationInstance : IApplicationInstance<IServerSession>;

public interface IApplicationInstance<TSession> where TSession : IServerSession
{
    Task<TSession> StartAsync(IWorkerHost host, string[] arguments);
}
