namespace SpaceBattle.Lib;

public sealed partial class ManagedGameHost
{
    public void Relocate(IManagedGameHost replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        lock (_gate)
        {
            var game = replacement.Game;
            var thread = replacement.Thread;
            var runner = replacement.Runner;
            var activation = replacement.Activation;
            _transfer.CompleteRelocation(replacement.Activate);
            _game = game;
            _thread = thread;
            _runner = runner;
            Activation = activation;
        }
    }

    public Task RelocateAsync(IManagedGameHost replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        return RunOnThread(replacement.Thread, () => Relocate(replacement));
    }
}
