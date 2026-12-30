using App;
using App.Scopes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class RuntimeFixtureIsolationTests
{
    [Fact]
    public async Task Managed_game_does_not_inherit_commands_left_on_the_test_thread()
    {
        await using var fixture = CreateWithOccupiedCommand();
        using (fixture.Scope.Enter())
        {
            new RegisterIoCDependencyCodeGeneration().Execute();
            new RegisterIoCDependencyMacroCommand().Execute();
            new RegisterIoCDependencyActionComposition().Execute();
            new RegisterIoCDependencyContextActionComposition().Execute();
        }
        await fixture.Runtime.Start("match").Execute(BattleTestPlugins.InstallInManagedGame)
            .WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static RuntimeFixture CreateWithOccupiedCommand()
    {
        new InitCommand().Execute();
        var previous = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create"));
        using var entered = previous.Enter();
        RuntimeFixture.Register(GeneratedNames.CommandDependency(typeof(CheckFuelCommand)), _ => new object());
        return new RuntimeFixture(1);
    }
}
