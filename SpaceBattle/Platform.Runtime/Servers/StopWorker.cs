namespace Platform.Runtime;

internal sealed class StopWorker(Action stop) : ICommand
{
    public void Execute() => stop();
}
