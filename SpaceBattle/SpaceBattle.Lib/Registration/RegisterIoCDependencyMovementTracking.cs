using System.Reflection;
using App;

namespace SpaceBattle.Lib;

internal sealed class RegisterIoCDependencyMovementTracking(WorldMovementSegments segments) : ICommand
{
    private readonly WorldMovementSegments _segments = segments ?? throw new ArgumentNullException(nameof(segments));

    public void Execute()
    {
        var create = Ioc.Resolve<Func<PropertyInfo, IGameItem, object, ICommand>>(GeneratedNames.PropertyWriter);
        IoCRegistrar.Register(TransactionScopeBindings.Undo, _ => (Func<ITransactionUndo?>)(() => null));
        IoCRegistrar.Register(GeneratedNames.PropertyWriter, _ => (Func<PropertyInfo, IGameItem, object, ICommand>)Track);

        ICommand Track(PropertyInfo property, IGameItem item, object value)
        {
            var write = create(property, item, value);
            if (property.DeclaringType != typeof(IMoving) || property.Name != nameof(IMoving.Position))
                return write;

            return new TrackMovementWriteCommand(write,
                () => (Vector)item.GetProperty(nameof(IMoving.Position)), (Vector)value,
                () => _segments.EnsureCanRecord(item),
                path => _segments.Record(item, path, Ioc.Resolve<Func<ITransactionUndo?>>(TransactionScopeBindings.Undo)()));
        }
    }
}
