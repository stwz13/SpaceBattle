namespace SpaceBattle.Http;

/// <summary>Registers hosted services after the server so they stop before its shutdown.</summary>
public interface IHttpServerLifecycleModule : IHttpHostModule
{
    void RegisterAfterServer(IServiceCollection services);
}
