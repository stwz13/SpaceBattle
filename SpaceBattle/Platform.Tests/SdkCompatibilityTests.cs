using Platform.Contracts;
using Applications.Booking;

namespace Platform.Tests;

public sealed class SdkCompatibilityTests
{
    [Fact]
    public void Adapter_declared_after_a_group_can_supply_native_components()
    {
        using var root = new ProfileBuilder().Add(new ModuleGroup("nested", new SdkSourceProbe()))
            .Add(new SdkAdapterProbe(module => new ModuleGroup(module.Id, new BookingModule())))
            .Build().Start();
        Assert.IsType<BookingApplication>(root.Get<IApplication>());
    }

    [Fact]
    public void Compatibility_is_checked_before_activation_and_cannot_rename_modules()
    {
        var source = new SdkSourceProbe();
        var adapter = new SdkAdapterProbe(module => module);
        void Reject(params IApplicationModule[] modules)
        {
            var profile = new ProfileBuilder().Add(new ModuleGroup("nested", source));
            foreach (var module in modules) profile.Add(module);
            Assert.Throws<InvalidOperationException>(() => profile.Build());
        }
        Reject();
        Reject(adapter);
        Reject(adapter, adapter);
        Reject(adapter with { SourceVersion = 1 });
        Reject(adapter with { SdkVersion = 2 });
        Reject(new SdkAdapterProbe(_ => null!));
        Reject(new SdkAdapterProbe(_ => new BookingModule()));
    }
}
