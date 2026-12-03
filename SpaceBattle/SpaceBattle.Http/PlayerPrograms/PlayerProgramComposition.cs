using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class PlayerProgramComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("PlayerPrograms");
        services.TryAddSingleton<IPlayerProgramLimits>(_ =>
        {
            var limits = Required<PlayerProgramLimits>(settings, "Limits");
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limits.SourceBytes);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limits.OutputBytes);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limits.JsonDepth);
            ArgumentOutOfRangeException.ThrowIfEqual(limits.SourceBytes, int.MaxValue);
            ArgumentOutOfRangeException.ThrowIfEqual(limits.OutputBytes, int.MaxValue);
            return limits;
        });
        services.TryAddSingleton(_ => Required<DockerProgramSettings>(settings, "Docker"));
        foreach (var key in settings.GetSection("Languages").Get<string[]>() ?? [])
        {
            services.AddSingleton<IPlayerProgramLanguage>(provider => ContainerProgramLanguage.Create(
                Required<ContainerLanguageSettings>(settings, key),
                provider.GetRequiredService<IPlayerProgramSandbox>()));
        }
        services.TryAddSingleton<IPlayerProgramStore, MemoryPlayerProgramStore>();
        services.TryAddSingleton<IProgramTurnReader>(provider => ProgramGameComposition.Reader(
            provider.GetRequiredService<IServerApplication>().Runtime.Find,
            provider.GetRequiredService<IBattleShipClassifier>(),
            provider.GetServices<IStateSectionProvider<IReadableGameItem>>()));
        services.TryAddSingleton<IProgramOrderSender>(provider =>
            new ProgramOrderSender(provider.GetRequiredService<IServerApplication>().Receiver));
        services.TryAddSingleton(provider => new PlayerProgramGame(provider.GetRequiredService<IProgramTurnReader>(),
            provider.GetRequiredService<IProgramOrderSender>()));
        services.TryAddSingleton<IPlayerProgramGame>(provider => provider.GetRequiredService<PlayerProgramGame>());
        services.TryAddSingleton<IProgramProcess>(provider =>
            new ProgramProcess(provider.GetRequiredService<DockerProgramSettings>().StreamDrainTimeout));
        services.TryAddSingleton<IPlayerProgramSandbox, DockerPlayerProgramSandbox>();
        services.TryAddSingleton<IProgramOrderReader, JsonProgramOrderReader>();
        services.TryAddSingleton<PlayerProgramService>();
        services.TryAddSingleton<IProgramOrderFlow>(provider => provider.GetRequiredService<PlayerProgramService>());
    }

    private static T Required<T>(IConfiguration configuration, string key) where T : class =>
        configuration.GetRequiredSection(key).Get<T>() ?? throw new InvalidOperationException($"Missing player program settings '{key}'.");
}
