namespace SpaceBattle.Lib;

public static class PluginServiceRegistration
{
    public static void RegisterFrom<T, TInput>(this IPluginServiceRegistration registration,
        GamePluginService<T> service, GamePluginService<TInput> input, Func<TInput, T> create)
        where T : class where TInput : class
    {
        ArgumentNullException.ThrowIfNull(create);
        registration.RegisterService(service.Using(input), scope => create(scope.Resolve<TInput>(input.Key)));
    }
}
