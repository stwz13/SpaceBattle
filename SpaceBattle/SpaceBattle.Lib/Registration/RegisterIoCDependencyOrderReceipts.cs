using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyOrderReceipts(IOrderReceiptBook? receipts) : IServerExtension
{
    public const string Dependency = "Messages.Orders.Receipts";

    public void Configure(ServerExtensionRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.AfterCommands(_ => Install());
        if (receipts is null) return;
        registration.OnGameReleased(receipts.CloseGame);
        registration.DecorateReceiver((context, inner) => new OrderTrackingReceiver(inner, context.Create, context.Authenticate, receipts));
        registration.DecorateRecovery((message, recovery) => message is ITrackedOrderMessage tracked
            ? new ReportingErrorRecovery(recovery, () => receipts.Start(tracked.OrderId), error => receipts.Complete(tracked.OrderId, error))
            : recovery);
    }

    private void Install()
    {
        new RegisterIoCDependencyBattleObservation().Execute();
        IoCRegistrar.Register(Dependency, _ => (Func<IOrderReceiptBook?>)(() => receipts));
        var serializers = Ioc.Resolve<List<ICommandSerializer>>(SerializationDependencies.CommandSerializers);
        var index = serializers.FindIndex(serializer => serializer.Tag == AuthenticatedCommandSerializer.FormatTag);
        if (index >= 0)
            serializers[index] = new ReceiptCommandSerializer(serializers[index]);
        Ioc.Resolve<IMessageInterpreter>(MessagePipelineDependencies.Decorate,
            (Func<IMessageInterpreter, IMessageInterpreter>)(inner => new FinishedTrackedOrderInterpreter(inner, BattleSimulationModule.ReadProgress)));
    }
}
