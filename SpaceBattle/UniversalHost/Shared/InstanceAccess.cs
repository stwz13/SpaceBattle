using Platform.Contracts;

public sealed class InstanceAccess(IServerSession session, InstanceRegistry registry, string subject, IAccess access)
    : IInstanceAccess, IRecoveryAccess
{
    public IInstanceMaintenance Maintenance(SharedRequest target) => target.Hosted
        ? new AuthorizedMaintenance(session.ForInstance(target.Target), subject, access)
        : registry.Control(target.Target);

    public IInstanceRecovery Recovery(SharedRequest target)
    {
        if (!access.Allows(subject, Permission.Manage)) throw new UnauthorizedAccessException();
        var maintenance = target.Hosted ? session.ForInstance(target.Target) : registry.Control(target.Target);
        return maintenance as IInstanceRecovery ?? throw new KeyNotFoundException("No recovery provider.");
    }

    public Task<Reply> Invoke(string target, Request request) => registry.Invoke(target, request);
}
