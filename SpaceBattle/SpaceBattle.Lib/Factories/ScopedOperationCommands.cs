using App;

namespace SpaceBattle.Lib;

public static class ScopedOperationCommands
{
    /// <summary>Resolve the current undo journal when each command runs, even if the pair is cached.</summary>
    public static LongOperationCommands Create(Action<bool, ITransactionUndo?> setActive)
    {
        ArgumentNullException.ThrowIfNull(setActive);
        void Apply(bool active) =>
            setActive(active, Ioc.Resolve<Func<ITransactionUndo?>>(TransactionScopeBindings.Undo)());

        return new LongOperationCommands(new StartCommand(() => Apply(true)), new StopCommand(() => Apply(false)));
    }
}
