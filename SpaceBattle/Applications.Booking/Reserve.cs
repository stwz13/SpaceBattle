using Platform.Contracts;

namespace Applications.Booking;

public sealed class Reserve : NamedOperation<Schedule, Slot>
{
    public override string Name => "Reserve";
    protected override bool Allows(Schedule state, string subject, Slot input) => true;
    protected override object Apply(Schedule state, CallContext context, Slot input, long version)
    {
        if (!state.TryAdd(input.Key(), new Reservation(input, context.Subject))) throw new Rejection(Failure.Conflict);
        return input;
    }
}
