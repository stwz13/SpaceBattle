using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

[assembly: HostingStartup(typeof(SpaceBattle.Http.BattleFeedbackHostingStartup))]

namespace SpaceBattle.Http;

public sealed class BattleFeedbackHostingStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices(services =>
    {
        services.TryAddShared(provider =>
        {
            var options = provider.GetService<OrderReceiptOptions>() ?? provider.GetRequiredService<ServerOptions>()
                .ModuleSettings?.Read<OrderReceiptOptions>("OrderReceipts");
            var book = options is null ? null : new OrderReceiptBook(options.Capacity, options.Retention, TimeProvider.System,
                provider.GetServices<IOrderFailureClassifier>());
            return new OrderFeedbackAccess(book);
        });
        services.TryAddShared<IOrderReceiptSelection, FleetOrderReceiptSelection>();
        services.AddShared<IServerExtension>(provider => new RegisterIoCDependencyOrderReceipts(
            provider.GetRequiredService<OrderFeedbackAccess>().Book, provider.GetRequiredService<IOrderReceiptSelection>().Tracks));
        services.TryAddEnumerable(SharedServices.Describe<IServerExtension, RegisterIoCDependencyBattleObservation>());
        services.TryAddShared<IBattleObservationReader>(provider => new BattleObservationReader(
            provider.GetRequiredService<IServerApplication>().Runtime, provider.GetRequiredService<BattleArchiveAccess>().Store,
            RegisterIoCDependencyBattleObservation.ProjectWith(provider.GetServices<IStateSectionProvider<BattleObservation>>())));
        services.TryAddShared<IHttpMessageSubmission, ReceiptMessageSubmission>();
        services.TryAddShared<IHttpProgramOrderSubmission, ReceiptProgramSubmission>();
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, BattleFeedbackEndpoints>());
    });
}
