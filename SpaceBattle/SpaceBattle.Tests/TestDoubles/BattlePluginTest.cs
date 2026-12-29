using App;
using App.Scopes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public abstract class BattlePluginTest : IDisposable
{
    private readonly IDisposable _scope;

    protected BattlePluginTest()
    {
        new InitCommand().Execute();
        var previous = Ioc.Resolve<object>("IoC.Scope.Current");
        Ioc.Resolve<App.ICommand>("IoC.Scope.Current.Clear").Execute();
        var isolated = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create"));
        Ioc.Resolve<App.ICommand>("IoC.Scope.Current.Set", previous).Execute();
        _scope = isolated.Enter();
    }

    public void Dispose() => _scope.Dispose();
}
