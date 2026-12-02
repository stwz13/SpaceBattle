namespace SpaceBattle.Lib;

public sealed record ActionConfiguration(string Name, Func<string[]> ReadSteps);
