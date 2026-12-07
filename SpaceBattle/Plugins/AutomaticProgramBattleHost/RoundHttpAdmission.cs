using System.Text.Json;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class RoundHttpAdmission(IServerApplication server, IProgramOrderReader orders, IPlayerProgramLimits limits)
    : IHttpMessageAdmission
{
    private readonly IMessageParser _messages = new JsonMessageParser();

    public IResult? Receive(PlayerIdentity player, string text)
    {
        var host = FindGame(server.Runtime, player.GameId);
        if (host is null || FindOrders(host) is not { } inbox) return null;
        if (!inbox.IsHuman(player.PlayerId)) return Results.StatusCode(StatusCodes.Status403Forbidden);
        if (host.State != GameHostState.Running) return Results.Conflict();

        var message = _messages.Parse(text);
        if (message.GameId != player.GameId) return Results.StatusCode(StatusCodes.Status403Forbidden);
        if (message.Command != FleetOrderCommand.Name) throw new MessageFormatException("The round accepts FleetOrder only.");
        if (message.Args.ValueKind != JsonValueKind.Object || !message.Args.TryGetProperty("round", out var round)
            || round.ValueKind != JsonValueKind.String || !round.TryGetGuid(out var roundId))
            throw new MessageFormatException("FleetOrder requires args.round from the active game round.");
        ProgramOrder? order;
        try { order = orders.Read(message.Args.GetRawText(), limits); }
        catch (PlayerProgramException error) { throw new MessageFormatException(error.Message, error); }
        return order is not null && inbox.Submit(player.PlayerId, roundId, order) ? Results.Accepted() : Results.Conflict();
    }

    internal static HumanRoundOrders? FindOrders(IManagedGameHost host)
    {
        using var scope = host.Game.Scope.Enter();
        return ScopeExecution.TryResolve<HumanRoundOrders>(AutomaticProgramBattleMechanic.HumanOrders.Key, out var orders)
            ? orders : null;
    }

    internal static IManagedGameHost? FindGame(IGameRegistry games, string gameId)
    {
        try { return games.Find(gameId) as IManagedGameHost; }
        catch (KeyNotFoundException) { return null; }
    }
}
