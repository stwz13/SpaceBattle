using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class ThreePlayerMajority : IRuleConfirmationPolicy, ILobbyRosterCheck
{
    public void ValidateRoster(IReadOnlyList<string> participants)
    {
        if (participants.Count != 3) throw new ArgumentException("Expected three participants.", nameof(participants));
    }

    public bool IsApproved(IReadOnlyList<string> participants, IReadOnlySet<string> confirmed) =>
        participants.Count(confirmed.Contains) >= 2;
}
