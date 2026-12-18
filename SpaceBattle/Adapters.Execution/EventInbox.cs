using Platform.Contracts;

namespace Adapters.Execution;

public sealed class EventInbox(string directory) : IEventSink
{
    private readonly string _root = Directory.CreateDirectory(directory).FullName;
    public void Deliver(string eventId, string name, long version)
    {
        var path = Path.Combine(_root, Wire.Hash(eventId));
        using var guard = FileStore.Acquire(path + ".lock");
        var data = Wire.Write(new { eventId, name, version });
        if (File.Exists(path))
        {
            if (File.ReadAllText(path) != data) throw new InvalidDataException();
            return;
        }
        FileStore.Publish(path, System.Text.Encoding.UTF8.GetBytes(data), bytes =>
        {
            if (System.Text.Encoding.UTF8.GetString(bytes) != data) throw new InvalidDataException();
        });
    }
}
