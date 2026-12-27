using Platform.Contracts;

namespace Platform.Tests;

internal sealed class SdkSourceProbe : IApplicationModule
{
    public int SdkVersion => 2;
    public string Id => "future";
    public void Configure(IModuleRegistration registration) => throw new NotSupportedException();
}
