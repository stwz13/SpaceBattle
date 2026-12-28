using Platform.Contracts;

namespace Platform.Runtime;

/// <summary>One service per address. Providers control the command boundary and stage an isolated restore.</summary>
public sealed class InstanceMaintenance(Func<Task<byte[]>> capture, ICheckpointCodec codec,
    Func<byte[], Task> restore, Func<Guid, string, Task<TransferReceipt>> transfer)
    : IInstanceMaintenance, IInstanceRecovery
{
    public async Task SaveAsync(string path)
    {
        var image = await capture().ConfigureAwait(false);
        CheckpointFiles.SaveBytes(path, codec, image, saved =>
        {
            if (!image.AsSpan().SequenceEqual(saved)) throw new InvalidDataException("Lossy checkpoint codec.");
        }, createOnly: true);
    }

    public Task RestoreAsync(string path) => restore(CheckpointFiles.LoadBytes(path, codec));

    public Task<TransferReceipt> TransferAsync(Guid request, string destination) => transfer(request, destination);
}
