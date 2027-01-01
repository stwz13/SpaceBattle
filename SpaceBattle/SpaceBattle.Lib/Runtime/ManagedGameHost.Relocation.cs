namespace SpaceBattle.Lib;

public sealed partial class ManagedGameHost
{
    public void Relocate(IManagedGameHost replacement) =>
        Relocate(replacement, static (target, messages) =>
        {
            target.Activate(messages);
            return Task.CompletedTask;
        }).GetAwaiter().GetResult();

    public Task RelocateAsync(IManagedGameHost replacement) =>
        Relocate(replacement, static (target, messages) => target.ActivateAsync(messages));

    private Task Relocate(IManagedGameHost replacement,
        Func<IManagedGameHost, IReadOnlyCollection<IMessage>, Task> activate)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        var game = replacement.Game;
        var thread = replacement.Thread;
        var runner = replacement.Runner;
        var activation = replacement.Activation;
        return _transfer.ConfirmRelocation(messages => activate(replacement, messages), () =>
        {
            _game = game;
            _thread = thread;
            _runner = runner;
            Activation = activation;
            IdleGame = replacement.IdleTarget?.IdleGame;
        });
    }
}
