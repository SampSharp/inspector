namespace SampSharp.Entities.Extensions.Inspector;

/// <summary>
/// Keeps when components were added to and destroyed on each entity. Must be used on the main thread.
/// </summary>
internal sealed class EntityHistory(IEntityManager entityManager)
{
    public const int Capacity = 50;

    private readonly Dictionary<EntityId, Queue<HistoryEntry>> _entries = [];
    private int _pruneAt = 1024;

    public void Attach(IEventDispatcher dispatcher)
    {
        Attach(dispatcher, BuiltInEvents.ComponentAdded, true);
        Attach(dispatcher, BuiltInEvents.ComponentDestroying, false);
    }

    public HistoryEntry[] Read(EntityId entity)
    {
        return _entries.TryGetValue(entity, out var entries) ? entries.ToArray() : [];
    }

    private void Attach(IEventDispatcher dispatcher, string name, bool added)
    {
        dispatcher.UseMiddleware(name, next => context =>
        {
            if (context.Arguments is [Component component, EntityId entity, ..])
            {
                Record(entity, component.GetType().Name, added);
            }

            return next(context);
        });
    }

    private void Record(EntityId entity, string component, bool added)
    {
        if (!_entries.TryGetValue(entity, out var entries))
        {
            Prune();
            _entries.Add(entity, entries = new Queue<HistoryEntry>());
        }

        entries.Enqueue(new HistoryEntry(DateTimeOffset.Now, component, added));

        while (entries.Count > Capacity)
        {
            entries.Dequeue();
        }
    }

    // Forgets destroyed entities once in a while.
    private void Prune()
    {
        if (_entries.Count < _pruneAt)
        {
            return;
        }

        foreach (var entity in _entries.Keys.Where(x => !entityManager.Exists(x)).ToArray())
        {
            _entries.Remove(entity);
        }

        _pruneAt = Math.Max(1024, _entries.Count * 2);
    }
}
