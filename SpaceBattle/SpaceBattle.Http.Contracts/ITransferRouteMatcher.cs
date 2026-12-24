namespace SpaceBattle.Http;

/// <summary>Matches the segments following /games/{id}/ for forwarded GET requests.</summary>
public interface ITransferRouteMatcher
{
    bool Matches(IReadOnlyList<string> resource);
}
