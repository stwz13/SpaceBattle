namespace SpaceBattle.Lib;

internal interface IGameIdleTarget : IManagedGameHost
{
    IdleObservedGame? IdleGame { get; }
    TimeSpan IdleRemaining(TimeSpan timeout);
    Task<bool> ExpireIfIdle(TimeSpan timeout, ManagedGameRegistry registry, SemaphoreSlim lifecycle);
}
