using System.Text;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public partial class PeerTransferHttpTests
{
    private sealed class AlternateSnapshotFormat : IGameSnapshotFormatWriter, IGameInputFormatReader
    {
        public string Format => "encoded-test";

        public string Write(IReadOnlyDictionary<string, object?> document) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(GameInputCompatibility.WriteJson(document)));

        public IReadOnlyDictionary<string, object?> Read(string content) =>
            new JsonGameInputReader().Read(Encoding.UTF8.GetString(Convert.FromBase64String(content)));
    }
}
