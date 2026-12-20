using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SpaceBattle.Lib;

public class RoslynSourceCompiler : ISourceCompiler
{
    private readonly Func<string?> _platformAssemblies;
    private readonly ConcurrentDictionary<string, Assembly> _compiled;
    private readonly ConditionalWeakTable<AssemblyLoadContext, ConcurrentDictionary<string, Assembly>> _pluginAssemblies = new();

    public RoslynSourceCompiler() : this(new ConcurrentDictionary<string, Assembly>()) { }

    public RoslynSourceCompiler(ConcurrentDictionary<string, Assembly> compiled)
        : this(compiled, () => (string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")) { }

    public RoslynSourceCompiler(ConcurrentDictionary<string, Assembly> compiled, Func<string?> platformAssemblies)
    {
        ArgumentNullException.ThrowIfNull(compiled);
        ArgumentNullException.ThrowIfNull(platformAssemblies);
        _platformAssemblies = platformAssemblies;
        _compiled = compiled;
    }

    public Assembly Compile(string source, IEnumerable<Assembly> references)
    {
        var assemblies = references.ToArray();
        var context = assemblies.Select(AssemblyLoadContext.GetLoadContext)
            .OfType<AssemblyLoadContext>().Where(context => context != AssemblyLoadContext.Default).Distinct().SingleOrDefault();
        var cache = context is null ? _compiled : _pluginAssemblies.GetValue(context, _ => new());
        return cache.GetOrAdd(source, s =>
        {
            var trusted = (_platformAssemblies() ?? "")
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

            var paths = assemblies.Select(a => a.Location)
                .Concat(trusted)
                .Where(p => !string.IsNullOrEmpty(p))
                .GroupBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First());

            var compilation = CSharpCompilation.Create(
                GeneratedNames.Namespace + "_" + Guid.NewGuid().ToString("N"),
                new[] { CSharpSyntaxTree.ParseText(s) },
                paths.Select(p => MetadataReference.CreateFromFile(p)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            using var stream = new MemoryStream();
            var result = compilation.Emit(stream);

            if (!result.Success)
            {
                var errors = result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error);
                throw new InvalidOperationException("Generated code does not compile:\n" + string.Join("\n", errors));
            }

            if (context is null) return Assembly.Load(stream.ToArray());
            stream.Position = 0;
            return context.LoadFromStream(stream);
        });
    }
}
