using App;
using SpaceBattle.Lib;
using Steps = SpaceBattle.Lib.RegisterIoCDependencyPluginBuildStep;

namespace SpaceBattle.Tests;

public sealed class PluginBuildStepTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Rejected_Build_Preserves_Active_Scope_And_Can_Be_Retried(bool early)
    {
        await using var fixture = new RuntimeFixture(1);
        var events = new List<string>();
        var rejected = true;
        var key = GamePluginService<string>.Declare("Plugins.Builder.Value");
        var first = GamePluginPackage.Prepare("first", [new GameMechanic(r => r.RegisterService(key, _ => "active"))]);
        var next = GamePluginPackage.Prepare("second", [new GameMechanic(r =>
            r.RegisterCommand("Plugins.Builder.Next", (_, _) => new CallbackCommand(() => { })))]);
        using (fixture.Scope.Enter())
        {
            new RegisterIoCDependencyMacroCommand().Execute();
            Steps.BeforeBindings("02", () => new ProbePluginBuildStep(_ => events.Add("second")));
            Steps.BeforeBindings("01", () => new ProbePluginBuildStep(packages =>
            {
                events.Add("first");
                IoCRegistrar.Register("Tests.Selection", _ => string.Join(",", packages.Select(p => p.Name)));
                if (packages.Count == 2 && rejected && early) throw new InvalidOperationException("early");
            }));
            Steps.AfterBindings("check", () => new ProbePluginBuildStep(packages =>
            {
                events.Add("after");
                if (packages.Count == 2 && rejected)
                {
                    Assert.True(ScopeExecution.TryResolve<Platform.Runtime.ICommand>("Plugins.Builder.Next", out _));
                    throw new InvalidOperationException("late");
                }
            }));
        }
        var game = fixture.Runtime.Start("game");
        await game.Enqueue(() =>
        {
            RegisterIoCDependencyGamePlugins.Activate(first);
            Assert.Equal(["first", "second", "after"], events);
            events.Clear();
            var error = Assert.Throws<InvalidOperationException>(() => RegisterIoCDependencyGamePlugins.Activate(next));
            Assert.Equal(early ? "early" : "late", error.Message);
            Assert.Equal(early ? ["first"] : new[] { "first", "second", "after" }, events);
            Assert.Equal(["first"], RegisterIoCDependencyGamePlugins.ReadConfiguration().Packages);
            Assert.Equal("active", Ioc.Resolve<string>(key.Key));
            Assert.Equal("first", Ioc.Resolve<string>("Tests.Selection"));
            Assert.False(ScopeExecution.TryResolve<Platform.Runtime.ICommand>("Plugins.Builder.Next", out _));
            events.Clear();
            rejected = false;
            RegisterIoCDependencyGamePlugins.Activate(next);
            Assert.Equal(["first", "second", "after"], events);
            Assert.Equal("first,second", Ioc.Resolve<string>("Tests.Selection"));
        }).WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Invalid_Steps_Are_Rejected_Without_Publishing_A_Package()
    {
        await using var fixture = new RuntimeFixture(1);
        using (fixture.Scope.Enter())
        {
            new RegisterIoCDependencyMacroCommand().Execute();
            Assert.Throws<ArgumentException>(() => Steps.BeforeBindings(" ", () => null!));
            Assert.Throws<ArgumentNullException>(() => Steps.AfterBindings("bad", null!));
            Steps.AfterBindings("broken", () => null!);
            Assert.Throws<InvalidOperationException>(() => Steps.AfterBindings("broken", () => null!));
        }
        var game = fixture.Runtime.Start("game");
        await game.Enqueue(() =>
        {
            var package = GamePluginPackage.Prepare("broken", [new GameMechanic(r =>
                r.RegisterCommand("Plugins.Builder.Invalid", (_, _) => new CallbackCommand(() => { })))]);
            Assert.Contains("broken", Assert.Throws<InvalidOperationException>(() =>
                RegisterIoCDependencyGamePlugins.Activate(package)).Message);
            Assert.Empty(RegisterIoCDependencyGamePlugins.ReadConfiguration().Packages);
        }).WaitAsync(TimeSpan.FromSeconds(10));
    }
}
