using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IHttpProgramSubmission { Task<IResult> Run(IProgramOrderFlow programs, PlayerIdentity player, CancellationToken cancellationToken); }
