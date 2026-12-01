using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed class ServerManagedItemAccessRule(string kind) : IAccessRule
{
    public void Check(IAuthenticatedMessage message, string itemId, IItemOwners owners)
    {
        if (message.Args.ValueKind == JsonValueKind.Object && message.Args.TryGetProperty("kind", out var value)
            && value.ValueKind == JsonValueKind.String && value.GetString() == kind)
            throw new UnauthorizedAccessException($"A player cannot create items of kind '{kind}'.");
    }
}
