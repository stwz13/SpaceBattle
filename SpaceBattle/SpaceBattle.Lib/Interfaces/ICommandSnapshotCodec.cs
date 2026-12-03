using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public interface ICommandSnapshotCodec : ICommandSnapshotWriter
{
    ICommand Read(JsonObject node);
}
