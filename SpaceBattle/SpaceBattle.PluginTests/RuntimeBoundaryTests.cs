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
        foreach (var package in new[] { "ChessProbe", "CounterProbe" })
        {
            var project = Path.Combine(root, "PluginFixtures", package, package + ".csproj");
            var references = XDocument.Load(project).Descendants("ProjectReference")
                .Select(element => Path.GetFileNameWithoutExtension((string)element.Attribute("Include")!));
            Assert.Equal(["SpaceBattle.Lib"], references);
            Check(Path.Combine(AppContext.BaseDirectory, "TestPlugins", package + ".dll"), ["SpaceBattle.Lib"]);
        }
        Check(typeof(IGamePlugin).Assembly.Location, ["netstandard", "core", "scopes", "Microsoft.CodeAnalysis", "Microsoft.CodeAnalysis.CSharp",
            "Microsoft.IdentityModel.JsonWebTokens", "Microsoft.IdentityModel.Tokens"]);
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
    public void A_Forbidden_Dependency_Reports_Both_Endpoints()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            Check(Path.Combine(AppContext.BaseDirectory, "TestPlugins", "CounterProbe.dll"), []));
        Assert.Contains("CounterProbe.dll -> SpaceBattle.Lib", error.Message);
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
