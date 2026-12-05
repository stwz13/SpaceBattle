using System.Reflection;
using App;

namespace SpaceBattle.Lib;

internal sealed class RegisterIoCDependencyMovementTracking(WorldMovementSegments segments) : ICommand
{
    private readonly WorldMovementSegments _segments = segments ?? throw new ArgumentNullException(nameof(segments));

    public void Execute()
    {
        var create = Ioc.Resolve<Func<PropertyInfo, IGameItem, object, ICommand>>(GeneratedNames.PropertyWriter);
        IoCRegistrar.Register(GeneratedNames.PropertyWriter, _ => (Func<PropertyInfo, IGameItem, object, ICommand>)Track);
        IoCRegistrar.Register(MovementDependencies.HasPendingPath.Key, _ => (Func<IGameItem, bool>)_segments.HasPath);
        IoCRegistrar.Register(MovementDependencies.WritePosition, args =>
            args is [IGameItem item, Vector position, ICommand write]
                ? new TrackMovementWriteCommand(write, () => (Vector)item.GetProperty(nameof(IMoving.Position)), position,
                    () => _segments.EnsureCanRecord(item),
                    path => Ioc.Resolve<ICommand>(MovementDependencies.RecordPath, item, path).Execute())
                : throw new ArgumentException("A position write requires a game item, a position and a write command."));
        IoCRegistrar.Register(MovementDependencies.RecordPath, args => args is [IGameItem item, MovementSegment path]
            ? new CallbackCommand(() =>
                _segments.Record(item, path, Ioc.Resolve<Func<ITransactionUndo?>>(TransactionScopeBindings.Undo)()))
            : throw new ArgumentException("Recording a path requires a game item and a segment."));

        ICommand Track(PropertyInfo property, IGameItem item, object value)
        {
            var write = create(property, item, value);
            if (property.DeclaringType != typeof(IMoving) || property.Name != nameof(IMoving.Position))
                return write;

            return Ioc.Resolve<ICommand>(MovementDependencies.WritePosition, item, value, write);
        }
    }
}
