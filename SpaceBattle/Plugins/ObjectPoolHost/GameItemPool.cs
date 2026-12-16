using Microsoft.Extensions.ObjectPool;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.ObjectPooling;

/// <summary>One pool per game. Each rental has its own identity in the game and in snapshots.</summary>
public sealed class GameItemPool : IGameItemFactory
{
    private readonly ObjectPool<ReusableItem> _free;

    public GameItemPool(ObjectPoolProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        _free = provider.Create(new ItemPolicy());
    }

    public IGameItem Create() => Create([]);

    public IGameItem Create(IEnumerable<KeyValuePair<string, object>> properties)
    {
        ArgumentNullException.ThrowIfNull(properties);
        var item = _free.Get();
        try
        {
            foreach (var property in properties)
                item.Properties.Add(property.Key, property.Value);
            return new Rental(item, _free);
        }
        catch
        {
            _free.Return(item);
            throw;
        }
    }

    internal sealed class ReusableItem(Dictionary<string, object> properties) : GameItem(properties)
    {
        public Dictionary<string, object> Properties { get; } = properties;
    }

    private sealed class ItemPolicy : PooledObjectPolicy<ReusableItem>
    {
        public override ReusableItem Create() => new(new Dictionary<string, object>(StringComparer.Ordinal));

        public override bool Return(ReusableItem item)
        {
            item.Properties.Clear();
            return true;
        }
    }

    internal sealed class Rental : IGameItem
    {
        private ReusableItem? _active;
        private ObjectPool<ReusableItem>? _owner;
        private KeyValuePair<string, object>[]? _retired;

        internal Rental(ReusableItem item, ObjectPool<ReusableItem> owner)
        {
            _active = item;
            _owner = owner;
        }

        // A tick can still read a retired projectile from its original snapshot.
        public object GetProperty(string name)
        {
            if (_active is not null) return _active.GetProperty(name);
            ArgumentNullException.ThrowIfNull(name);
            foreach (var entry in _retired!)
                if (entry.Key == name) return entry.Value;
            throw new KeyNotFoundException(name);
        }

        public void SetProperty(string name, object value)
        {
            if (_active is null)
            {
                _active = new ReusableItem(new Dictionary<string, object>(_retired!, StringComparer.Ordinal));
                _retired = null;
            }
            _active.SetProperty(name, value);
        }

        internal void Release()
        {
            if (_owner is not { } owner) return;
            var item = _active!;
            _retired = item.Properties.ToArray();
            _active = null;
            _owner = null;
            owner.Return(item);
        }
    }
}
