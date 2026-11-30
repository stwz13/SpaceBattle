using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

[assembly: HostingStartup(typeof(SpaceBattle.Http.BattleFeedbackHostingStartup))]

namespace SpaceBattle.Http;

public sealed class BattleFeedbackHostingStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices(services =>
    {
        services.TryAddSingleton(provider =>
        {
            var options = provider.GetService<OrderReceiptOptions>() ?? provider.GetRequiredService<ServerOptions>()
                .ModuleSettings?.Read<OrderReceiptOptions>("OrderReceipts");
            var book = options is null ? null : new OrderReceiptBook(options.Capacity, options.Retention, TimeProvider.System);
            return new OrderFeedbackAccess(book);
        });
        services.AddSingleton<IServerExtension>(provider => new RegisterIoCDependencyOrderReceipts(provider.GetRequiredService<OrderFeedbackAccess>().Book));
        services.TryAddSingleton<IBattleObservationReader>(provider => new BattleObservationReader(
            provider.GetRequiredService<IServerApplication>().Runtime, provider.GetRequiredService<BattleArchiveAccess>().Store,
            RegisterIoCDependencyBattleObservation.ProjectWith(provider.GetServices<IStateSectionProvider<BattleObservation>>())));
        services.TryAddSingleton<PlayerProgramGame>();
        services.TryAddSingleton<IPlayerProgramGame>(provider => new ReceiptPlayerProgramGame(
            provider.GetRequiredService<PlayerProgramGame>(), provider.GetRequiredService<IServerApplication>().Receiver));
        services.TryAddSingleton<IHttpMessageSubmission, ReceiptMessageSubmission>();
        services.TryAddSingleton<IHttpProgramSubmission, ReceiptProgramSubmission>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHttpRouteModule, BattleFeedbackEndpoints>());
    });
}
