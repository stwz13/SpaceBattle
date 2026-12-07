using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IPlayerProgramSessionSandbox
{
    IPlayerProgramSession Open(ProgramContainerLaunch launch, string game, string player);
}

internal sealed record SessionContainerLanguage(ContainerProgramLanguage Manual, IPlayerProgramSessionSandbox Sessions)
    : IPlayerProgramSessionLanguage
{
    public static IPlayerProgramLanguage Create(ContainerLanguageSettings settings, IPlayerProgramSandbox sandbox)
    {
        var manual = (ContainerProgramLanguage)ContainerProgramLanguage.Create(settings, sandbox);
        return sandbox is IPlayerProgramSessionSandbox sessions ? new SessionContainerLanguage(manual, sessions) : manual;
    }

    public string Name => Manual.Name;
    public Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken) =>
        Manual.Run(source, turn, cancellationToken);

    public IPlayerProgramSession Open(string game, string player) => Sessions.Open(Manual.Launch, game, player);
}
