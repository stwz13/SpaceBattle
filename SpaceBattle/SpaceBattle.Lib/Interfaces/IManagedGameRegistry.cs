namespace SpaceBattle.Lib;

public interface IManagedGameRegistry : IGameRegistry
{
    IReadOnlyCollection<IManagedGameHost> Games { get; }
    IManagedGameHost FindManaged(string id);
    bool Contains(string id);

    /// <summary>Publishes the game for routing after successful activation.</summary>
    async Task RegisterAfterActivation(string id, IManagedGameHost host, Func<Task> activate)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(activate);
        if (Contains(id)) throw new ArgumentException($"Game '{id}' already exists.");
        await activate().ConfigureAwait(false);
        Add(id, host);
    }
}
