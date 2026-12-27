using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Moq;
using SpaceBattle.Http;

namespace SpaceBattle.Tests;

public sealed class TransferRouteMatcherTests
{
    [Fact]
    public async Task Extra_read_route_uses_the_same_transfer_and_hop_guard()
    {
        await using var app = WebApplication.CreateBuilder().Build();
        var location = new RecordingGameLocation();
        var route = new Mock<ITransferRouteMatcher>();
        route.Setup(x => x.Matches(It.IsAny<IReadOnlyList<string>>()))
            .Returns((IReadOnlyList<string> parts) => parts is ["statistics"]);
        new TransferredGameProxy(location, Mock.Of<IHttpClientFactory>(), [new BattleTransferRoutes(), route.Object]).Map(app);
        app.Run(context => { context.Response.StatusCode = 204; return Task.CompletedTask; });
        var pipeline = ((IApplicationBuilder)app).Build();
        async Task Check(string method, string path, int status)
        {
            var context = new DefaultHttpContext();
            context.Request.Method = method;
            context.Request.Path = path;
            context.Request.Headers["X-Game-Transfer-Hops"] = "8";
            await pipeline(context);
            Assert.Equal(status, context.Response.StatusCode);
        }
        await Check("GET", "/games/g/statistics", 508);
        await Check("GET", "/games/g/orders/1", 508);
        await Check("GET", "/games/g/replay", 508);
        await Check("GET", "/games/g/other", 204);
        await Check("GET", "/games/g", 204);
        await Check("GET", "/games", 204);
        await Check("GET", "/not/g/statistics", 204);
        await Check("POST", "/games/g/statistics", 204);
        Assert.Equal(new[] { "g", "g", "g" }, location.Requests);
    }
}
