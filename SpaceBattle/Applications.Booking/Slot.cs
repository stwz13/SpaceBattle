using Platform.Contracts;

namespace Applications.Booking;

public sealed record Slot(string Room, DateOnly Day)
{
    public string Key()
    {
        if (string.IsNullOrWhiteSpace(Room) || Day == default) throw new Rejection(Failure.InvalidInput);
        return FormattableString.Invariant($"{Day:yyyy-MM-dd}/{Room.Trim().ToUpperInvariant()}");
    }
}
