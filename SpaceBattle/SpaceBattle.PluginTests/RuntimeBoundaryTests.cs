using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginTests;

public sealed class RuntimeBoundaryTests
{
    [Fact]
    public void Independent_Packages_And_Runtime_Reference_Only_Allowed_Projects()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
        foreach (var package in new[] { "ChessProbe", "CounterProbe", "LampProbe" })
        {
            var project = Path.Combine(root, "PluginFixtures", package, package + ".csproj");
            var references = XDocument.Load(project).Descendants("ProjectReference")
                .Select(element => Path.GetFileNameWithoutExtension((string)element.Attribute("Include")!));
            var dependency = package == "ChessProbe" ? "SpaceBattle.Lib" : "Game.Contracts";
            Assert.Equal([dependency], references);
            Check(Path.Combine(AppContext.BaseDirectory, "TestPlugins", package + ".dll"), package == "ChessProbe" ? [dependency, "Platform.Runtime"] : [dependency]);
        }
        Check(typeof(SpaceBattle.Contracts.IGameModule).Assembly.Location, ["netstandard"]);
        Assert.Empty(typeof(BattleOutcome).Assembly.GetCustomAttributes<System.Runtime.CompilerServices.InternalsVisibleToAttribute>());
        Check(typeof(IGamePlugin).Assembly.Location, ["netstandard", "Platform.Runtime", "core", "scopes", "Microsoft.CodeAnalysis", "Microsoft.CodeAnalysis.CSharp"]);
        var host = typeof(HostComposition).Assembly;
        foreach (var package in host.GetCustomAttributes<AssemblyMetadataAttribute>()
                     .Where(a => a.Key.StartsWith("SpaceBattle.HostPackage.", StringComparison.Ordinal)))
        {
            var path = Path.Combine(AppContext.BaseDirectory, package.Value!);
            Assert.True(File.Exists(path), path);
            var assembly = Assembly.LoadFrom(path);
            Assert.Contains(assembly.GetExportedTypes(), type => !type.IsAbstract && typeof(IHttpHostModule).IsAssignableFrom(type));
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), target => target.Name == host.GetName().Name);
        }
    }

    [Fact]
    public void Library_Depends_Only_On_Neutral_Runtime_And_Has_No_Friends()
    {
        var library = typeof(IGamePlugin).Assembly;
        var project = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "../../../../SpaceBattle.Lib/SpaceBattle.Lib.csproj"));
        Assert.Equal("../../Server/Platform.Runtime/Platform.Runtime.csproj",
            (string?)Assert.Single(project.Descendants("ProjectReference")).Attribute("Include"));
        Check(typeof(Server).Assembly.Location, ["netstandard", "Platform.Contracts", "core", "scopes"]);
        var runtime = Path.Combine(AppContext.BaseDirectory, "../../../../../Server/Platform.Runtime");
        foreach (var file in Directory.EnumerateFiles(runtime, "*.cs", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(file) is "WorkerComposition.cs" or "WorkerDependency.cs") continue;
            Assert.DoesNotContain("Ioc.Resolve", File.ReadAllText(file));
        }
        Check(typeof(Platform.Contracts.CallContext).Assembly.Location, ["netstandard"]);
        Assert.Empty(library.GetCustomAttributes<System.Runtime.CompilerServices.InternalsVisibleToAttribute>());
        Assert.DoesNotContain(library.DefinedTypes, type => type.Name.Contains("Fleet", StringComparison.Ordinal));
        Assert.DoesNotContain(library.GetReferencedAssemblies(), reference => reference.Name is "FleetContracts" or "FleetOrdersHost");
        Assert.Null(library.GetType("SpaceBattle.Lib.Vector"));
        Assert.Null(library.GetType("SpaceBattle.Lib.JwtPlayerTokenValidator"));
    }

    [Fact]
    public void A_Forbidden_Dependency_Reports_Both_Endpoints()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            Check(Path.Combine(AppContext.BaseDirectory, "TestPlugins", "CounterProbe.dll"), []));
        Assert.Contains("CounterProbe.dll -> Game.Contracts", error.Message);
    }

    [Fact]
    public void Public_Module_Signatures_And_Shared_Types_Are_Independent()
    {
        var contracts = typeof(SpaceBattle.Contracts.IGameModule).Assembly;
        foreach (var type in contracts.GetExportedTypes())
        foreach (var method in type.GetMethods())
        foreach (var parameter in method.GetParameters().Select(p => p.ParameterType).Append(method.ReturnType))
            CheckType(parameter);

        void CheckType(Type type)
        {
            if (type.IsGenericParameter) return;
            Assert.True(type.Assembly == contracts || type.Namespace?.StartsWith("System", StringComparison.Ordinal) == true,
                $"Game.Contracts -> {type.AssemblyQualifiedName}");
            foreach (var argument in type.GetGenericArguments()) CheckType(argument);
        }
    }

    [Fact]
    public void Engine_Does_Not_Embed_Mechanics_Or_Fallback_Providers()
    {
        var assembly = typeof(IGamePlugin).Assembly;
        string[] moved = ["WorldMovementRule", "ItemVelocity", "IFuelCheckable", "IFuelBurnable",
            "ICollisionPairDetector", "ICollisionReaction", "ProcessContacts", "CollisionEffectFactory", "ProgramGameComposition",
            "PlayerProgramService", "ProgramTurnReader", "SessionProgramOrderFlow", "MemoryPlayerProgramStore"];
        Assert.DoesNotContain(assembly.DefinedTypes, t => moved.Contains(t.Name));
        var binary = File.ReadAllBytes(assembly.Location);
        foreach (var literal in new[] { "Plugins.Battle.ProjectileLifecycle", "Plugins.Battle.ShipClassifier",
                     "Plugins.Battle.ProjectileCollisionDetector", "Plugins.Battle.Progress", "JwtPlayerAdapter", "FleetOrder" })
        {
            Assert.False(binary.AsSpan().IndexOf(System.Text.Encoding.Unicode.GetBytes(literal)) >= 0,
                $"Unexpected UTF-16 literal in {assembly.GetName().Name}: {literal}");
            Assert.False(binary.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(literal)) >= 0,
                $"Unexpected metadata in {assembly.GetName().Name}: {literal}");
        }
    }

    private static void Check(string path, string[] allowed)
    {
        using var stream = File.OpenRead(path);
        using var pe = new PEReader(stream);
        var reader = pe.GetMetadataReader();
        foreach (var handle in reader.AssemblyReferences)
        {
            var target = reader.GetString(reader.GetAssemblyReference(handle).Name);
            if (!target.StartsWith("System.", StringComparison.Ordinal) && !allowed.Contains(target))
                throw new InvalidOperationException($"{Path.GetFileName(path)} -> {target}");
        }
    }
}
