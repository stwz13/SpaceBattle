using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    private const string CollisionCatalogToken = "collision-test-operator";

    [Theory]
    [InlineData("Damage", 7, false, 3)]
    [InlineData("Destroy", 10, true, 3)]
    [InlineData("Knockback", 10, false, 4)]
    public async Task Published_Collision_Package_Changes_A_Projectile_Impact(
        string effect, int health, bool destroyed, int x)
    {
        await WithCollisionCatalog(async host =>
        {
            const string package = RulesPackage;
            await PublishCollisionPackage(host, package, "CollisionRulesPlugin");
            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            var catalog = await first.GetFromJsonAsync<JsonElement>("/rule-library");
            Assert.Contains(package, catalog.GetProperty("plugins").Deserialize<string[]>()!);
            var description = await first.GetFromJsonAsync<JsonElement>($"/rule-library/plugins/{package}");
            Assert.True(description.GetProperty("requiresGameStart").GetBoolean());

            await Start(first, second, new
            {
                plugins = new[] { package },
                parameters = new Dictionary<string, object>
                {
                    [CollisionRules.Parameter] = new[]
                    {
                        ContactRule("Projectile", "Ship", new { effect, applyTo = "Second",
                            parameters = effect == "Damage" ? (object)new { amount = 3 } :
                                effect == "Knockback" ? new { strength = 1 } : new { } })
                    }
                }
            });
            await Ship(first, "s1", "p1", 0);
            await Ship(second, "s2", "p2", 3);
            await CollisionTestGame(host).Enqueue(() =>
            {
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                var shot = AddProjectile(Items().Get("s1"), new Vector(0, 0));
                shot.SetProperty(nameof(IDamageSource.Damage), 3);
                CurrentBattleTestConfiguration.AdvanceRounds(1);

                AssertCollisionTarget(health, destroyed, x);
                Assert.DoesNotContain(shot, Items().GetSnapshot());
            }).WaitAsync(Timeout);
        });
    }

    [Theory]
    [InlineData(null, 10, true, 0)]
    [InlineData("Damage", 9, false, 0)]
    [InlineData("Knockback", 10, false, 1)]
    [InlineData("Destroy", 10, true, 0)]
    public async Task The_Selected_Profile_Also_Applies_To_Meteors(
        string? effect, int health, bool destroyed, int x)
    {
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, RulesPackage, "CollisionRulesPlugin");
            string[] packages = ["meteors-v1", RulesPackage];
            object[] rules = effect is null ? [] : [ContactRule("Meteor", "Ship", new { effect, applyTo = "Second" })];
            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            await Start(first, second, new
            {
                plugins = packages,
                parameters = new Dictionary<string, object>
                {
                    [CollisionRules.Parameter] = rules,
                    ["Battle.Meteors"] = new { intervalRounds = 2, speed = 2, maxActive = 1 }
                }
            });
            await Ship(first, "s1", "p1", 15);
            await Ship(second, "s2", "p2", 0);
            await CollisionTestGame(host).Enqueue(() =>
            {
                CurrentBattleTestConfiguration.AdvanceRounds(4);
                AssertCollisionTarget(health, destroyed, x);
                Assert.DoesNotContain(Items().GetSnapshot(), item => Equals(item.GetProperty("Kind"), "Meteor"));
            }).WaitAsync(Timeout);
        });
    }

    [Fact]
    public async Task A_Failed_Collision_Write_Is_Rolled_Back_And_Does_Not_Retire_The_Projectile()
    {
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, RulesPackage, "CollisionRulesPlugin");
            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            await Start(first, second, RulesFor("Projectile", "Ship", "Knockback", transactions: true));
            await Ship(first, "s1", "p1", 0);
            await Ship(second, "s2", "p2", 3);
            await CollisionTestGame(host).Enqueue(() =>
            {
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                var items = Items();
                var target = items.Get("s2");
                var proxy = new Mock<IGameItem>();
                proxy.Setup(x => x.GetProperty(It.IsAny<string>())).Returns((string name) => target.GetProperty(name));
                proxy.Setup(x => x.SetProperty(It.IsAny<string>(), It.IsAny<object>())).Callback((string name, object value) =>
                {
                    target.SetProperty(name, value);
                    if (name == nameof(IMoving.Position) && Equals(value, new Vector(4, 0)))
                        throw new InvalidOperationException("knockback write failed");
                });
                Assert.True(items.Remove("s2"));
                items.Add("s2", proxy.Object);
                var shot = AddProjectile(items.Get("s1"), new Vector(0, 0));

                var error = Assert.Throws<InvalidOperationException>(() => CurrentBattleTestConfiguration.AdvanceRounds(1));
                Assert.Equal("knockback write failed", error.Message);
                AssertCollisionTarget(10, false, 3);
                Assert.Contains(shot, items.GetSnapshot());
            }).WaitAsync(Timeout);
        });
    }

    [Theory]
    [InlineData("CollisionRulesPlugin", "Collisions")]
    [InlineData("CollisionExtension", "rule component")]
    public async Task Duplicate_Collision_Exports_Are_Rejected_At_Proposal(string plugin, string conflict)
    {
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, "profile-a", plugin);
            await PublishCollisionPackage(host, "profile-b", plugin);
            using var first = Player(host, "p1");
            var path = $"/games/{GameId}/rules";
            using var lobby = await first.PostAsJsonAsync(path + "/lobby", new[] { "p1", "p2" });
            lobby.EnsureSuccessStatusCode();
            using var proposal = await first.PutAsJsonAsync(path, CurrentBattleTestConfiguration.Rules(
                new { plugins = new[] { "profile-a", "profile-b" } }));
            Assert.Equal(HttpStatusCode.Conflict, proposal.StatusCode);
            Assert.Contains(conflict, await proposal.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        });
    }

    private static void AssertCollisionTarget(int health, bool destroyed, int x)
    {
        var target = Items().Get("s2");
        Assert.Equal(health, target.GetProperty("Health"));
        Assert.Equal(destroyed, target.GetProperty(nameof(IDestructible.Destroyed)));
        Assert.Equal(new Vector(x, 0), target.GetProperty(nameof(IMoving.Position)));
    }

    private static IManagedGameHost CollisionTestGame(WebApplicationFactory<HttpFixture> host) =>
        Assert.IsAssignableFrom<IManagedGameHost>(host.Services.GetRequiredService<IBattleApplication>().Runtime.Find(GameId));

    private static async Task WithCollisionCatalog(
        Func<WebApplicationFactory<HttpFixture>, Task> test)
    {
        // Loaded plugin DLLs remain mapped on Windows for the lifetime of the test process.
        var storage = Path.Combine(AppContext.BaseDirectory, "TestResults", "collision-packages", Guid.NewGuid().ToString("N"));
        await using var root = new Factory();
        await using var host = root.WithWebHostBuilder(builder => builder
            .WithControlledRounds(TimeProvider.System)
            .UseSetting("Transactions:Enabled", "true")
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Server:GamePlugins:Storage"] = storage,
                ["Server:GamePlugins:AdminToken"] = CollisionCatalogToken,
                ["Server:GamePlugins:Packages:meteors-v1"] = "MeteorsPlugin.dll",
                ["Server:GamePlugins:Settings:meteors-v1"] = """{"LeftX":-4,"RightX":4,"MinY":0,"MaxY":1,"MaxActive":1}"""
            })));
        await test(host);
    }

    private static async Task PublishCollisionPackage(
        WebApplicationFactory<HttpFixture> host, string package, string assembly)
    {
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CollisionCatalogToken);
        using var body = new ByteArrayContent(await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, assembly + ".dll")));
        body.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        using var reply = await admin.PutAsync($"/rule-library/plugins/{package}", body);
        Assert.True(reply.StatusCode == HttpStatusCode.Created, await reply.Content.ReadAsStringAsync());
    }
}
