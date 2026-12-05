namespace SpaceBattle.Http;

public interface IHttpHostModule
{
    void Configure(IServiceCollection services, IConfiguration configuration);
}
