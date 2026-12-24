using Platform.Contracts;

namespace Applications.Booking;

public sealed class Cancel : NamedOperation<Schedule, Slot>
{
    public override string Name => "Cancel";
    protected override bool Allows(Schedule state, string subject, Slot input) =>
        state.TryGetValue(input.Key(), out var reservation) && reservation.Owner == subject;
    protected override object Apply(Schedule state, CallContext context, Slot input, long version) =>
        state.Remove(input.Key());
}
