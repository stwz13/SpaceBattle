namespace SpaceBattle.Lib;

/// <summary>Declares changes to the commands of an active game.</summary>
public interface IGamePlugin
{
    void Configure(IGamePluginRegistration registration);
}
