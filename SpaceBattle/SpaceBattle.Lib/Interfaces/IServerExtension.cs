namespace SpaceBattle.Lib;

/// <summary>Contributes registrations when composing a server instance.</summary>
public interface IServerExtension
{
    void Configure(ServerExtensionRegistration registration);
}
