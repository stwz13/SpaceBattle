using Platform.Contracts;
using SpaceBattle.Lib;

namespace Applications.SpaceBattle;

internal sealed class BattleMaintenance(string id, Func<string, Task<string>> capture,
    Func<string, string, Task> transfer) : IInstanceMaintenance
{
    public async Task SaveAsync(string path)
    {
        var snapshot = await capture(id);
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await using var writer = new StreamWriter(file);
        await writer.WriteAsync(snapshot);
    }

    public async Task<TransferReceipt> TransferAsync(Guid request, string destination)
    {
        await transfer(id, destination);
        return new TransferReceipt(request, destination, true);
    }
}
