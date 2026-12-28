namespace Platform.Tests;

internal sealed class SharedCallback(Action action) : ICommand
{
    public void Execute() => action();
}
