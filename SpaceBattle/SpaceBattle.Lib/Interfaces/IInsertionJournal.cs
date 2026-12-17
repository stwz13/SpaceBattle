namespace SpaceBattle.Lib;

/// <summary>Storage that records insertion compensation in the supplied transaction.</summary>
public interface IInsertionJournal
{
    bool RecordsInsertionsFor(ITransactionUndo transaction);
}
