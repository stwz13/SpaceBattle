namespace SpaceBattle.Lib;

internal sealed class ArchivedGamePolicy(IBattleResultReader reader) : IGameIdAdmission
{
    private readonly IBattleResultReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    public string? Denial(string gameId) => _reader.Find(gameId) is null ? null : "The game has already been archived.";
}
