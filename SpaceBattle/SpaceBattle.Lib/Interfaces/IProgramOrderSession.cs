namespace SpaceBattle.Lib;

/// <summary>One game. Cancellation discards the current turn, closure releases the generation before reuse.</summary>
public interface IProgramOrderSession : IProgramOrderFlow, IProgramSessionOwner;
