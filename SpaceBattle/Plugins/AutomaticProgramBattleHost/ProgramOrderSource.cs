using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class ProgramOrderSource(Func<PlayerIdentity, CancellationToken, Task<ProgramOrder?>> read) : IOrderSource
{
    private readonly Func<PlayerIdentity, CancellationToken, Task<ProgramOrder?>> _read =
        read ?? throw new ArgumentNullException(nameof(read));

    public Task<ProgramOrder?> Read(PlayerIdentity player, CancellationToken token) => _read(player, token);
}
