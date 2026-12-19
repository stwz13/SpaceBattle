using Applications.Ledger;
using Platform.Contracts;

namespace Platform.Tests;

public sealed class ReceiptExtension : IApplicationModule, IReceiptQuery, ILedgerPolicy
{
    public string Id => "branch";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<IReceiptQuery, ReceiptExtension>(Lifetime.Process, multiple: true);
        registration.Provide<ILedgerPolicy, ReceiptExtension>(Lifetime.Process);
    }

    public string Name => "Redacted";
    public string? Project(string? value) => null;
    public bool Allows(string subject, LedgerDuty duty) => subject == "manager" && duty == LedgerDuty.ManageAccounts;
    public bool Supports(string currency) => currency == "GBP";
}
