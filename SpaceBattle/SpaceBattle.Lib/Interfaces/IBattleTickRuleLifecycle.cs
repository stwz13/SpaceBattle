namespace SpaceBattle.Lib;

/// <summary>Optional lifecycle of a rule instance on its battle thread and in its game scope.</summary>
public interface IBattleTickRuleLifecycle
{
    void Activate();
    void Suspend();
}
