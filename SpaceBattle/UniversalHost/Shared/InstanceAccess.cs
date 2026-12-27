using Platform.Contracts;

public sealed class InstanceAccess(IServerSession session, InstanceRegistry registry, string subject, IAccess access)
    : IInstanceAccess
{
    public IInstanceMaintenance Maintenance(SharedRequest target) => target.Hosted
        ? new AuthorizedMaintenance(session.ForInstance(target.Target), subject, access)
        : registry.Control(target.Target);

    public Task<Reply> Invoke(string target, Request request) => registry.Invoke(target, request);
}
