namespace SpaceBattle.Lib;

public interface IRefuelSource
{
    /// <summary>A rejected write must leave the reserve at its previous value.</summary>
    int FuelReserve { get; set; }
    int RefuelAmount { get; }
}
