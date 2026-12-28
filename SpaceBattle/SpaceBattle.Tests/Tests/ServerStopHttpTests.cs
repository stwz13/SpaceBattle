using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ServerStopHttpTests
{
    [Fact]
    public void Shutdown_Composition_Requires_All_Of_Its_Dependencies()
    {
        var access = new ServerStopAccess(new ConfigurationBuilder().Build());
        var shutdown = new ServerStopLifecycle(() => Moq.Mock.Of<IServer>());
        var lifetime = Moq.Mock.Of<IHostApplicationLifetime>();
        Assert.Throws<ArgumentNullException>("configuration", () => new ServerStopAccess(null!));
        Assert.Throws<ArgumentNullException>("server", () => new ServerStopLifecycle(null!));
        Assert.Throws<ArgumentNullException>("access", () => new ServerStopEndpoints(null!, shutdown, lifetime, null!));
        Assert.Throws<ArgumentNullException>("shutdown", () => new ServerStopEndpoints(access, null!, lifetime, null!));
        Assert.Throws<ArgumentNullException>("lifetime", () => new ServerStopEndpoints(access, shutdown, null!, null!));
    }

    [Fact]
    public async Task Only_The_First_Shutdown_Mode_Is_Accepted()
    {
        var server = new Moq.Mock<IServer>(Moq.MockBehavior.Strict);
        var shutdown = new ServerStopLifecycle(() => server.Object);
        Assert.True(shutdown.TryRequest(ServerStopMode.Soft));
        Assert.False(shutdown.TryRequest(ServerStopMode.Hard));

        await shutdown.StoppingAsync(CancellationToken.None);

        server.VerifyNoOtherCalls();
    }

    private const string Token = "server-stop-test-operator-token-012345";
    private const string StopPath = "/operations/server/stop";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData("soft", true)]
    [InlineData("hard", false)]
    public async Task Authorized_Stop_Ends_The_Host_And_Applies_The_Selected_Mode(string mode, bool savesSnapshot)
    {
        await using var app = new StopHost();
        using var client = CreateClient(app, Token);
        var application = app.Services.GetRequiredService<IBattleApplication>();
        var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = lifetime.ApplicationStopped.Register(() => stopped.TrySetResult());
        var worker = Assert.Single(application.Runtime.Server.Targets).Thread;

        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        worker.Add(new CallbackCommand(() =>
        {
            entered.SetResult();
            release.Wait(Timeout);
        }));
        await entered.Task.WaitAsync(Timeout);

        var processed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        worker.Add(new CallbackCommand(() => processed.SetResult()));
        try
        {
            using var response = await client.PostAsync($"{StopPath}/{mode}", null).WaitAsync(Timeout);
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

            if (!savesSnapshot)
            {
                await WaitUntilUnrouted(application.Runtime.Server);
                using var repeat = await client.PostAsync($"{StopPath}/soft", null).WaitAsync(Timeout);
                Assert.Equal(HttpStatusCode.Conflict, repeat.StatusCode);
            }
        }
        finally { release.Set(); }

        await stopped.Task.WaitAsync(Timeout);
        Assert.False(application.Runtime.Server.IsRunning);
        Assert.Equal(savesSnapshot, processed.Task.IsCompletedSuccessfully);
        Assert.Equal(savesSnapshot, app.Snapshots.GameIds.Contains("demo"));
    }

    [Theory]
    [InlineData(null, Token, HttpStatusCode.NotFound)]
    [InlineData("short", Token, HttpStatusCode.NotFound)]
    [InlineData(Token, null, HttpStatusCode.Unauthorized)]
    [InlineData(Token, "wrong", HttpStatusCode.Unauthorized)]
    public async Task Stop_Requires_A_Configured_Operator_Token(string? configured, string? supplied, HttpStatusCode status)
    {
        await using var app = new StopHost(configured);
        using var client = CreateClient(app, supplied);

        using var soft = await client.PostAsync($"{StopPath}/soft", null);
        using var hard = await client.PostAsync($"{StopPath}/hard", null);

        Assert.Equal(status, soft.StatusCode);
        Assert.Equal(status, hard.StatusCode);
        Assert.True(app.Services.GetRequiredService<IBattleApplication>().Runtime.Server.IsRunning);
    }

    [Fact]
    public async Task Stop_Rejects_Plain_Http_From_A_Remote_Address()
    {
        await using var app = new StopHost();
        var response = await app.Server.SendAsync(context =>
        {
            context.Request.Method = "POST";
            context.Request.Scheme = "http";
            context.Request.Path = $"{StopPath}/hard";
            context.Request.Headers.Authorization = $"Bearer {Token}";
            context.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.1");
        });

        Assert.Equal(StatusCodes.Status403Forbidden, response.Response.StatusCode);
        Assert.True(app.Services.GetRequiredService<IBattleApplication>().Runtime.Server.IsRunning);
    }

    [Theory]
    [InlineData("Bearer")]
    [InlineData("Basic server-stop-test-operator-token-012345")]
    public async Task Stop_Rejects_Authorization_Without_A_Bearer_Value(string authorization)
    {
        await using var app = new StopHost();
        using var client = CreateClient(app, null);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{StopPath}/hard");
        request.Headers.TryAddWithoutValidation("Authorization", authorization);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(app.Services.GetRequiredService<IBattleApplication>().Runtime.Server.IsRunning);
    }

    private static HttpClient CreateClient(StopHost app, string? token)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        if (token is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task WaitUntilUnrouted(IServerAvailability server)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (server.IsRunning) await Task.Delay(10, timeout.Token);
    }

    private sealed class StopHost(string? token = Token) : WebApplicationFactory<HttpFixture>
    {
        public MemorySnapshotStore Snapshots { get; } = new(new ConcurrentDictionary<string, string>());

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Server:Shutdown:OperatorToken"] = token }));
            builder.ConfigureServices(services =>
            {
                services.AddShared(new WorkerSettings(Threads: 1));
                services.AddShared(new BattleOptions
                {
                    World = { Games = ["demo"] },
                    Snapshots = { SnapshotOnStop = true },
                    ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings()
                });
                services.AddShared<ISnapshotStore>(Snapshots);
            });
        }
    }
}
