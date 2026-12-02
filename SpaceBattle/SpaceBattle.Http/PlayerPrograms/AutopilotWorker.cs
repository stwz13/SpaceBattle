using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class AutopilotWorker(AutopilotSchedule schedule,
    Func<(AutopilotBattles Battles, IProgramOrderFlow Programs, IPlayerProgramGame Game)> resolve,
    ILogger<AutopilotWorker> logger) : BackgroundService
{
    private readonly AutopilotSchedule _schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
    private readonly Func<(AutopilotBattles, IProgramOrderFlow, IPlayerProgramGame)> _resolve =
        resolve ?? throw new ArgumentNullException(nameof(resolve));
    private readonly ILogger<AutopilotWorker> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                if (_schedule.Claim() is { } run) await Turn(run, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private async Task Turn(AutopilotSchedule.Entry entry, CancellationToken stoppingToken)
    {
        var target = entry.Target;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var token = deadline.Token;
        try
        {
            var (battles, programs, game) = _resolve();
            if (!await battles.IsActive(target, token))
            {
                _schedule.Complete(entry, "finished", false);
                return;
            }

            var order = await programs.ReadOrder(target.Player, token);
            if (order is null)
            {
                _schedule.Complete(entry, "skipped", true);
                return;
            }

            if (!await battles.IsActive(target, token))
            {
                _schedule.Complete(entry, "finished", false);
                return;
            }
            _schedule.Complete(entry, "queued", true, () => Dispatch(target, order, programs, game, token));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { _schedule.Complete(entry, "off", false); }
        catch (Exception error) when (error is ProgramSandboxUnavailableException or ServerOverloadedException or OperationCanceledException)
        {
            _schedule.Complete(entry, "retrying", true);
        }
        catch (UnauthorizedAccessException) { _schedule.Complete(entry, "noShips", false); }
        catch (Exception error) when (error is KeyNotFoundException or InvalidOperationException)
        {
            _schedule.Complete(entry, "finished", false);
        }
        catch (Exception error) when (error is PlayerProgramException or MessageFormatException)
        {
            _schedule.Complete(entry, "failed", false);
        }
        catch (Exception error)
        {
            _logger.LogError(error, "Could not execute an autopilot turn for game {GameId}", target.Player.GameId);
            _schedule.Complete(entry, "failed", false);
        }
    }

    private static Guid? Dispatch(AutopilotTarget target, ProgramOrder order, IProgramOrderFlow programs,
        IPlayerProgramGame game, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!target.IsCurrent) throw new InvalidOperationException("The battle has ended.");
        if (game is ITrackedPlayerProgramGame tracked) return tracked.SendOrderWithReceipt(target.Player, order);
        programs.Dispatch(target.Player, order);
        return null;
    }
}
