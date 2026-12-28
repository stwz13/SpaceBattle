using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ExecutionBoundaryTests
{
    [Theory]
    [InlineData(typeof(Applications.SpaceBattle.SpaceBattleApplication))]
    [InlineData(typeof(GameRuntime))]
    [InlineData(typeof(HttpApplication))]
    public void Application_and_transport_cannot_construct_workers(Type marker)
    {
        Assert.Null(marker.Assembly.EntryPoint);
        using var stream = File.OpenRead(marker.Assembly.Location);
        using var image = new PEReader(stream);
        var metadata = image.GetMetadataReader();
        foreach (var handle in metadata.MemberReferences)
        {
            var member = metadata.GetMemberReference(handle);
            if (member.Parent.Kind != HandleKind.TypeReference) continue;
            var type = metadata.GetTypeReference((TypeReferenceHandle)member.Parent);
            var name = metadata.GetString(type.Namespace) + "." + metadata.GetString(type.Name);
            var method = metadata.GetString(member.Name);
            Assert.NotEqual((typeof(WorkerSettings).FullName, "Create"), (name, method));
            Assert.NotEqual((typeof(WorkerHostBuilder).FullName, "Build"), (name, method));
            if (method != ".ctor") continue;
            Assert.DoesNotContain(name, new[]
            {
                typeof(Thread).FullName, typeof(WorkerHost).FullName, typeof(WorkerHostBuilder).FullName,
                typeof(Server).FullName, typeof(ServerThread).FullName, typeof(ServerThreadTopology).FullName
            });
        }
    }

    [Fact]
    public void Application_does_not_link_the_listener_or_web_framework()
    {
        var app = typeof(Applications.SpaceBattle.SpaceBattleApplication).Assembly;
        Assert.DoesNotContain(app.GetReferencedAssemblies(), dependency =>
            dependency.Name!.StartsWith("SpaceBattle.Http", StringComparison.Ordinal) ||
            dependency.Name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Published_http_cannot_construct_start_or_stop_the_game()
    {
        var assembly = typeof(HttpApplication).Assembly;
        Assert.Null(assembly.GetType("SpaceBattle.Http.ServerLifetime"));
        using var stream = File.OpenRead(assembly.Location);
        using var image = new PEReader(stream);
        var metadata = image.GetMetadataReader();
        var forbidden = new HashSet<(string?, string)>
        {
            (typeof(BattleComposition).FullName, nameof(BattleComposition.Create)),
            (typeof(BattleSetup).FullName, nameof(BattleSetup.Create)),
            (typeof(BattleApplication).FullName, ".ctor"),
            (typeof(GameSession).FullName, ".ctor")
        };
        foreach (var contract in new[] { typeof(IBattleApplication), typeof(BattleApplication),
            typeof(IGameSession), typeof(GameSession), typeof(IExecutionLifetime), typeof(IServerLifecycle) })
            foreach (var operation in new[] { "Start", "Stop", "SoftStop", "HardStop" })
                forbidden.Add((contract.FullName, operation));
        foreach (var handle in metadata.MemberReferences)
        {
            var member = metadata.GetMemberReference(handle);
            if (member.Parent.Kind != HandleKind.TypeReference) continue;
            var type = metadata.GetTypeReference((TypeReferenceHandle)member.Parent);
            var name = metadata.GetString(type.Namespace) + "." + metadata.GetString(type.Name);
            Assert.DoesNotContain((name, metadata.GetString(member.Name)), forbidden);
        }
    }

    [Fact]
    public void Physical_stop_strategies_belong_to_the_platform()
    {
        var runtime = typeof(WorkerHost).Assembly;
        foreach (var type in new[] { typeof(HardStopCommand), typeof(SoftStopCommand),
            typeof(StopThreadCommand), typeof(IThreadStopControl), typeof(IThreadStopStrategy) })
            Assert.Same(runtime, type.Assembly);
        Assert.DoesNotContain(runtime.GetReferencedAssemblies(), a => a.Name == "SpaceBattle.Lib");
        Assert.Null(typeof(GameRuntime).Assembly.GetType("SpaceBattle.Lib.RegisterIoCDependencyRouting"));
    }

    [Fact]
    public void Game_contract_does_not_offer_physical_thread_controls()
    {
        var contracts = typeof(IGameRuntime).GetInterfaces().Append(typeof(IGameRuntime));
        var methods = contracts.SelectMany(contract => contract.GetMethods());
        Assert.DoesNotContain(methods, method => method.Name is "AddThread" or "RemoveThread" or "Rebalance");
        Assert.DoesNotContain(typeof(GameRuntime).Assembly.GetReferencedAssemblies(),
            assembly => assembly.Name!.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }
}
