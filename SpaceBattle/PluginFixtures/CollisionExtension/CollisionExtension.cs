using SpaceBattle.Lib;

namespace SpaceBattle.Fixtures;

public sealed record MovingSelector() : CollisionSelector("Moving", contact => new[] { contact, contact.Reverse() }
    .Where(pair => pair.FirstPath != pair.FirstPath.AtEnd()));

public sealed record DifferentKindsCondition() : CollisionCondition("DifferentKinds", (first, second) =>
    !Equals(first.GetProperty("Kind"), second.GetProperty("Kind")));

public sealed record DrainEffect() : CollisionEffectFactory("Drain", new { }, _ => (services, contact) =>
    CollisionPropertyWrite.Prepare(contact.First, "Fuel", contact.First.GetProperty("Fuel"), 0, services.Undo));
