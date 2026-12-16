using System.Runtime.CompilerServices;
using Microsoft.Extensions.ObjectPool;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.ObjectPooling;

public sealed class ObjectPoolExtension(ObjectPoolProvider provider) : IServerExtension
{
    private readonly ObjectPoolProvider _provider = provider ?? throw new ArgumentNullException(nameof(provider));

    public void Configure(ServerExtensionRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        var pools = new ConditionalWeakTable<IGameItemStorage, GameItemPool>();
        var fallback = new GameItemFactory();

        IGameItemFactory CurrentFactory() =>
            ScopeExecution.TryResolve<IGameItemStorage>(GameItemStorageDependencies.Storage, out var storage)
                ? pools.GetValue(storage, _ => new GameItemPool(_provider))
                : fallback;

        registration.UseGameItemFactory(new ScopedFactory(CurrentFactory));
        registration.UseBattleContextFactory(new PoolingContextFactory(new BattleContextFactory()));
    }

    private sealed class ScopedFactory(Func<IGameItemFactory> current) : IGameItemFactory
    {
        public IGameItem Create() => current().Create();
        public IGameItem Create(IEnumerable<KeyValuePair<string, object>> properties) => current().Create(properties);
    }

    private sealed class PoolingContextFactory(IBattleContextFactory inner) : IBattleContextFactory
    {
        public IBattleContext Create(string id)
        {
            var context = inner.Create(id);
            return new BattleContext(context.Id, new ReturningGameItemStorage(context.Storage));
        }
    }
}
