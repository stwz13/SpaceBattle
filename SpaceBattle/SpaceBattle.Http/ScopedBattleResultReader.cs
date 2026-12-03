using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class ScopedBattleResultReader(Func<BattleProgress?> progress, Func<BattleOutcome?> outcome)
    : IActiveBattleResultReader
{
    private readonly Func<BattleProgress?> _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly Func<BattleOutcome?> _outcome = outcome ?? throw new ArgumentNullException(nameof(outcome));

    public Task<BattleProgress?> ReadProgress(IManagedGameHost host) => Read(host, _progress);
    public Task<BattleOutcome?> ReadOutcome(IManagedGameHost host) => Read(host, _outcome);

    private static async Task<T?> Read<T>(IManagedGameHost host, Func<T?> read) where T : class
    {
        T? result = null;
        await host.Execute(() => result = read());
        return result;
    }
}
