using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class ApplicationLog(ILogger<ApplicationLog> logger) : ILog
{
    public void Write(string gameId, Exception error, ErrorAction action, int attempt) =>
        logger.LogError(error, "Game {GameId}: {ErrorAction}, attempt {Attempt}", gameId, action, attempt);
}
