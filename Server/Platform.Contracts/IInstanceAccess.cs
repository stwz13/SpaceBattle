namespace Platform.Contracts;

public interface IInstanceAccess
{
    IInstanceSnapshot Snapshot(SharedRequest target) => Maintenance(target);
    IInstanceTransfer Transfer(SharedRequest target) => Maintenance(target);
    IInstanceMaintenance Maintenance(SharedRequest target);
    Task<Reply> Invoke(string target, Request request);
}
