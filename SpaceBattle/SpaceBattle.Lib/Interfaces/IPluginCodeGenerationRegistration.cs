namespace SpaceBattle.Lib;

public interface IPluginCodeGenerationRegistration
{
    void RegisterGeneratedCommands(params Type[] commands);
    void RegisterGeneratedAdapters(IEnumerable<Type> views, IEnumerable<Dependency> properties);
}
