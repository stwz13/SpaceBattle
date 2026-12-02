using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class ApplicationLog(ILogger<ApplicationLog> logger) : ILog
{
    private readonly ILogger<ApplicationLog> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public void Write(string gameId, Exception error, ErrorAction action, int attempt) =>
        _logger.LogError(error, "Game {GameId}: {ErrorAction}, attempt {Attempt}", gameId, action, attempt);
}
