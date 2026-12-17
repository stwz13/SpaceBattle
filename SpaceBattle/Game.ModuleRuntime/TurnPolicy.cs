using SpaceBattle.Contracts;

namespace SpaceBattle.Modules;

internal sealed class TurnPolicy : IStepPolicy<object>
{
    public GameStep Next(GameStep current, IReadOnlyList<string> players, string player, object move)
    {
        if (players[(int)(current.Number % players.Count)] != player)
            throw new InvalidOperationException("Not this player's turn.");
        return new(checked(current.Number + 1), 0, []);
    }
}
