using Platform.Contracts;

namespace Applications.Booking;

public sealed class Schedule : SortedDictionary<string, Reservation>
{
    public Schedule() : base(StringComparer.Ordinal) { }
}
