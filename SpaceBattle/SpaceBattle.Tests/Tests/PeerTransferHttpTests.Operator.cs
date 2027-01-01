using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public partial class PeerTransferHttpTests
{
    private const string OperatorToken = "operator-transfer-test-token-0000000000";
    private const string Operations = "/operations/transfers";

    [Theory]
    [InlineData(null, HttpStatusCode.NotFound)]
    [InlineData("short", HttpStatusCode.NotFound)]
    public async Task Operator_Routes_Require_An_Explicit_Long_Token(string? token, HttpStatusCode status)
    {
        await using var source = new Host("demo");
        await using var app = WithOperator(source, token);
        using var client = AsOperator(app);

        using var response = await client.GetAsync(Operations);

        Assert.Equal(status, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Basic credentials")]
    [InlineData("Bearer wrong-token")]
    [InlineData("Bearer")]
    public async Task Unauthorized_Requests_Do_Not_List_Or_Transfer_Games(string? authorization)
    {
        await using var source = new Host("demo");
        await using var app = WithOperator(source);
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        if (authorization is not null) client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", authorization);

        using var catalog = await client.GetAsync(Operations);
        using var transfer = await client.PostAsJsonAsync(Operations, new { gameId = "demo", destination = "target" });

        Assert.Equal(HttpStatusCode.Unauthorized, catalog.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, transfer.StatusCode);
    }

    [Theory]
    [InlineData("192.0.2.1", 403)]
    [InlineData(null, 403)]
    [InlineData("::ffff:127.0.0.1", 200)]
    [InlineData("127.0.0.1", 200)]
    public async Task Plain_Http_Operator_Requests_Require_Loopback(string? address, int status)
    {
        await using var source = new Host("demo");
        await using var app = WithOperator(source);
        using var client = AsOperator(app);

        var response = await app.Server.SendAsync(context =>
        {
            context.Request.Scheme = "http";
            context.Request.Path = Operations;
            context.Request.Headers.Authorization = "Bearer " + OperatorToken;
            context.Connection.RemoteIpAddress = address is null ? null : IPAddress.Parse(address);
        });

        Assert.Equal(status, response.Response.StatusCode);
    }

    [Theory]
    [InlineData("null", "application/json", 400)]
    [InlineData("{", "application/json", 400)]
    [InlineData("{\"gameId\":\" \",\"destination\":\"target\"}", "application/json", 400)]
    [InlineData("{\"gameId\":\"demo\"}", "application/json", 400)]
    [InlineData("{}", "text/plain", 415)]
    [InlineData("{\"gameId\":\"demo\",\"destination\":\"other\"}", "application/json", 404)]
    public async Task Invalid_Transfer_Requests_Leave_The_Game_Running(string json, string mediaType, int status)
    {
        await using var source = new Host("demo");
        await using var app = WithOperator(source);
        using var client = AsOperator(app);
        using var body = new StringContent(json, Encoding.UTF8, mediaType);

        using var response = await client.PostAsync(Operations, body);

        Assert.Equal((HttpStatusCode)status, response.StatusCode);
        Assert.Equal(RunningHostPhase.Instance, Assert.Single(app.Services.GetRequiredService<IBattleApplication>().Runtime.Games).State);
    }

    [Fact]
    public async Task Large_Transfer_Bodies_Are_Rejected_With_Or_Without_Content_Length()
    {
        await using var source = new Host("demo");
        await using var app = WithOperator(source);
        using var client = AsOperator(app);
        var bytes = Encoding.UTF8.GetBytes(new string(' ', 4097));
        using var known = new ByteArrayContent(bytes);
        known.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        using var streamed = new HttpRequestMessage(HttpMethod.Post, Operations) { Content = new ByteArrayContent(bytes) };
        streamed.Headers.TransferEncodingChunked = true;
        streamed.Content.Headers.ContentType = known.Headers.ContentType;

        using var one = await client.PostAsync(Operations, known);
        using var two = await client.SendAsync(streamed);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, one.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, two.StatusCode);
    }

    [Fact]
    public async Task Authorized_Operator_Can_List_Configured_Peers_And_Transfer_A_Running_Game()
    {
        await using var target = new Host("other");
        await using var source = new Host("demo", () => target.Server.CreateHandler());
        await using var app = WithOperator(source);
        using var client = AsOperator(app);
        using var missing = await client.PostAsJsonAsync(Operations, new { gameId = "missing", destination = "target" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var before = await client.GetFromJsonAsync<JsonElement>(Operations);
        Assert.Equal("demo", Assert.Single(before.GetProperty("games").EnumerateArray()).GetString());
        Assert.Equal("target", Assert.Single(before.GetProperty("destinations").EnumerateArray()).GetString());
        var targetInfo = Assert.Single(before.GetProperty("targets").EnumerateArray());
        Assert.False(targetInfo.GetProperty("isLoopback").GetBoolean());
        Assert.DoesNotContain("https://target", before.GetRawText(), StringComparison.Ordinal);

        using var moved = await client.PostAsJsonAsync(Operations, new { gameId = "demo", destination = "target" }).WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);
        Assert.Equal(RunningHostPhase.Instance, Assert.IsAssignableFrom<IManagedGameHost>(target.Runtime.Find("demo")).State);

        var after = await client.GetFromJsonAsync<JsonElement>(Operations);
        Assert.Empty(after.GetProperty("games").EnumerateArray());
        using var repeat = await client.PostAsJsonAsync(Operations, new { gameId = "demo", destination = "target" });
        Assert.Equal(HttpStatusCode.Conflict, repeat.StatusCode);
    }

    [Fact]
    public async Task Catalog_Preserves_Substitute_Remotes_And_Describes_Configured_Address_Types()
    {
        await using var source = new Host("demo");
        await using var app = source.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ServerTransfer:OperatorToken"] = OperatorToken,
                ["ServerTransfer:RoutesPath"] = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()),
                ["ServerTransfer:Peers:local"] = "http://127.0.0.1:5200",
                ["ServerTransfer:Peers:network"] = "https://battle-b.example:5200",
            });
        }).ConfigureServices(services =>
        {
            var stub = Moq.Mock.Of<IRemoteServer>();
            services.AddShared<IReadOnlyDictionary<string, IRemoteServer>>(
                new Dictionary<string, IRemoteServer> { ["local"] = stub, ["network"] = stub, ["custom"] = stub });
        }));
        using var client = AsOperator(app);

        var response = await client.GetFromJsonAsync<JsonElement>(Operations);

        var targets = response.GetProperty("targets").EnumerateArray().ToDictionary(
            item => item.GetProperty("name").GetString()!, item => item.GetProperty("isLoopback"));
        Assert.True(targets["local"].GetBoolean());
        Assert.False(targets["network"].GetBoolean());
        Assert.Equal(JsonValueKind.Null, targets["custom"].ValueKind);
        Assert.DoesNotContain("battle-b.example", response.GetRawText(), StringComparison.Ordinal);
    }

    private static WebApplicationFactory<HttpFixture> WithOperator(Host host, string? token = OperatorToken) =>
        host.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["ServerTransfer:OperatorToken"] = token })));

    private static HttpClient AsOperator(WebApplicationFactory<HttpFixture> app)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", OperatorToken);
        return client;
    }
}
