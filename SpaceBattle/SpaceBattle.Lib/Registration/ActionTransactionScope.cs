using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

internal sealed class ActionTransactionScope(IReadOnlyDictionary<string, ITransactionCommandEffect> effects, Action stopGame)
{
    private readonly TransactionJournal _journal = new();
    private object? _activeScope;

    public ITransactionUndo? CurrentUndo() =>
        _journal.IsRecording && ReferenceEquals(_activeScope, Ioc.Resolve<object>(TransactionScopeBindings.CurrentScope))
            ? _journal : null;

    public void Execute(Action execute)
    {
        if (ReferenceEquals(_activeScope, Ioc.Resolve<object>(TransactionScopeBindings.CurrentScope)))
        {
            _journal.Execute(execute, stopGame);
            return;
        }

        var game = new GameScope(Ioc.Resolve<object>(TransactionScopeBindings.CurrentScope));
        var bindings = TransactionScopeBindings.Inherited();
        var previous = _activeScope;
        var scope = Ioc.Resolve<object>("IoC.Scope.Create");
        using var enteredTransaction = new GameScope(scope).Enter();
        IoCRegistrar.Register(TransactionScopeBindings.Undo, _ => (Func<ITransactionUndo?>)(() => _journal));
        TransactionalPropertyWrites.Register(bindings.SelectMany(dependencies => dependencies.Keys), game, _journal);
        foreach (var (key, effect) in effects)
            IoCRegistrar.Register(key, args => effect.Decorate(args,
                ScopeExecution.InScope(game, () => Ioc.Resolve<ICommand>(key, args)), _journal));

        _activeScope = scope;
        try { _journal.Execute(execute, stopGame); }
        finally { _activeScope = previous; }
    }
}
