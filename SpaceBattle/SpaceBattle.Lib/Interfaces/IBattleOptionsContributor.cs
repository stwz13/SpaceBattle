namespace SpaceBattle.Lib;

/// <summary>Validates or applies one enabled module's settings before the host publishes its profile.</summary>
public interface IBattleOptionsContributor
{
    void Configure(BattleOptions profile, IBattleModuleSettings settings);
}
