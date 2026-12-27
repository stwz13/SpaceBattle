using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public interface IAutomaticRosterPolicy
{
    void Validate(IReadOnlyCollection<string> players);
}
