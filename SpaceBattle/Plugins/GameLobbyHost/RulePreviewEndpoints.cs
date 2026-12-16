using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class RulePreviewEndpoints : IHttpRouteModule
{
    public void Map(WebApplication app) =>
        app.MapGet("/games/{id}/rules/{revision:long}/preview",
            (HttpContext context, string id, long revision, IServerApplication server,
                IGameRuleRooms rooms, IGameRulePreviewReader reader) =>
                GameRuleEndpoints.Handle(context, id, server, player =>
                {
                    var proposal = rooms.Find(id).ForParticipant(player);
                    if (proposal is null) return Task.FromResult<IResult>(Results.NotFound());
                    if (proposal.Revision != revision) return Task.FromResult<IResult>(Results.Conflict());
                    return Task.FromResult<IResult>(Results.Ok(reader.Read(proposal)));
                }));
}
