using Platform.Contracts;

namespace Platform.Tests;

internal sealed record SdkAdapterProbe(Func<IApplicationModule, IApplicationModule> AdaptModule,
    int SourceVersion = 2, int SdkVersion = 1) : IModuleSdkAdapter
{
    public string Id => "bridge";
    public IApplicationModule Adapt(IApplicationModule source) => AdaptModule(source);
    public void Configure(IModuleRegistration registration) { }
}
