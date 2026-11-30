namespace SpaceBattle.Lib;

public sealed class BattleModuleLifecycle(ICommand activate, ICommand suspend)
{
    public ICommand Activate { get; } = activate ?? throw new ArgumentNullException(nameof(activate));
    public ICommand Suspend { get; } = suspend ?? throw new ArgumentNullException(nameof(suspend));
}
