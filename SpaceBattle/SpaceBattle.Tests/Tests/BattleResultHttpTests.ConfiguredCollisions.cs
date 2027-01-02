using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using System.Net.Http.Json;
using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    private const string RulesPackage = "custom-collisions@1";

    private static object RulesFor(string first, string second, string? effect, string applyTo = "Second",
        bool transactions = false)
    {
        var parameters = new Dictionary<string, object>
        {
            [CollisionRules.Parameter] = effect is null ? Array.Empty<object>() :
                new[] { ContactRule(first, second, new { effect, applyTo }) },
            ["Transactions.Enabled"] = transactions
        };
        return new { plugins = new[] { RulesPackage }, parameters };
    }

    private static object ContactRule(string first, string second, params object[] effects) => new
    {
        match = new { first = new { kind = first }, second = new { kind = second } },
        effects
    };

    [Fact]
    public async Task Configured_Contact_Rejects_An_Unpublished_Effect_At_Proposal()
    {
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, RulesPackage, "CollisionRulesPlugin");
            using var first = Player(host, "p1");
            var path = $"/games/{GameId}/rules";
            using var lobby = await first.PostAsJsonAsync(path + "/lobby", new[] { "p1", "p2" });
            lobby.EnsureSuccessStatusCode();
            using var response = await first.PutAsJsonAsync(path,
                CurrentBattleTestConfiguration.Rules(RulesFor("Ship", "Ship", "MissingEffect")));
            Assert.False(response.IsSuccessStatusCode);
            Assert.Contains("MissingEffect", await response.Content.ReadAsStringAsync());
        });
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(5, true)]
    public async Task Configured_Contact_Pushes_Both_Ships_Apart_And_Applies_Damage_Once(int distance, bool bothMove)
    {
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, RulesPackage, "CollisionRulesPlugin");
            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            var rules = new[]
            {
                ContactRule("Station", "Ship", new { effect = "Destroy", applyTo = "Both" }),
                ContactRule("Ship", "Ship",
                    new { effect = "Damage", applyTo = "Both", parameters = new { amount = 3 } },
                    new { effect = "Knockback", applyTo = "Both", parameters = new { strength = distance } }),
                ContactRule("Ship", "Ship", new { effect = "Destroy", applyTo = "Both" })
            };
            await Start(first, second, new
            {
                plugins = new[] { RulesPackage },
                parameters = new Dictionary<string, object> { [CollisionRules.Parameter] = rules }
            });
            await Ship(first, "s2", "p1", 0);
            await Ship(second, "s1", "p2", bothMove ? 6 : 3);
            await CollisionTestGame(host).Enqueue(() =>
            {
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                var left = Items().Get("s2");
                var right = Items().Get("s1");
                if (bothMove)
                {
                    right.SetProperty("Direction", new Angle(Angle.Denominator / 2));
                    Order("p2", "s1", "Movement");
                }
                var facing = right.GetProperty("Direction");
                Order("p1", "s2", "Movement");
                CurrentBattleTestConfiguration.AdvanceRounds(1);

                Assert.Equal(new Vector(3 - distance, 0), left.GetProperty("Position"));
                Assert.Equal(new Vector(3 + distance, 0), right.GetProperty("Position"));
                Assert.Equal(facing, right.GetProperty("Direction"));
                Assert.Equal(new Angle(0), left.GetProperty("Direction"));
                Assert.Equal(7, left.GetProperty("Health"));
                Assert.Equal(7, right.GetProperty("Health"));
            }).WaitAsync(Timeout);
        });
    }

    [Fact]
    public async Task Discovered_Movement_Effect_Accumulates_Without_Changing_The_Next_Move()
    {
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, RulesPackage, "CollisionRulesPlugin");
            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            var movement = await first.GetFromJsonAsync<JsonElement>("/rule-library/plugins/movement-v1");
            var knockback = Assert.Single(movement.GetProperty("components").EnumerateArray(),
                item => item.GetProperty("name").GetString() == "Knockback");
            Assert.Equal("collision.effect", knockback.GetProperty("category").GetString());
            Assert.Equal(1, knockback.GetProperty("parameters").GetProperty("strength").GetInt32());
            var rule = ContactRule("Ship", "Ship",
                new { effect = "Knockback", applyTo = "Both", parameters = new { strength = 4 } },
                new { effect = "Knockback", applyTo = "First", parameters = new { strength = 2 } });
            await Start(first, second, new
            {
                plugins = new[] { RulesPackage },
                parameters = new Dictionary<string, object> { [CollisionRules.Parameter] = new[] { rule } }
            });
            await Ship(first, "s1", "p1", 0);
            await Ship(second, "s2", "p2", 3);
            await CollisionTestGame(host).Enqueue(() =>
            {
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                var moving = Items().Get("s1");
                var stationary = Items().Get("s2");
                Order("p1", "s1", "Movement");
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                Assert.Equal(new Vector(-3, 0), moving.GetProperty("Position"));
                Assert.Equal(new Vector(7, 0), stationary.GetProperty("Position"));
                Assert.Equal(int.MaxValue - 1, moving.GetProperty("Fuel"));
                Assert.Equal(int.MaxValue, stationary.GetProperty("Fuel"));
                Order("p1", "s1", "Movement");
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                Assert.Equal(new Vector(0, 0), moving.GetProperty("Position"));
                Assert.Equal(int.MaxValue - 2, moving.GetProperty("Fuel"));
            }).WaitAsync(Timeout);
        });
    }

    [Fact]
    public async Task External_Dll_Adds_A_Condition_Selector_And_Effect_For_A_New_Object_Kind()
    {
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, RulesPackage, "CollisionRulesPlugin");
            await PublishCollisionPackage(host, "extension-v1", "CollisionExtension");
            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            var catalog = await first.GetFromJsonAsync<JsonElement>("/rule-library/plugins/extension-v1");
            Assert.Equal(new[] { "DifferentKinds", "Drain", "Moving" },
                catalog.GetProperty("components").EnumerateArray()
                    .Select(item => item.GetProperty("name").GetString()).Order(StringComparer.Ordinal));
            var rule = new
            {
                match = new { first = new { kind = "Mine" }, second = new { kind = "Ship" }, condition = "DifferentKinds" },
                effects = new[] { new { effect = "Drain", applyTo = "Moving" }, new { effect = "Destroy", applyTo = "First" } }
            };
            await Start(first, second, new
            {
                plugins = new[] { RulesPackage, "extension-v1" },
                parameters = new Dictionary<string, object> { [CollisionRules.Parameter] = new[] { rule } }
            });
            await Ship(first, "s1", "p1", 0);
            await Ship(second, "s2", "p2", 50);
            await CollisionTestGame(host).Enqueue(() =>
            {
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                var mine = new GameItem(new Dictionary<string, object>
                {
                    ["Id"] = "z", ["Kind"] = "Mine", ["Position"] = new Vector(3, 0), ["Destroyed"] = false
                });
                Items().Add("z", mine);
                Order("p1", "s1", "Movement");
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                Assert.Equal(0, Items().Get("s1").GetProperty("Fuel"));
                Assert.True(BattleItemProperties.IsDestroyed(mine));
                Assert.False(BattleItemProperties.IsDestroyed(Items().Get("s1")));
            }).WaitAsync(Timeout);
        });
    }

    [Fact]
    public async Task Configured_Contact_With_A_Mine_Consumes_A_Projectile_After_Restore()
    {
        var store = new MemorySnapshotStore(new());
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, RulesPackage, "CollisionRulesPlugin");
            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            await Start(first, second, RulesFor("Projectile", "Mine", "Destroy"));
            await Ship(first, "s1", "p1", 0);
            await Ship(second, "s2", "p2", 30);
            await CollisionTestGame(host).Enqueue(() => CurrentBattleTestConfiguration.AdvanceRounds(1)).WaitAsync(Timeout);
            await host.Services.GetRequiredService<IBattleApplication>().Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        });
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, RulesPackage, "CollisionRulesPlugin");
            await host.Services.GetRequiredService<IBattleApplication>().Runtime.Restore(store).WaitAsync(Timeout);
            await CollisionTestGame(host).Enqueue(() =>
            {
                var mine = new GameItem(new Dictionary<string, object>
                {
                    ["Id"] = "mine", ["Kind"] = "Mine", ["Position"] = new Vector(2, 0), ["Destroyed"] = false
                });
                Items().Add("mine", mine);
                var shot = AddProjectile(Items().Get("s1"), new Vector(0, 0));
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                Assert.True(BattleItemProperties.IsDestroyed(mine));
                Assert.DoesNotContain(shot, Items().GetSnapshot());
            }).WaitAsync(Timeout);
        });
    }

    [Theory]
    [InlineData("0", false)]
    [InlineData("z", false)]
    [InlineData("z", true)]
    public async Task Configured_Contacts_Preserve_Projectile_Retirement_And_Friendly_Filter(string targetId, bool replace)
    {
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, RulesPackage, "CollisionRulesPlugin");
            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            var rule = ContactRule("Projectile", "Ship", new { effect = "Destroy", applyTo = "Second" });
            await Start(first, second, new
            {
                plugins = new[] { RulesPackage },
                parameters = new Dictionary<string, object> { [CollisionRules.Parameter] = replace ? new[] { rule } : Array.Empty<object>() }
            });
            await Ship(first, "s1", "p1", 0);
            await Ship(second, targetId, "p2", 3);
            await CollisionTestGame(host).Enqueue(() =>
            {
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                var shooter = Items().Get("s1");
                var target = Items().Get(targetId);
                var shot = AddProjectile(shooter, new Vector(0, 0));
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                Assert.Equal(replace, BattleItemProperties.IsDestroyed(target));
                Assert.Equal(replace ? 10 : 9, target.GetProperty("Health"));
                Assert.Equal(10, shooter.GetProperty("Health"));
                Assert.DoesNotContain(shot, Items().GetSnapshot());
            }).WaitAsync(Timeout);
        });
    }
}
