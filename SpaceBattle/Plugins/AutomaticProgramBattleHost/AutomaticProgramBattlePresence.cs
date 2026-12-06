using SpaceBattle.Http;
namespace SpaceBattle.Plugins;

internal sealed class AutomaticProgramBattlePresence
{
    private int _activated;

    public bool HasActivated => Volatile.Read(ref _activated) != 0;
    public void MarkActivated() => Volatile.Write(ref _activated, 1);
}
