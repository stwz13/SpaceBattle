namespace SpaceBattle.Lib;

public sealed class TransferConflictException()
    : ArgumentException("The target already hosts this game.");
