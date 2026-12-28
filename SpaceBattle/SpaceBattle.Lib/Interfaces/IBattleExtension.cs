namespace SpaceBattle.Lib;

/// <summary>Contributes registrations when composing a server instance.</summary>
public interface IBattleExtension
{
    void Configure(BattleExtensionRegistration registration);
}
