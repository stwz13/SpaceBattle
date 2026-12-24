using Platform.Contracts;

namespace Applications.Booking;

public sealed record Reservation(Slot Slot, string Owner);
