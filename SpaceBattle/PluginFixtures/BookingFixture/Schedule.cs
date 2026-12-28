using Platform.Contracts;

namespace BookingFixture;

public sealed class Schedule : SortedDictionary<string, Reservation>
{
    public Schedule() : base(StringComparer.Ordinal) { }
}
