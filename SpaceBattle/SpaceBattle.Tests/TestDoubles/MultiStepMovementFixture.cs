using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;

namespace SpaceBattle.Tests;

internal static class MultiStepMovementFixture
{
    internal const string Package = "multi-step-v1";
    private const string Token = "movement-test-operator";

    public static void Configure(WebApplicationFactory<Program> host)
    {
        var config = host.Services.GetRequiredService<IConfiguration>();
        config["Server:GamePlugins:AdminToken"] = Token;
        config[$"Server:GamePlugins:Packages:{Package}"] = "TestPlugins/MultiStepMovementPlugin.dll";
    }

    public static async Task Activate(WebApplicationFactory<Program> host, string gameId, TimeSpan timeout)
    {
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        using var activation = await admin.PutAsync($"/games/{gameId}/plugins/{Package}", null).WaitAsync(timeout);
        Assert.True(activation.StatusCode == HttpStatusCode.NoContent, await activation.Content.ReadAsStringAsync());
    }
}
