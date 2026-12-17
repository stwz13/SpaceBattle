namespace SpaceBattle.Lib;

public interface IPlayerProgramSession : IAsyncDisposable
{
    Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken);
}

public interface IPlayerProgramSessionLanguage : IPlayerProgramLanguage
{
    IPlayerProgramSession Open(string game, string player);
}

public interface IProgramSessionOwner
{
    Task CloseSessions();
}
