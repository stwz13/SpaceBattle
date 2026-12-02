using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ServerExtensionHttpTests
{
    private sealed class ProbeHttp : IHttpRouteModule, IHttpMessageSubmission, IHttpProgramSubmission, IHttpBattleResultReader
    {
        public void Map(WebApplication app) => app.MapGet("/extension-probe", () => Results.NoContent());
        public IResult Receive(IMessageReceiver receiver, PlayerIdentity player, string text)
        {
            receiver.Receive(text);
            return Results.Accepted();
        }
        public Task<IResult> Run(PlayerProgramService programs, PlayerIdentity player, CancellationToken cancellationToken) =>
            Task.FromResult(Results.NoContent());
        public async Task<IResult> Read(IGameRuntime runtime, string gameId)
        {
            var host = Assert.Single(runtime.Games, host => host.Id == gameId);
            BattleOutcome? outcome = null;
            await host.Execute(() => outcome = BattleSimulationModule.ReadOutcome()).WaitAsync(Timeout);
            return Results.Json(outcome, statusCode: StatusCodes.Status202Accepted);
        }
    }
}
