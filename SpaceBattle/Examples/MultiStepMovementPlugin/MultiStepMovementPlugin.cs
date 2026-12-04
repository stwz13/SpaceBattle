using SpaceBattle.Lib;

namespace SpaceBattle.Examples;

public sealed class MultiStepMovementPlugin : IGamePlugin
{
    public void Configure(IGamePluginRegistration registration) =>
        registration.RegisterService(MovementDependencies.Batch, _ => new MultiStepMovementBatch());
}
