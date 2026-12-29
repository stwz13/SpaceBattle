using Platform.Contracts;
using Platform.Runtime;

public static class ManagementProfile
{
    public static IApplicationModule Create() => new ModuleGroup("management",
        new ManagementDispatchModule(), new SnapshotCommandsModule(), new TransferCommandsModule(),
        new MaintenanceCommandsModule());
}

public sealed class ManagementDispatchModule : IApplicationModule
{
    public string Id => "management.dispatch";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration) =>
        registration.Provide<ManagementCommands, ManagementCommands>(Lifetime.Process);
}
