namespace Platform.Contracts;

/// <summary>A trusted, native top-level module adapting a later SDK to the current module contract.</summary>
public interface IModuleSdkAdapter : IApplicationModule
{
    int SourceVersion { get; }
    IApplicationModule Adapt(IApplicationModule source);
}
