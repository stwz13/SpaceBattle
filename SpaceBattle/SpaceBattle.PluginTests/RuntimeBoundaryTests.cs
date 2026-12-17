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
            Check(Path.Combine(AppContext.BaseDirectory, "TestPlugins", package + ".dll"), [dependency]);
        }
        Check(typeof(SpaceBattle.Contracts.IGameModule).Assembly.Location, ["netstandard"]);
        Assert.Empty(typeof(BattleOutcome).Assembly.GetCustomAttributes<System.Runtime.CompilerServices.InternalsVisibleToAttribute>());
        Check(typeof(IGamePlugin).Assembly.Location, ["netstandard", "core", "scopes", "Microsoft.CodeAnalysis", "Microsoft.CodeAnalysis.CSharp"]);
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
    public void Library_Has_No_Project_Dependencies_Or_New_Friends()
    {
        var library = typeof(IGamePlugin).Assembly;
        var project = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "../../../../SpaceBattle.Lib/SpaceBattle.Lib.csproj"));
        Assert.Empty(project.Descendants("ProjectReference"));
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
