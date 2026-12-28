using Platform.Contracts;

public sealed class SharedCommandsModule : IApplicationModule
{
    public string Id => "host.shared";
    public int SdkVersion => 1;

    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<ISharedCommand, InvokeInstance>(Lifetime.Process, multiple: true);
        registration.Provide<ISharedCommand, SaveInstance>(Lifetime.Process, multiple: true);
        registration.Provide<ISharedCommand, RestoreInstance>(Lifetime.Process, multiple: true);
        registration.Provide<ISharedCommand, TransferInstance>(Lifetime.Process, multiple: true);
    }
}
