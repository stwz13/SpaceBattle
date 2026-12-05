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
        var extensions = new ServerExtensionRegistration();
        Assert.Throws<ArgumentNullException>("configure", () => extensions.AddOptions(null!));
        Assert.Throws<ArgumentNullException>("policy", () => extensions.AddAdmission(null!));
        Assert.Throws<ArgumentNullException>("configure", () => extensions.AfterCommands(null!));
        Assert.Throws<ArgumentNullException>("release", () => extensions.OnGameReleased(null!));
        Assert.Throws<ArgumentNullException>("decorate", () => extensions.DecorateReceiver(null!));
        Assert.Throws<ArgumentNullException>("decorate", () => extensions.DecorateRecovery(null!));
        Assert.Throws<ArgumentNullException>("policy", () => extensions.UseBattleExecution(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseCommandSnapshotCodecFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseBattleContextFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseGameItemFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseGameQueueFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseGameRunnerFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseThreadSchedulerFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseThreadInboxFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseThreadTopologyFactory(null!));
        Assert.Throws<ArgumentNullException>("factory", () => extensions.UseThreadLoopFactory(null!));
        Assert.Throws<ArgumentNullException>("executor", () => extensions.UseThreadRemovalExecutor(null!));
        Assert.Throws<ArgumentNullException>("decorate", () => extensions.DecorateBattleExecution(null!));
    }

    [Fact]
    public void Battle_Services_Reject_Missing_Dependencies_At_Construction()
    {
        var classifier = new BattleShipKindClassifier(["Ship"]);
        var detector = new SegmentProjectileCollisionDetector();
        Assert.Throws<ArgumentNullException>("clock", () => new BattleSimulationModule(classifier, detector, 1, [], [], null, [], null!));
        Assert.Throws<ArgumentNullException>("reader", () => CreateLib("ArchivedGamePolicy", [null]));
        Assert.Throws<ArgumentNullException>("records", () => new SnapshotBattleResultStore(null!));

        using var lifecycle = new SemaphoreSlim(1, 1);
        var log = Mock.Of<ILog>();
        var completionArgs = new object?[] { null, Mock.Of<IManagedGameRegistry>(), lifecycle, log, null };
        VerifyGuards("BattleCompletion", completionArgs, "games", "lifecycle", "log");
        var completion = CreateLib("BattleCompletion", completionArgs);
        VerifyGuards("ArchiveBattleExecution", [Mock.Of<IBattleExecutionPolicy>(), completion, log], "inner", "completion", "log");
        VerifyGuards("BattleOperationRecovery", ["demo", log, ErrorAction.Skip, (Action)(() => { })], "log", "recover");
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
        VerifyGuards("BattleMessageInterpreter", [Mock.Of<IMessageInterpreter>(), (Func<BattleProgress?>)(() => null)], "inner", "progress");
        VerifyGuards("ReceiptCommandSerializer", [Mock.Of<ICommandSerializer>()], "inner");
        VerifyGuards("TrackedOrderMessage", [null, Guid.Empty], "message");
        VerifyGuards("OptionalItemSnapshotProperties", [new JsonValueCodec(), new Dictionary<string, string[]>()], "codec", "fields");
        VerifyGuards("ProjectileInsertionCompensation", [Mock.Of<ICommand>(), Mock.Of<ITransactionUndo>(), Mock.Of<IGameItemStorage>()],
            "command", "undo", "storage");

        Assert.Throws<ArgumentNullException>("game", () => new ReceiptPlayerProgramGame(null!, _ => Mock.Of<IMessageReceiver>()));
        Assert.Throws<ArgumentNullException>("receiver", () => new ReceiptPlayerProgramGame(Mock.Of<IPlayerProgramGame>(), null!));
        Assert.Throws<ArgumentNullException>("receiver", () => new ProgramOrderSender(null!));
        Assert.Throws<ArgumentNullException>("reader", () => new PlayerProgramGame(null!, Mock.Of<IProgramOrderSender>()));
        Assert.Throws<ArgumentNullException>("sender", () => new PlayerProgramGame(Mock.Of<IProgramTurnReader>(), null!));
        Assert.Throws<ArgumentNullException>("games", () => new BattleObservationReader(null!, null, () => new BattleObservation(null, [])));
        Assert.Throws<ArgumentNullException>("project", () => new BattleObservationReader(Mock.Of<IGameCatalog>(), null, null!));
    }

    [Fact]
    public void Host_And_Storage_Configuration_Rejects_Missing_Required_Values()
    {
        var http = typeof(Program).Assembly;
        VerifyGuards(http, "ReceiptProgramSubmission", [Mock.Of<IPlayerProgramGame>()], "game");
        VerifyGuards(http, "ScopedBattleResultReader",
            [(Func<BattleProgress?>)(() => null), (Func<BattleOutcome?>)(() => null)], "progress", "outcome");
        VerifyGuards(http, "ServerConfigurationOptions", [null], "section");
        Assert.Throws<ArgumentNullException>("registration", () => new RegisterIoCDependencyBattleCompletion(null, _ => { }).Configure(null!));
        Assert.Throws<ArgumentNullException>("releaseLobby", () => new RegisterIoCDependencyBattleCompletion(null, null!));
        Assert.Throws<ArgumentException>(() => new AuthorizationPolicy([null!]));
        Assert.Throws<ArgumentOutOfRangeException>("retention", () => new OrderReceiptBook(1, TimeSpan.Zero, TimeProvider.System));
        Assert.Throws<ArgumentNullException>("clock", () => new OrderReceiptBook(1, TimeSpan.FromSeconds(1), null!));
    }

    internal static object CreateLib(string name, object?[] arguments) => Create(typeof(BattleOutcome).Assembly, "SpaceBattle.Lib", name, arguments);

    internal static void VerifyGuards(string name, object?[] arguments, params string[] guarded) =>
        VerifyGuards(typeof(BattleOutcome).Assembly, name, arguments, guarded);

    internal static object CreateLib(Assembly assembly, string name, object?[] arguments) =>
        Create(assembly, "SpaceBattle.Lib", name, arguments);

    internal static void VerifyGuards(Assembly assembly, string name, object?[] arguments, params string[] guarded)
    {
        var ns = assembly == typeof(Program).Assembly ? "SpaceBattle.Http" : "SpaceBattle.Lib";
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
