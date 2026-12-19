namespace Applications.Ledger;

public interface ILedgerPolicy
{
    bool Allows(string subject, LedgerDuty duty);
    bool Supports(string currency);
}
