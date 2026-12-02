namespace SpaceBattle.Lib;

public sealed partial class ManagedGameHost
{
    public void StopForError()
    {
        lock (_gate)
        {
            _lifecycle.Stop();
            _game.Paused = true;
        }
    }
}
