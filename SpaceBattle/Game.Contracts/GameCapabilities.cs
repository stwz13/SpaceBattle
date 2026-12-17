namespace SpaceBattle.Contracts;

public static class GameCapabilities
{
    public static T Require<T>(this IDataGameBuilder builder) where T : class, IGameCapability =>
        (builder as IGameCapabilities)?.Find<T>()
        ?? throw new InvalidOperationException($"Missing game capability {typeof(T).Name}.");
}
