namespace SpaceBattle.Lib;

/// <summary>Rejects a roster with ArgumentException before its room is published.</summary>
public interface ILobbyRosterCheck
{
    void ValidateRoster(IReadOnlyList<string> participants);
}
