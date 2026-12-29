using Platform.Contracts;

namespace Adapters.Execution;

public sealed class EventInbox(string directory) : IEventSink
{
    private readonly string _root = Directory.CreateDirectory(directory).FullName;
    public void Deliver(string eventId, string name, long version)
    {
        var path = Path.Combine(_root, Wire.Hash(eventId));
        using var guard = Platform.Runtime.AtomicFiles.Acquire(path + ".lock");
        var data = Wire.Write(new { eventId, name, version });
        void Verify(string stored)
        {
            if (stored != data) throw new InvalidDataException();
        }

        if (File.Exists(path)) Verify(File.ReadAllText(path));
        else Platform.Runtime.AtomicFiles.Publish(path, System.Text.Encoding.UTF8.GetBytes(data), bytes => Verify(System.Text.Encoding.UTF8.GetString(bytes)));
    }
}
