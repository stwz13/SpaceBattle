using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;

namespace SpaceBattle.Http;

internal static partial class DashboardPluginUploadEndpoints
{
    private const int MaxBytes = 8 * 1024 * 1024;
    private const string UploadHeader = "X-SpaceBattle-Plugin";

    public static void Map(RouteGroupBuilder dashboard, DashboardOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.PluginUploadDirectory) || string.IsNullOrEmpty(options.AccessKey)) return;

        var directory = Path.GetFullPath(options.PluginUploadDirectory, AppContext.BaseDirectory);
        var uploads = dashboard.MapGroup("/plugins");
        uploads.MapGet("/", () => Results.Ok(new { maxBytes = MaxBytes }));
        uploads.MapPost("/{name}", (string name, HttpContext context) => Stage(name, context, directory));
    }

    private static async Task<IResult> Stage(string name, HttpContext context, string directory)
    {
        if (context.Request.Headers[UploadHeader] != "1") return Results.StatusCode(StatusCodes.Status403Forbidden);
        if (!DllName().IsMatch(name)) return Results.BadRequest(new { error = "Укажите допустимое имя DLL." });
        if (!string.Equals(context.Request.ContentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        if (context.Request.ContentLength is > MaxBytes) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

        var bytes = new byte[MaxBytes + 1];
        var size = await context.Request.Body.ReadAtLeastAsync(bytes, bytes.Length, false, context.RequestAborted);
        if (size > MaxBytes) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        if (!IsManagedLibrary(bytes, size)) return Results.BadRequest(new { error = "Файл не является управляемой DLL .NET." });

        var folder = Guid.NewGuid().ToString("N");
        var path = Path.Combine(directory, folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var uploading = path + ".upload";
        try
        {
            await using (var stream = new FileStream(uploading, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await stream.WriteAsync(bytes.AsMemory(0, size), context.RequestAborted);
            File.Move(uploading, path);
        }
        finally { File.Delete(uploading); }

        return Results.Json(new { file = $"{folder}/{name}" }, statusCode: StatusCodes.Status201Created);
    }

    private static bool IsManagedLibrary(byte[] bytes, int size)
    {
        try
        {
            using var stream = new MemoryStream(bytes, 0, size, writable: false);
            using var image = new PEReader(stream);
            return image.PEHeaders.IsDll && image.HasMetadata && image.GetMetadataReader().IsAssembly;
        }
        catch (BadImageFormatException) { return false; }
    }

    [GeneratedRegex(@"\A(?!(?:con|prn|aux|nul|com[0-9]|lpt[0-9])\.)[a-z0-9][a-z0-9._-]{0,95}\.dll\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DllName();
}
