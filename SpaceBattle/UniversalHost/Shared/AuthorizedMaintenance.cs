using Platform.Contracts;

internal sealed class AuthorizedMaintenance(IInstanceMaintenance inner, string subject, IAccess access)
    : IInstanceMaintenance
{
    public Task SaveAsync(string path)
    {
        Demand(Permission.Export);
        return inner.SaveAsync(path);
    }

    public Task<TransferReceipt> TransferAsync(Guid request, string destination)
    {
        Demand(Permission.Transfer);
        return inner.TransferAsync(request, destination);
    }

    private void Demand(Permission permission)
    {
        if (!access.Allows(subject, permission)) throw new UnauthorizedAccessException();
    }
}
