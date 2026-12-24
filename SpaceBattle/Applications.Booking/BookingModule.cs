using Platform.Contracts;

namespace Applications.Booking;

public sealed class BookingModule : IApplicationModule
{
    public string Id => "room-booking";
    public int SdkVersion => 1;

    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<IApplication, BookingApplication>(Lifetime.Process);
        registration.Provide<INamedOperation, Reserve>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, Cancel>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, MyBookings>(Lifetime.Process, multiple: true);
    }
}
