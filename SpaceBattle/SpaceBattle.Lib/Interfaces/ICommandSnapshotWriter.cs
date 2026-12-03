using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public interface ICommandSnapshotWriter
{
    JsonObject Write(ICommand command);
}
