using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IHttpProgramOrderSubmission
{
    Task<IResult> Run(IProgramOrderFlow programs, PlayerIdentity player, CancellationToken cancellationToken);
}
