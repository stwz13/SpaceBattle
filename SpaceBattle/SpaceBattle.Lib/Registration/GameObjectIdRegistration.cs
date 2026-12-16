namespace SpaceBattle.Lib;

public static class GameObjectIdRegistration
{
    public static void RegisterIds(this IGamePluginRegistration registration, GamePluginService<IGameObjectIds> key,
        ulong space)
    {
        ArgumentNullException.ThrowIfNull(registration);
        ArgumentNullException.ThrowIfNull(key);
        registration.RegisterService(key, services => new GameObjectIds(space,
            services.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage), () => services.Undo));
        registration.RegisterSnapshotSection(key.Key, services => services.Resolve<IGameObjectIds>(key.Key).Save(),
            (services, data) => services.Resolve<IGameObjectIds>(key.Key).Restore(data));
    }
}
