using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SpaceBattle.Lib;

public class RoslynSourceCompiler : ISourceCompiler
{
    private readonly ConcurrentDictionary<string, Assembly> _compiled;
    private readonly Assembly? _streamedAssembly;
    private readonly string? _metadataPath;

    public RoslynSourceCompiler() : this(new ConcurrentDictionary<string, Assembly>()) { }

    public RoslynSourceCompiler(ConcurrentDictionary<string, Assembly> compiled)
    {
        ArgumentNullException.ThrowIfNull(compiled);
        _compiled = compiled;
    }

    public RoslynSourceCompiler(Assembly streamedAssembly, string metadataPath) : this()
    {
        ArgumentNullException.ThrowIfNull(streamedAssembly);
        ArgumentException.ThrowIfNullOrWhiteSpace(metadataPath);
        _streamedAssembly = streamedAssembly;
        _metadataPath = metadataPath;
    }

    public Assembly Compile(string source, IEnumerable<Assembly> references)
    {
        var assemblies = references.ToArray();
        var contexts = assemblies.Select(AssemblyLoadContext.GetLoadContext).OfType<AssemblyLoadContext>()
            .Where(context => context != AssemblyLoadContext.Default).Distinct().ToArray();
        return contexts.Length switch
        {
            0 => _compiled.GetOrAdd(source, text => Emit(text, assemblies, null)),
            1 => Emit(source, assemblies, contexts[0]),
            _ => throw new InvalidOperationException("Generated code cannot reference multiple plugin load contexts."),
        };
    }

    private Assembly Emit(string source, Assembly[] references, AssemblyLoadContext? context)
    {
        var trusted = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

        // A plugin loaded from a stream has no Location. Read its metadata from the file being prepared.
        var paths = references.Where(assembly => assembly != _streamedAssembly).Select(assembly => assembly.Location)
            .Concat(trusted)
            .Where(path => !string.IsNullOrEmpty(path))
            .GroupBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First());
        IEnumerable<PortableExecutableReference> metadata = paths.Select(path => MetadataReference.CreateFromFile(path));
        if (_streamedAssembly is { } streamed && references.Contains(streamed))
            metadata = metadata.Prepend(MetadataReference.CreateFromImage(File.ReadAllBytes(_metadataPath!)));

        var compilation = CSharpCompilation.Create(
            GeneratedNames.Namespace + "_" + Guid.NewGuid().ToString("N"),
            new[] { CSharpSyntaxTree.ParseText(source) },
            metadata,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        if (!result.Success)
        {
            var errors = result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            throw new InvalidOperationException("Generated code does not compile:\n" + string.Join("\n", errors));
        }

        // Resolve plugin types against the instance that supplied the command, including during upload validation.
        stream.Position = 0;
        return context is null ? Assembly.Load(stream.ToArray()) : context.LoadFromStream(stream);
    }
}
