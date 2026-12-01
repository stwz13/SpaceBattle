namespace SpaceBattle.Lib;

public sealed record NamedErrorContext(string GameId, FailureSite Site, Exception Error);
