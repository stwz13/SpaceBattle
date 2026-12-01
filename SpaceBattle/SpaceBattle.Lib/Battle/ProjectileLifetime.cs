using System.Runtime.CompilerServices;

namespace SpaceBattle.Lib;

internal sealed class ProjectileLifetime(IGameItemStorage storage, int maxTicks)
{
    internal const string Kind = "Projectile";
    private readonly ConditionalWeakTable<IGameItem, Flight> _flights = new();

    public static bool IsProjectile(IGameItem item) =>
        BattleItemProperties.Read<string>(item, SerializationDependencies.KindProperty) == Kind;

    public static bool IsFlying(IGameItem item) => IsProjectile(item) &&
        !BattleItemProperties.IsDestroyed(item) &&
        !string.IsNullOrWhiteSpace(BattleItemProperties.Read<string>(item, "Owner"));

    public int GetAge(IGameItem projectile) => _flights.TryGetValue(projectile, out var flight) ? flight.Age : 0;

    public void RestoreAge(IGameItem projectile, int age) => FlightFor(projectile).Age = age;

    public bool HasExpired(IGameItem item) => GetAge(item) >= maxTicks;

    public void CompleteTick(IReadOnlyCollection<IGameItem> items)
    {
        foreach (var projectile in items.Where(IsFlying))
        {
            var flight = FlightFor(projectile);
            if (flight.Age >= maxTicks - 1)
                Retire(projectile);
            else
                flight.Age++;
        }
    }

    private Flight FlightFor(IGameItem projectile) => _flights.GetValue(projectile, static _ => new Flight());

    public void Retire(IGameItem projectile)
    {
        projectile.SetProperty(nameof(IDestructible.Destroyed), true);
        _flights.Remove(projectile);
        var id = (string)projectile.GetProperty(SerializationDependencies.IdProperty);
        try
        {
            if (ReferenceEquals(storage.Get(id), projectile))
                storage.Remove(id);
        }
        catch (KeyNotFoundException)
        {
            // A configured hit can already have removed the projectile.
        }
    }

    private sealed class Flight
    {
        public int Age { get; set; }
    }
}
