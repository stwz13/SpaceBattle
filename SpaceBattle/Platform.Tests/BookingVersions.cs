using Applications.Booking;
using Platform.Contracts;

namespace Platform.Tests;

internal sealed class BookingVersions : IApplicationModule
{
    public string Id => "booking.versions";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration) =>
        registration.ProvideFactory<OperationVersion, OperationVersion>(() =>
            new OperationVersion("Reserve", 2, new Operation<Schedule, string>((_, _, _) => true,
                (schedule, call, room, _) =>
                {
                    var slot = new Slot(room, new DateOnly(2030, 5, 7));
                    schedule.Add(slot.Key(), new Reservation(slot, call.Subject));
                    return call.CommandVersion;
                })), Lifetime.Process, multiple: true);
}
