using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Examples;

public sealed class RepairPlugin : ICommandContribution
{
    public void RegisterCommands(IPluginCommandRegistration registration) =>
        registration.RegisterCommand(MessageDependencies.CommandKey("Repair"), Create);

    private static ICommand Create(IGamePluginServices services, object[] args)
    {
        if (args is not [IAuthenticatedMessage message])
            throw new UnauthorizedAccessException("An authenticated player is required.");
        if (message.Args.ValueKind != JsonValueKind.Object ||
            !message.Args.TryGetProperty("shipId", out var ship) || ship.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(ship.GetString()))
            throw new MessageFormatException("Repair requires a ship identifier.");
        if (!message.Args.TryGetProperty("amount", out var amount) || amount.ValueKind != JsonValueKind.Number ||
            !amount.TryGetInt32(out var points) || points <= 0)
            throw new MessageFormatException("Repair requires a positive integer amount.");

        var target = services.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage).Get(ship.GetString()!);
        return new RepairCommand(target, points);
    }

    private sealed class RepairCommand(IGameItem target, int points) : ICommand
    {
        public void Execute() => target.SetProperty("Health", checked((int)target.GetProperty("Health") + points));
    }
}
