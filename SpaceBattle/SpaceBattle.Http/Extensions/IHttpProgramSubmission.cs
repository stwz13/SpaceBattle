using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IHttpProgramSubmission { Task<IResult> Run(PlayerProgramService programs, PlayerIdentity player, CancellationToken cancellationToken); }
