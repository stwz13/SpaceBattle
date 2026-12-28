namespace SpaceBattle.Lib;

public interface IRefuelTarget
{
    /// <summary>
    /// A rejected write must leave the balance at its previous value.
    /// After accepting a credit, the setter must allow restoring the previous balance.
    /// </summary>
    int Fuel { get; set; }
}
