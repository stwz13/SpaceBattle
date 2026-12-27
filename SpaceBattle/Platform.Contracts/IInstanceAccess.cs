namespace Platform.Contracts;

public interface IInstanceAccess
{
    IInstanceMaintenance Maintenance(SharedRequest target);
    Task<Reply> Invoke(string target, Request request);
}
