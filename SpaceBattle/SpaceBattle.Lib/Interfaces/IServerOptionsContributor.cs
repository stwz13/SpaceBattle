namespace SpaceBattle.Lib;

/// <summary>Validates or applies one enabled module's settings before the host publishes its profile.</summary>
public interface IServerOptionsContributor
{
    void Configure(ServerOptions profile, IServerModuleSettings settings);
}
