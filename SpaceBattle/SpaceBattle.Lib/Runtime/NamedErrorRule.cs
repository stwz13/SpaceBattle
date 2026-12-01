namespace SpaceBattle.Lib;

public sealed record NamedErrorRule(FailureSite Site, string ExceptionType, string Action);
