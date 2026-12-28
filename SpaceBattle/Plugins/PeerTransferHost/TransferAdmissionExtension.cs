using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class TransferAdmissionExtension(GameTransferRoutes routes) : IBattleExtension
{
    public void Configure(BattleExtensionRegistration registration) => registration.AddAdmission(routes);
}
