using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

[assembly: HostingStartup(typeof(SpaceBattle.Http.OrderFeedbackHostingStartup))]

namespace SpaceBattle.Http;

public sealed class OrderFeedbackHostingStartup : IHostingStartup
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
        services.TryAddShared<IHttpMessageSubmission, ReceiptMessageSubmission>();
        services.TryAddShared<IHttpProgramOrderSubmission>(provider =>
            new ReceiptProgramSubmission(provider.GetRequiredService<IPlayerProgramGame>()));
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, OrderFeedbackEndpoints>());
    });
}
