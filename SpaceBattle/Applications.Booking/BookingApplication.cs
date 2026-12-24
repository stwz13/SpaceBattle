using Platform.Contracts;

namespace Applications.Booking;

public sealed class BookingApplication(INamedOperation[] operations) : IApplication
{
    public Type StateType => typeof(Schedule);
    public object Create() => new Schedule();
    public IReadOnlyDictionary<string, IOperation> Operations { get; } =
        operations.ToDictionary(op => op.Name, op => (IOperation)op, StringComparer.Ordinal);

    public void Validate(object state)
    {
        foreach (var (key, item) in (Schedule)state)
            if (item?.Slot?.Key() != key || string.IsNullOrWhiteSpace(item.Owner))
                throw new Rejection(Failure.InvalidInput);
    }
}
