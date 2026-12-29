using ICommand = Platform.Runtime.ICommand;
using System.Reflection;

namespace SpaceBattle.Lib;

public class RegisterIoCDependencyGeneratedStrategies(Assembly assembly, IEnumerable<Dependency> dependencies) : ICommand
{
    private readonly RegisterIoCDependencyGeneratedStrategiesWithAdapters _registration =
        new([assembly], [], dependencies);

    public void Execute() => _registration.Execute();
}
