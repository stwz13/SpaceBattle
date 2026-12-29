using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class NamedErrorBranchTests
{
    private static readonly NamedErrorRule Rule = new(FailureSite.Order, typeof(IOException).FullName!, "recover");

    [Theory]
    [InlineData(FailureSite.Order, true)]
    [InlineData(FailureSite.Tick, false)]
    public void Configured_Order_Recovery_Wraps_The_Standard_Recovery(FailureSite site, bool handled)
    {
        var failure = new IOException("order failed");
        var observed = new List<NamedErrorContext>();
        var registration = new BattleExtensionRegistration();
        var options = new NamedErrorOptions { Rules = [Rule with { Site = site }] };
        new NamedErrorActionModule(options, [new NamedErrorActionProbe("recover", context =>
        {
            observed.Add(context);
            return true;
        })]).Configure(registration);
        var standard = new Mock<IErrorRecovery>(MockBehavior.Strict);
        standard.Setup(value => value.Execute(It.IsAny<Action>())).Callback<Action>(execute => execute());
        var recovery = typeof(BattleExtensionRegistration).GetMethod("Recovery",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .CreateDelegate<Func<IMessage, IErrorRecovery, IErrorRecovery>>(registration);
        var message = new Message("demo", "Move", default);

        var thrown = Record.Exception(() => recovery(message, standard.Object).Execute(() => throw failure));

        if (handled)
        {
            Assert.Null(thrown);
            var context = Assert.Single(observed);
            Assert.Equal("demo", context.GameId);
            Assert.Same(failure, context.Error);
        }
        else
        {
            Assert.Same(failure, thrown);
            Assert.Empty(observed);
        }

        standard.Verify(value => value.Execute(It.IsAny<Action>()), Times.Once);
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
