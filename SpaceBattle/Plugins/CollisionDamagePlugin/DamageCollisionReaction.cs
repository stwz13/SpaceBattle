using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class DamageCollisionReaction : ICollisionReaction
{
    private readonly Func<IGameItem, IGameItem, ICommand> _hit;
    private readonly IGameItem _defaultDamage;

    public DamageCollisionReaction(Func<IGameItem, IGameItem, ICommand> hit, IGameItem defaultDamage)
    {
        ArgumentNullException.ThrowIfNull(hit);
        ArgumentNullException.ThrowIfNull(defaultDamage);
        _hit = hit;
        _defaultDamage = defaultDamage;
    }

    public ICommand? Select(IGameItem source, IGameItem target)
    {
        if (BattleItemProperties.Read(target, nameof(IDamageTarget.Health)) is not int) return null;

        var damageSource = BattleItemProperties.Read(source, nameof(IDamageSource.Damage)) is >= 0 ? source : _defaultDamage;
        return _hit(damageSource, target);
    }
}
