using Applications.Ledger;
using Platform.Contracts;

namespace LedgerPolicyProbe;

public sealed class BranchPolicy : IApplicationModule, ILedgerPolicy
{
    public string Id => "branch-policy";
    public int SdkVersion => 1;

    public void Configure(IModuleRegistration registration) =>
        registration.Provide<ILedgerPolicy, BranchPolicy>(Lifetime.Process);

    public bool Allows(string subject, LedgerDuty duty) =>
        subject == "manager" && duty == LedgerDuty.ManageAccounts;

    public bool Supports(string currency) => currency == "GBP";
}
