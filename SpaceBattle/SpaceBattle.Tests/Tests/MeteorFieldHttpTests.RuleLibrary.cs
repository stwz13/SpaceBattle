using System.Net;
using Microsoft.AspNetCore.TestHost;
using System.Net.Http.Json;
using System.Text.Json;
using App;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class MeteorFieldHttpTests
{
    [Theory]
    [InlineData("movement-v1", "Ship.Speed", "null")]
    [InlineData("shooting-v1", "Shooting.Projectile", "null")]
    [InlineData("battle-limits-v1", "Battle.Limits", """{"battleRounds":600,"projectileRounds":30}""")]
    public async Task Catalog_Returns_Json_With_The_Declared_Rule_Default(string package, string ruleName, string expectedDefaults)
    {
        await using var host = new Factory(new TestClock());
        using var caller = host.CreateClient();

        using var response = await caller.GetAsync($"/rule-library/plugins/{package}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var plugin = await response.Content.ReadFromJsonAsync<JsonElement>();
        var rule = Assert.Single(plugin.GetProperty("rules").EnumerateArray(),
            entry => entry.GetProperty("name").GetString() == ruleName);
        using var expected = JsonDocument.Parse(expectedDefaults);
        Assert.True(JsonElement.DeepEquals(expected.RootElement, rule.GetProperty("defaults")));
    }

    [Theory]
    [InlineData("invalid~name")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Publishing_Rejects_Invalid_Package_Identifiers(string name)
    {
        await using var host = new Factory(new TestClock());
        using var caller = host.CreateClient();
        caller.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", OperatorToken);

        using var response = await caller.PutAsync($"/rule-library/plugins/{name}", new ByteArrayContent([]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("versioned plugin identifier", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Publishing_Rejects_Large_Declared_Uploads_Before_Processing_The_Assembly()
    {
        await using var host = new Factory(new TestClock());
        using var caller = host.CreateClient();
        caller.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", OperatorToken);
        using var content = new ByteArrayContent(new byte[8 * 1024 * 1024 + 1]);

        using var response = await caller.PutAsync("/rule-library/plugins/large@1", content);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task Publishing_Rejects_Oversized_Streams_And_Leaves_No_Published_Package()
    {
        await using var host = new Factory(new TestClock());
        using var caller = host.CreateClient();
        caller.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", OperatorToken);
        const string name = "large-test_plugin.v1@1";
        using var body = new MemoryStream(new byte[8 * 1024 * 1024 + 1]);
        var response = await host.Server.SendAsync(context =>
        {
            context.Request.Method = "PUT";
            context.Request.Path = $"/rule-library/plugins/{name}";
            context.Request.Headers.Authorization = $"Bearer {OperatorToken}";
            context.Request.Body = body;
        });

        Assert.Equal(400, response.Response.StatusCode);
        using var reader = new StreamReader(response.Response.Body);
        Assert.Contains("upload size limit", await reader.ReadToEndAsync());
        var library = await caller.GetFromJsonAsync<JsonElement>("/rule-library");
        Assert.DoesNotContain(library.GetProperty("plugins").EnumerateArray(), entry => entry.GetString() == name);
    }

    [Fact]
    public async Task Published_Packages_Are_Selected_Before_Start_And_Actions_Are_Limited_To_The_Agreed_List()
    {
        await using var host = new Factory(new TestClock());
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        using var denied = await first.PutAsync($"/rule-library/plugins/{Package}", new ByteArrayContent([]));
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using var caller = host.CreateClient();
        caller.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", OperatorToken);
        using var invalidDll = await caller.PutAsync("/rule-library/plugins/bad@1", new ByteArrayContent([1, 2, 3]));
        Assert.Equal(HttpStatusCode.BadRequest, invalidDll.StatusCode);
        using var invalidName = await caller.PutAsync("/rule-library/plugins/-bad", new ByteArrayContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, invalidName.StatusCode);
        await Publish(host);
        using var duplicate = await Upload(host);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var library = await first.GetFromJsonAsync<JsonElement>("/rule-library");
        Assert.Contains(library.GetProperty("plugins").EnumerateArray(), entry => entry.GetString() == Package);
        var plugin = await first.GetFromJsonAsync<JsonElement>($"/rule-library/plugins/{Package}");
        Assert.Equal("Meteor", plugin.GetProperty("itemKinds")[0].GetProperty("name").GetString());

        await Start(first, second, 1);
        await Ship(first, "s1", "p1", 0, 10);
        await Ship(second, "s2", "p2", 0, 20);
        using var order = await first.PostAsJsonAsync("/messages", new
        {
            gameId = GameId, command = FleetOrderCommand.Name, args = new { id = "s1", action = "Rotation" },
        });
        Assert.Equal(HttpStatusCode.Accepted, order.StatusCode);
        var game = Assert.IsAssignableFrom<IManagedGameHost>(host.Runtime.Find(GameId));
        await game.Enqueue(() =>
        {
            var ship = Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage).Get("s1");
            Assert.Equal(new Angle(2), ship.GetProperty("Direction"));
            var message = new AuthenticatedMessage(new Message(GameId, FleetOrderCommand.Name,
                JsonSerializer.SerializeToElement(new { id = "s1", action = "Shooting" })), "p1");
            var command = Ioc.Resolve<global::Platform.Runtime.ICommand>(MessageDependencies.CommandKey(FleetOrderCommand.Name), message);
            Assert.Throws<UnauthorizedAccessException>(command.Execute);
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task The_Same_Package_Activates_On_A_Live_Battle_After_Both_Players_Confirm()
    {
        var clock = new TestClock();
        await using var host = new Factory(clock);
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Publish(host);
        await Lobby(first);
        using var invalid = await first.PutAsJsonAsync(Rules, CurrentBattleTestConfiguration.Rules(new
        {
            actions = new Dictionary<string, string[]> { ["Movement"] = ["Commands.SpaceBattle_Lib_MoveCommand"] },
            availableActions = new[] { "Movement" },
        }));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var draft = await first.PutAsJsonAsync(Rules, CurrentBattleTestConfiguration.Rules(new { availableActions = new[] { "Rotation" } }));
        draft.EnsureSuccessStatusCode();
        foreach (var player in new[] { first, second })
        {
            using var confirm = await player.PostAsync(Rules + "/1/confirm", null);
            confirm.EnsureSuccessStatusCode();
        }
        using var started = await first.PostAsync(Rules + "/1/start", null);
        started.EnsureSuccessStatusCode();
        await Ship(first, "s1", "p1", 0, 10);
        await Ship(second, "s2", "p2", 0, 20);
        await Eventually(async () => (await Observe(first)).Progress?.HasStarted == true);
        var game = Assert.IsAssignableFrom<IManagedGameHost>(host.Runtime.Find(GameId));
        var identity = game.Game;
        var runner = game.Runner;
        var thread = game.Thread;
        clock.Advance(10);
        Assert.Empty(await Meteors(first));

        using var proposal = await first.PutAsJsonAsync(Rules + "/live", CurrentBattleTestConfiguration.Rules(new
        {
            plugins = new[] { Package }, availableActions = new[] { "Rotation" },
        }));
        Assert.True(proposal.IsSuccessStatusCode, await proposal.Content.ReadAsStringAsync());
        var revision = (await proposal.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revision").GetGuid();
        var pending = await second.GetFromJsonAsync<JsonElement>(Rules + "/live");
        Assert.Equal(revision, pending.GetProperty("revision").GetGuid());
        var change = $"{Rules}/live/{revision}";
        using var stale = await first.PostAsync($"{Rules}/live/{Guid.NewGuid()}/confirm", null);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var tooEarly = await first.PostAsync(change + "/apply", null);
        Assert.Equal(HttpStatusCode.Conflict, tooEarly.StatusCode);
        foreach (var player in new[] { first, second })
        {
            using var confirm = await player.PostAsync(change + "/confirm", null);
            confirm.EnsureSuccessStatusCode();
        }
        using var applied = await first.PostAsync(change + "/apply", null);
        Assert.True(applied.IsSuccessStatusCode, await applied.Content.ReadAsStringAsync());
        Assert.Empty(await Meteors(first));
        await Advance(host, 2);
        await Eventually(async () => (await Meteors(first)).Length == 1);

        using var removal = await first.PutAsJsonAsync(Rules + "/live", new
        {
            plugins = Array.Empty<string>(), availableActions = Array.Empty<string>(),
        });
        removal.EnsureSuccessStatusCode();
        var proposedRemoval = (await removal.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revision").GetGuid();
        foreach (var player in new[] { first, second })
        {
            using var confirm = await player.PostAsync($"{Rules}/live/{proposedRemoval}/confirm", null);
            confirm.EnsureSuccessStatusCode();
        }
        using var removalResult = await first.PostAsync($"{Rules}/live/{proposedRemoval}/apply", null);
        Assert.Equal(HttpStatusCode.Conflict, removalResult.StatusCode);

        Assert.Same(identity, game.Game);
        Assert.Same(runner, game.Runner);
        Assert.Same(thread, game.Thread);
        var snapshot = await game.PauseAndSnapshot().WaitAsync(Timeout);
        using var document = JsonDocument.Parse(snapshot);
        var gamePlugins = document.RootElement.GetProperty("extensions").GetProperty("gamePlugins");
        Assert.Contains(gamePlugins.EnumerateArray(), entry => entry.GetString() == Package);
        Assert.True(document.RootElement.GetProperty("extensions").GetProperty("pluginState").TryGetProperty("Battle.Meteors", out _));
    }
}
