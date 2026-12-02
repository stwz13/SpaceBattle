using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class ReceiptProgramSubmission(IPlayerProgramGame game) : IHttpProgramOrderSubmission
{
    private readonly IPlayerProgramGame _game = game ?? throw new ArgumentNullException(nameof(game));

    public async Task<IResult> Run(IProgramOrderFlow programs, PlayerIdentity player, CancellationToken cancellationToken)
    {
        var order = await programs.ReadOrder(player, cancellationToken);
        if (order is not null && _game is ITrackedPlayerProgramGame tracked)
            return BattleFeedbackEndpoints.Accepted(player.GameId, tracked.SendOrderWithReceipt(player, order));
        return programs.Dispatch(player, order) ? Results.Accepted() : Results.NoContent();
    }
}
