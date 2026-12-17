using OrderArguments = (string Actor, System.Collections.Generic.IReadOnlyDictionary<string, string> Roles);

namespace SpaceBattle.Lib;

public interface IGameContextOrder
{
    string Action { get; }
    string ActorRole { get; }
    IReadOnlyList<string> OtherRoles { get; }
    RoleAction<OrderArguments> Binding { get; }
}
