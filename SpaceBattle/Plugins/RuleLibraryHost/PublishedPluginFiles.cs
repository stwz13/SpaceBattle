using System.Security.Cryptography;
using System.Text;

namespace SpaceBattle.Http;

internal sealed class PublishedPluginFiles(IConfiguration configuration)
{
    internal const int MaximumSize = 8 * 1024 * 1024;

    private string Root => Path.GetFullPath(configuration["Server:GamePlugins:Storage"] ?? "plugins/library",
        AppContext.BaseDirectory);

    public IEnumerable<string> Names() => Directory.Exists(Root)
        ? Directory.EnumerateDirectories(Root).Where(directory => Path.GetFileName(directory).Length == 64)
            .Select(directory => Path.Combine(directory, "package")).Where(File.Exists).Select(File.ReadAllText)
        : [];

    public string AssemblyPath(string name) => Path.Combine(Root, NameHash(name), "module.dll");

    public async Task Publish(string name, Stream content, Action<string, string> validate, CancellationToken cancellation)
    {
        if (name.Length is 0 or > 64 || !char.IsAsciiLetterOrDigit(name[0])
            || name.Any(ch => !char.IsAsciiLetterOrDigit(ch) && ch is not ('.' or '-' or '_' or '@')))
            throw new ArgumentException("Expected a versioned plugin identifier.");

        var destination = Path.GetDirectoryName(AssemblyPath(name))!;
        if (Directory.Exists(destination)) throw new InvalidOperationException("That plugin version already exists.");
        Directory.CreateDirectory(Root);
        var incoming = Path.Combine(Root, ".incoming-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(incoming);
        try
        {
            var path = Path.Combine(incoming, "module.dll");
            await Save(content, path, cancellation);
            validate(name, path);
            await File.WriteAllTextAsync(Path.Combine(incoming, "package"), name, cancellation);
            try { Directory.Move(incoming, destination); }
            catch (IOException) when (Directory.Exists(destination))
            { throw new InvalidOperationException("That plugin version already exists."); }
        }
        finally
        {
            if (Directory.Exists(incoming)) Directory.Delete(incoming, recursive: true);
        }
    }

    private static async Task Save(Stream source, string destination, CancellationToken cancellation)
    {
        await using var target = File.Create(destination);
        var buffer = new byte[81920];
        int read, length = 0;
        while ((read = await source.ReadAsync(buffer, cancellation)) > 0)
        {
            length += read;
            if (length > MaximumSize) throw new ArgumentException("The DLL exceeds the upload size limit.");
            await target.WriteAsync(buffer.AsMemory(0, read), cancellation);
        }
    }

    private static string NameHash(string name) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name)));
}
