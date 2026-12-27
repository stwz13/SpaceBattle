using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class DuelRosterPolicy : IAutomaticRosterPolicy
{
    public void Validate(IReadOnlyCollection<string> players)
    {
        if (players.Count != 2) throw new ArgumentException("An automatic battle requires two players.");
    }
}
