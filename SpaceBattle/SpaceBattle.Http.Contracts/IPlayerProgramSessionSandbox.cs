using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IPlayerProgramSessionSandbox
{
    IPlayerProgramSession Open(ProgramContainerLaunch launch, string game, string player);
}
