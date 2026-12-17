namespace SpaceBattle.Contracts;

public sealed record GameStep(long Number, long Sequence, string[] Submitted);
