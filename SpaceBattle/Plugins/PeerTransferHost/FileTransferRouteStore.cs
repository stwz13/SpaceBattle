using System.Text.Json;

namespace SpaceBattle.Http;

internal sealed class FileTransferRouteStore(PeerTransferOptions options) : ITransferRouteStore
{
    private readonly string _path = Path.GetFullPath(options.RoutesPath);
    private readonly object _gate = new();

    public IReadOnlyDictionary<string, TransferRoute> Load()
    {
        lock (_gate) return Read();
    }

    private Dictionary<string, TransferRoute> Read()
    {
        try
        {
            using var stream = File.OpenRead(_path);
            return JsonSerializer.Deserialize<Dictionary<string, TransferRoute>>(stream)
                ?? throw new InvalidDataException("Invalid route journal.");
        }
        catch (FileNotFoundException) { return []; }
        catch (DirectoryNotFoundException) { return []; }
    }

    public void Save(string id, TransferRoute? route)
    {
        lock (_gate)
        {
            var entries = Read();
            if (route is null) entries.Remove(id);
            else entries[id] = route;
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temp = _path + "." + Guid.NewGuid().ToString("N");
            try
            {
                using (var stream = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    JsonSerializer.Serialize(stream, entries);
                    stream.Flush(true);
                }
                File.Move(temp, _path, true);
            }
            finally { File.Delete(temp); }
        }
    }
}
