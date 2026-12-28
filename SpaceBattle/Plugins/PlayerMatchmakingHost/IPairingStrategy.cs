namespace SpaceBattle.Plugins.PlayerMatchmaking;

internal interface IPairingStrategy
{
    // Returns a member of the unexpired waiting list, or null to keep looking.
    // The searching player is absent from the list, which is ordered by queue entry.
    string? SelectOpponent(string player, IReadOnlyList<string> waiting);
}

internal sealed class FirstWaitingOpponent : IPairingStrategy
{
    public string? SelectOpponent(string player, IReadOnlyList<string> waiting) => waiting.FirstOrDefault();
}
