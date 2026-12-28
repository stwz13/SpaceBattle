using System.Text.Json;

namespace SpaceBattle.Plugins.PlayerMatchmaking;

internal sealed class DirectoryPlayerStore : IRegisteredPlayerStore
{
    private readonly string _directory;

    public DirectoryPlayerStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = Directory.CreateDirectory(directory).FullName;
    }

    public RegisteredPlayer? Find(string normalizedLogin)
    {
        try
        {
            using var stream = File.OpenRead(AccountPath(normalizedLogin));
            return JsonSerializer.Deserialize<RegisteredPlayer>(stream)
                ?? throw new InvalidDataException("A registered player file was empty.");
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    public bool TryAdd(string normalizedLogin, RegisteredPlayer player)
    {
        var destination = AccountPath(normalizedLogin);
        var temporary = Path.Combine(_directory, $".account-{Guid.NewGuid():N}.tmp");
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        var stream = new FileStream(temporary, options);
        try
        {
            using (stream)
            {
                JsonSerializer.Serialize(stream, player);
                stream.Flush(flushToDisk: true);
            }
            try
            {
                File.Move(temporary, destination);
                return true;
            }
            catch (IOException) when (File.Exists(destination))
            {
                return false;
            }
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private string AccountPath(string normalizedLogin) => Path.Combine(_directory, $"account-{normalizedLogin}.json");
}
