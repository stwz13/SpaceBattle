using System.Reflection;
using System.Text.Json.Nodes;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ExtensionDependencyBranchTests
{
    [Fact]
    public void Extension_Registrations_Reject_Missing_Policies_And_Callbacks()
    {
        var extensions = new BattleExtensionRegistration();
        Assert.Throws<ArgumentNullException>("configure", () => extensions.AddOptions(null!));
        Assert.Throws<ArgumentNullException>("policy", () => extensions.AddAdmission(null!));
        Assert.Throws<ArgumentNullException>("configure", () => extensions.AfterCommands(null!));
        Assert.Throws<ArgumentNullException>("release", () => extensions.OnGameReleased(null!));
        Assert.Throws<ArgumentNullException>("decorate", () => extensions.DecorateReceiver(null!));
        Assert.Throws<ArgumentNullException>("decorate", () => extensions.DecorateRecovery(null!));
        Assert.Throws<ArgumentNullException>("policy", () => extensions.UseBattleExecution(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseCommandSnapshotCodecFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseGameWorldFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseGameItemFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseGameQueueFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseGameRunnerFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => new WorkerFactories().UseThreadSchedulerFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => new WorkerFactories().UseThreadInboxFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => new WorkerFactories().UseThreadTopologyFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => new WorkerFactories().UseThreadLoopFactory(null!));
        Assert.Throws<ArgumentNullException>("executor", () => new WorkerFactories().UseThreadRemovalExecutor(null!));
        Assert.Throws<ArgumentNullException>("decorate", () => extensions.DecorateBattleExecution(null!));
    }

    [Fact]
    public void Battle_Services_Reject_Missing_Dependencies_At_Construction()
    {
        var classifier = new BattleShipKindClassifier(["Ship"]);
        var detector = new SegmentProjectileCollisionDetector();
        Assert.Throws<ArgumentNullException>("reader", () => CreateLib(typeof(RegisterIoCDependencyBattleCompletion).Assembly, "ArchivedGamePolicy", [null]));
        Assert.Throws<ArgumentNullException>("records", () => new SnapshotBattleResultStore(null!));

        using var lifecycle = new SemaphoreSlim(1, 1);
        var log = Mock.Of<ILog>();
        var completionArgs = new object?[] { null, Mock.Of<IManagedGameRegistry>(), lifecycle, log, null };
        VerifyGuards(typeof(RegisterIoCDependencyBattleCompletion).Assembly, "BattleCompletion", completionArgs, "games", "lifecycle", "log");
        var completion = CreateLib(typeof(RegisterIoCDependencyBattleCompletion).Assembly, "BattleCompletion", completionArgs);
        VerifyGuards(typeof(RegisterIoCDependencyBattleCompletion).Assembly, "ArchiveBattleExecution", [Mock.Of<IBattleExecutionPolicy>(), completion], "inner", "completion");
        VerifyGuards(typeof(BattleShipKindClassifier).Assembly, "BattleClock", [TimeProvider.System, TimeSpan.Zero], "clock");
        var limits = new BattleLimitsRule();
        VerifyGuards(typeof(BattleLimitsRule).Assembly, "BattleLimitsMechanic", [limits, (Func<BattleLimits?>)(() => null)], "parameter", "defaults");
    }

    [Fact]
    public void Order_Decorators_And_Snapshot_Adapters_Reject_Missing_Dependencies()
    {
        VerifyGuards("OrderTrackingReceiver", [Mock.Of<IMessageReceiver>(),
            (Func<Func<IMessage, PlayerIdentity, IMessage>, IMessageReceiver>)(_ => Mock.Of<IMessageReceiver>()),
            (Func<IMessage, PlayerIdentity, IMessage>)((message, _) => message), Mock.Of<IOrderReceiptBook>(), (Func<IMessage, bool>)(_ => true)],
            "create", "authenticate", "book", "tracks", "inner");
        VerifyGuards("ReportingErrorRecovery", [Mock.Of<IErrorRecovery>(), (Action)(() => { }), (Action<Exception?>)(_ => { })],
            "inner", "start", "complete");
        VerifyGuards("ReceiptCommandSerializer", [Mock.Of<ICommandSerializer>()], "inner");
        VerifyGuards("TrackedOrderMessage", [null, Guid.Empty], "message");
        VerifyGuards("OptionalItemSnapshotProperties", [new JsonValueCodec(), new Dictionary<string, string[]>()], "codec", "fields");
        VerifyGuards(typeof(ProjectileInsertionEffect).Assembly, "ProjectileInsertionCompensation", [Mock.Of<ICommand>(), Mock.Of<ITransactionUndo>(), Mock.Of<IGameItemStorage>()],
            "command", "undo", "storage");

        Assert.Throws<ArgumentNullException>("game", () => new ReceiptPlayerProgramGame(null!, _ => Mock.Of<IMessageReceiver>(), new FleetProgramOrderMapper()));
        Assert.Throws<ArgumentNullException>("receiver", () => new ReceiptPlayerProgramGame(Mock.Of<IPlayerProgramGame>(), null!, new FleetProgramOrderMapper()));
        Assert.Throws<ArgumentNullException>("receiver", () => new ProgramOrderSender(null!, new FleetProgramOrderMapper()));
        Assert.Throws<ArgumentNullException>("reader", () => new PlayerProgramGame(null!, Mock.Of<IProgramOrderSender>()));
        Assert.Throws<ArgumentNullException>("sender", () => new PlayerProgramGame(Mock.Of<IProgramTurnReader>(), null!));
    }

    [Fact]
    public void Host_And_Storage_Configuration_Rejects_Missing_Required_Values()
    {
        var http = typeof(HttpApplication).Assembly;
        VerifyGuards(System.Reflection.Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "OrderFeedbackHost.dll")), "ReceiptProgramSubmission", [Mock.Of<IPlayerProgramGame>()], "game");
        VerifyGuards(http, "ServerConfigurationOptions", [null], "section");
        Assert.Throws<ArgumentNullException>("registration", () => new RegisterIoCDependencyBattleCompletion(null, _ => { }).Configure(null!));
        Assert.Throws<ArgumentNullException>("releaseLobby", () => new RegisterIoCDependencyBattleCompletion(null, null!));
        Assert.Throws<ArgumentException>(() => new AuthorizationPolicy([null!]));
        Assert.Throws<ArgumentOutOfRangeException>("retention", () => new OrderReceiptBook(1, TimeSpan.Zero, TimeProvider.System));
        Assert.Throws<ArgumentNullException>("clock", () => new OrderReceiptBook(1, TimeSpan.FromSeconds(1), null!));
    }

    internal static object CreateLib(string name, object?[] arguments) => Create(typeof(IGamePlugin).Assembly, "SpaceBattle.Lib", name, arguments);

    internal static void VerifyGuards(string name, object?[] arguments, params string[] guarded) =>
        VerifyGuards(typeof(IGamePlugin).Assembly, name, arguments, guarded);

    internal static object CreateLib(Assembly assembly, string name, object?[] arguments) =>
        Create(assembly, "SpaceBattle.Lib", name, arguments);

    internal static void VerifyGuards(Assembly assembly, string name, object?[] arguments, params string[] guarded)
    {
        var ns = assembly == typeof(HttpApplication).Assembly || name is "ScopedBattleResultReader" or "ReceiptProgramSubmission" ? "SpaceBattle.Http" : "SpaceBattle.Lib";
        var constructor = Constructor(assembly, ns, name, arguments.Length);
        var parameters = constructor.GetParameters();
        foreach (var parameter in guarded)
        {
            var supplied = (object?[])arguments.Clone();
            supplied[Assert.Single(parameters, p => p.Name == parameter).Position] = null;
            var error = Assert.Throws<TargetInvocationException>(() => constructor.Invoke(supplied));
            Assert.Equal(parameter, Assert.IsType<ArgumentNullException>(error.InnerException).ParamName);
        }
    }

    private static object Create(Assembly assembly, string ns, string name, object?[] arguments)
    {
        try { return Constructor(assembly, ns, name, arguments.Length).Invoke(arguments); }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error.InnerException);
            throw;
        }
    }

    private static ConstructorInfo Constructor(Assembly assembly, string ns, string name, int count) =>
        Assert.Single(assembly.GetType($"{ns}.{name}", throwOnError: true)!
            .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic), c => c.GetParameters().Length == count);
}
