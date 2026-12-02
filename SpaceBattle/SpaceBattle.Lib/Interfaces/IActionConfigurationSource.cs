namespace SpaceBattle.Lib;

public interface IActionConfigurationSource
{
    IEnumerable<ActionConfiguration> Read();
}
