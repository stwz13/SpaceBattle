using SpaceBattle.Contracts;

namespace SpaceBattle.Modules;

internal sealed class RoundPolicy : IStepPolicy<object>
{
    public GameStep Next(GameStep current, IReadOnlyList<string> players, string player, object move)
    {
        if (current.Submitted.Contains(player)) throw new InvalidOperationException("Already submitted.");
        return current.Submitted.Length + 1 == players.Count
            ? new(checked(current.Number + 1), 0, [])
            : current with { Submitted = [.. current.Submitted, player] };
    }
}
