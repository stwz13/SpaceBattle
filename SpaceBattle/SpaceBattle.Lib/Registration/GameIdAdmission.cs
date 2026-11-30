namespace SpaceBattle.Lib;

internal sealed class GameIdAdmission(IReadOnlyList<IGameIdAdmission> policies) : IGameIdAdmission
{
    public string? Denial(string gameId) => policies.Select(policy => policy.Denial(gameId)).FirstOrDefault(reason => reason is not null);
}
