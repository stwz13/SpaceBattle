using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public class RegisterIoCDependencyActionConfigurations : ICommand
{
    private readonly IEnumerable<ActionConfiguration> _actions;

    public RegisterIoCDependencyActionConfigurations(string directory)
        : this(new DirectoryActionConfigurationSource(directory).Read()) { }

    private RegisterIoCDependencyActionConfigurations(IEnumerable<ActionConfiguration> actions) =>
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));

    public static RegisterIoCDependencyActionConfigurations FromEntries(IEnumerable<ActionConfiguration> actions) => new(actions);

    public void Execute()
    {
        foreach (var action in _actions)
        {
            var key = action.Name + ".Config";
            IoCRegistrar.Register(key, _ => action.ReadSteps());
            IoCRegistrar.Register("Specs." + action.Name, _ => Ioc.Resolve<string[]>(key));
        }
    }
}
