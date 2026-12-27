using Platform.Contracts;

namespace Platform.Runtime;

/// <summary>Optional application with its own transport. Workers are owned by the host.</summary>
public interface IApplicationInstance
{
    Task<IServerSession> StartAsync(IWorkerHost host, string[] arguments);
}
