using SpaceBattle.Contracts;

namespace SpaceBattle.Modules;

internal sealed class EventPolicy<T>(Func<T, long> time, Func<T, long> sequence) : IStepPolicy<T>
{
    public GameStep Next(GameStep current, IReadOnlyList<string> players, string player, T move)
    {
        var next = new GameStep(time(move), sequence(move), []);
        if (next.Sequence < 0 || next.Number < current.Number ||
            next.Number == current.Number && next.Sequence <= current.Sequence)
            throw new InvalidOperationException("Out-of-order event.");
        return next;
    }
}
