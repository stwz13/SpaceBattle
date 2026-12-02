namespace SpaceBattle.Lib;

public sealed partial class ManagedGameHost
{
    public void Relocate(IManagedGameHost replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        lock (_gate)
        {
            replacement.Activate(_transfer.Buffered);
            _game = replacement.Game;
            _thread = replacement.Thread;
            _runner = replacement.Runner;
            Activation = replacement.Activation;
            _transfer.CompleteRelocation();
        }
    }
}
