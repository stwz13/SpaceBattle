using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public sealed class ProjectileInsertionEffect : ITransactionCommandEffect
{
    public string CommandKey => GeneratedNames.CommandDependency(typeof(ShootCommand));

    public ICommand Decorate(object[] args, ICommand command, ITransactionUndo undo)
    {
        var storage = Ioc.Resolve<IShooting>(GeneratedNames.AdapterDependency(typeof(IShooting)), args).Storage;
        return storage is IInsertionJournal journal && journal.RecordsInsertionsFor(undo)
            ? command : new ProjectileInsertionCompensation(command, undo, storage);
    }
}
