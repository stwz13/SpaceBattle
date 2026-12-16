using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class DockerSessionProgramSandbox : IPlayerProgramSandbox, IPlayerProgramSessionSandbox, IDisposable
{
    private readonly IProgramProcess _process;
    private readonly DockerProgramSettings _settings;
    private readonly IPlayerProgramLimits _limits;
    private readonly DockerPlayerProgramSandbox _manual;
    private readonly DockerProgramSessionHost _sessions;
    private readonly ILogger<DockerSessionProgramSandbox> _logger;

    public DockerSessionProgramSandbox(IProgramProcess process, DockerProgramSettings settings, IPlayerProgramLimits limits,
        DockerProgramSessionHost sessions, ILogger<DockerSessionProgramSandbox> logger)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _manual = new DockerPlayerProgramSandbox(process, settings, limits);
        _process = process;
        _settings = settings;
        _limits = limits;
    }

    public Task<string> Run(ProgramContainerLaunch launch, string source, ProgramTurn turn, CancellationToken cancellationToken) =>
        _manual.Run(launch, source, turn, cancellationToken);

    public IPlayerProgramSession Open(ProgramContainerLaunch launch, string game, string player)
    {
        ArgumentNullException.ThrowIfNull(launch);
        ArgumentException.ThrowIfNullOrWhiteSpace(game);
        ArgumentException.ThrowIfNullOrWhiteSpace(player);
        return _sessions.Open(game, player, released =>
            new DockerProgramSession(_process, _settings, _limits, _manual.Slots, launch, game, player, _logger, released));
    }

    public void Dispose() => _manual.Dispose();
}
