using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class ProjectionProbeLanguage(TaskCompletionSource<ProgramTurn> turns) : IPlayerProgramLanguage
{
    public string Name => "projection-language";

    public Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken)
    {
        turns.TrySetResult(turn);
        return Task.FromResult("""{"id":"s1","action":"Rotation"}""");
    }
}
