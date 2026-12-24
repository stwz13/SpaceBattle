using Platform.Contracts;

namespace Applications.Booking;

public sealed class MyBookings : NamedOperation<Schedule, object>
{
    public override string Name => "MyBookings";
    public override bool Query => true;
    protected override bool Allows(Schedule state, string subject, object input) => true;
    protected override object Apply(Schedule state, CallContext context, object input, long version) =>
        state.Values.Where(item => item.Owner == context.Subject).Select(item => item.Slot).ToArray();
}
