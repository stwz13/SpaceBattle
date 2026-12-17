using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class PlayerProgramComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("PlayerPrograms");
        services.TryAddShared<IPlayerProgramLimits>(_ =>
        {
            var limits = Required<PlayerProgramLimits>(settings, "Limits");
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limits.SourceBytes);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limits.OutputBytes);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limits.JsonDepth);
            ArgumentOutOfRangeException.ThrowIfEqual(limits.SourceBytes, int.MaxValue);
            ArgumentOutOfRangeException.ThrowIfEqual(limits.OutputBytes, int.MaxValue);
            return limits;
        });
        services.TryAddShared<IPlayerProgramStore, MemoryPlayerProgramStore>();
        services.TryAddShared<IProgramTurnReader>(provider => ProgramGameComposition.Reader(
            provider.GetRequiredService<IServerApplication>().Runtime.Find));
        services.TryAddShared<IProgramOrderSender>(provider =>
            new ProgramOrderSender(provider.GetRequiredService<IServerApplication>().Receiver,
                provider.GetRequiredService<IProgramOrderMapper>()));
        services.TryAddShared(provider => new PlayerProgramGame(provider.GetRequiredService<IProgramTurnReader>(),
            provider.GetRequiredService<IProgramOrderSender>()));
        services.TryAddShared<IPlayerProgramGame>(provider => provider.GetRequiredService<PlayerProgramGame>());
        services.TryAddShared<IProgramOrderReader, JsonProgramOrderReader>();
        services.TryAddShared<PlayerProgramService>();
        services.TryAddShared<IProgramOrderFlow>(provider => provider.GetRequiredService<PlayerProgramService>());
    }

    private static T Required<T>(IConfiguration configuration, string key) where T : class =>
        configuration.GetRequiredSection(key).Get<T>() ?? throw new InvalidOperationException($"Missing player program settings '{key}'.");
}
