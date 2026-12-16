using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class ProgramOrderSessionFactory(IProgramSessionLimits deadline, IEnumerable<IPlayerProgramLanguage> languages,
    IPlayerProgramGame game, IPlayerProgramLimits limits, IProgramOrderReader reader) : IProgramOrderSessionFactory
{
    private readonly IProgramSessionLimits _deadline = deadline ?? throw new ArgumentNullException(nameof(deadline));
    private readonly IEnumerable<IPlayerProgramLanguage> _languages = languages ?? throw new ArgumentNullException(nameof(languages));
    private readonly IPlayerProgramGame _game = game ?? throw new ArgumentNullException(nameof(game));
    private readonly IPlayerProgramLimits _limits = limits ?? throw new ArgumentNullException(nameof(limits));
    private readonly IProgramOrderReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));

    public IProgramOrderSession Open(IPlayerProgramStore programs) =>
        new SessionProgramOrderFlow(programs, new PlayerProgramSessions(_deadline.ExecutionTimeout),
            _languages, _game, _limits, _reader);
}
