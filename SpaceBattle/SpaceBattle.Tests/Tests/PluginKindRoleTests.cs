using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class PluginKindRoleTests
{
    [Fact]
    public async Task Roles_are_derived_from_the_active_packages_of_each_game()
    {
        await using var fixture = new RuntimeFixture(1);
        using (fixture.Scope.Enter()) new RegisterIoCDependencyMacroCommand().Execute();
        var fleet = GamePluginPackage.Prepare("cruiser", [new GameMechanic(r =>
            r.RegisterItemKind(new GamePluginItemKind("Cruiser", ["Owner"], false)
                { Roles = ["Battle.Ship", "Carrier"] }))]);
        var neutral = GamePluginPackage.Prepare("cargo", [new GameMechanic(r =>
            r.RegisterItemKind(new GamePluginItemKind("Cargo", ["Owner"], false)))]);
        foreach (var package in new[] { fleet, neutral })
        {
            await fixture.Runtime.Start(Guid.NewGuid().ToString()).Enqueue(() =>
            {
                RegisterIoCDependencyGamePlugins.Activate(package);
                IEnumerable<string> Kinds(string role) =>
                    App.Ioc.Resolve<IEnumerable<string>>(GamePluginDependencies.KindsByRole, role);
                var cruiser = new TestGameItem();
                cruiser.SetProperty("Kind", "Cruiser");
                Assert.Equal(package == fleet, new BattleShipKindClassifier(Kinds("Battle.Ship")).IsShip(cruiser));
                Assert.Equal(Kinds("Battle.Ship"), Kinds("Carrier"));
                Assert.Empty(Kinds("Unknown"));
            }).WaitAsync(TimeSpan.FromSeconds(10));
        }
    }
}
