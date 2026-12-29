using System.Diagnostics;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class DockerProgramHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("PlayerPrograms");
        services.TryAddShared(_ => Required<DockerProgramSettings>(settings, "Docker"));
        services.TryAddShared<IProgramSessionLimits>(provider => provider.GetRequiredService<DockerProgramSettings>());
        foreach (var key in settings.GetSection("Languages").Get<string[]>() ?? [])
        {
            services.AddShared<IPlayerProgramLanguage>(provider => SessionContainerLanguage.Create(
                Required<ContainerLanguageSettings>(settings, key),
                provider.GetRequiredService<IPlayerProgramSandbox>()));
        }
        services.TryAddShared<IProgramProcess>(provider =>
            new ProgramProcess(provider.GetRequiredService<DockerProgramSettings>().StreamDrainTimeout, Process.Start));
        services.TryAddShared<DockerProgramSessionHost>();
        services.AddHostedService(provider => provider.GetRequiredService<DockerProgramSessionHost>());
        services.TryAddShared<IPlayerProgramSandbox, DockerSessionProgramSandbox>();
    }

    private static T Required<T>(IConfiguration configuration, string key) where T : class =>
        configuration.GetRequiredSection(key).Get<T>() ?? throw new InvalidOperationException($"Missing player program settings '{key}'.");
}
