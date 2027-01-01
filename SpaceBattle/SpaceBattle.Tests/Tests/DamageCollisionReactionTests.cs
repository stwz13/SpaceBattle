using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class DamageCollisionReactionTests
{
    [Fact]
    public void Non_Damageable_Target_Leaves_The_Contact_To_The_Next_Reaction()
    {
        var item = new GameItem(new Dictionary<string, object>());
        var reaction = new DamageCollisionReaction((_, _) => throw new InvalidOperationException("No hit is created."), item);

        Assert.Null(reaction.Select(item, item));
    }

    [Fact]
    public void Invalid_Source_Damage_Uses_The_Default_Damage_Source()
    {
        var source = new GameItem(new Dictionary<string, object> { [nameof(IDamageSource.Damage)] = -1 });
        var fallback = new GameItem(new Dictionary<string, object> { [nameof(IDamageSource.Damage)] = 1 });
        var target = new GameItem(new Dictionary<string, object> { [nameof(IDamageTarget.Health)] = 10 });
        var command = new CallbackCommand(() => { });
        var reaction = new DamageCollisionReaction((attacker, victim) =>
        {
            Assert.Same(fallback, attacker);
            Assert.Same(target, victim);
            return command;
        }, fallback);

        Assert.Same(command, reaction.Select(source, target));
    }
}
