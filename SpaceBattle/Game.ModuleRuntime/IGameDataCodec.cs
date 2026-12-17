using SpaceBattle.Contracts;

namespace SpaceBattle.Modules;

public interface IGameDataCodec
{
    T Read<T>(string document) where T : notnull;
    string Write<T>(T value) where T : notnull;
}
