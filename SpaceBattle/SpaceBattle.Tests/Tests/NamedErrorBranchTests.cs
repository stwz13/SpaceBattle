using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class NamedErrorBranchTests
{
    private static readonly NamedErrorRule Rule = new(FailureSite.Order, typeof(IOException).FullName!, "recover");

    [Fact]
    public void Protection_Wraps_Only_Receivers_With_A_Configured_Failure_Action()
    {
        var actions = new NamedErrorActions([Rule], [new NamedErrorActionProbe("recover", _ => true)]);
        var method = typeof(NamedErrorActions).GetMethod("Protect", System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic)!;
        var protect = method.CreateDelegate<Func<ICommandReceiver, string, FailureSite, Action?, ICommandReceiver>>(actions);
        var receiver = new CommandReceiver(command => command.Execute());
        var callbacks = 0;
        var protectedReceiver = protect(receiver, "demo", FailureSite.Order, () => callbacks++);
        var unchanged = protect(receiver, "demo", FailureSite.Tick, null);
        var command = new CallbackCommand(() => throw new IOException("order failed"));

        protectedReceiver.Receive(command);

        Assert.Equal(1, callbacks);
        Assert.Same(receiver, unchanged);
        Assert.Throws<IOException>(() => unchanged.Receive(command));
    }

    [Fact]
    public void Configuration_rejects_ambiguous_or_unknown_handlers_and_sites()
    {
        var handler = new NamedErrorActionProbe("recover", _ => true);
        Assert.Throws<ArgumentException>(() => new NamedErrorActions([Rule], []));
        Assert.Throws<ArgumentException>(() => new NamedErrorActions([Rule], [handler, handler]));
        Assert.Throws<ArgumentException>(() => new NamedErrorActions([Rule, Rule], [handler]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NamedErrorActions([Rule with { Site = (FailureSite)99 }], [handler]));
    }

    [Theory]
    [InlineData(FailureSite.Order, true)]
    [InlineData(FailureSite.Order, false)]
    [InlineData(FailureSite.Tick, true)]
    public void Only_an_accepted_matching_failure_triggers_the_callback(FailureSite site, bool accept)
    {
        var error = new IOException();
        var observed = new List<NamedErrorContext>();
        var callbacks = 0;
        var handler = new NamedErrorActionProbe("recover", context =>
        {
            observed.Add(context);
            return accept;
        });
        var actions = new NamedErrorActions([Rule], [handler]);
        Assert.True(actions.Handles(FailureSite.Order));
        Assert.False(actions.Handles(FailureSite.Tick));
        actions.Execute("game", site, () => { }, () => callbacks++);
        Assert.Empty(observed);
        Assert.Equal(0, callbacks);

        var thrown = Record.Exception(() => actions.Execute("game", site, () => throw error, () => callbacks++));
        if (site == FailureSite.Order)
            Assert.Equal(new NamedErrorContext("game", site, error), Assert.Single(observed));
        else Assert.Empty(observed);
        var handled = site == FailureSite.Order && accept;
        Assert.Same(handled ? null : error, thrown);
        Assert.Equal(handled ? 1 : 0, callbacks);
    }
}
