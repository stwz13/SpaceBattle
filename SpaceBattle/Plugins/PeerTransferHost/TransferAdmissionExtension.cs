using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class TransferAdmissionExtension(GameTransferRoutes routes) : IServerExtension
{
    public void Configure(ServerExtensionRegistration registration) => registration.AddAdmission(routes);
}
