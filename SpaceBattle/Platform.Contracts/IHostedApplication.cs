namespace Platform.Contracts;

/// <summary>Runs once in the process scope and returns after the application stops.
/// The application owns transport, shutdown handling and any application-specific state.</summary>
public interface IHostedApplication
{
    void Run(string[] arguments);
}
