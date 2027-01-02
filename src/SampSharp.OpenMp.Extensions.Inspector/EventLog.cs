namespace SampSharp.Entities.Extensions.Inspector;

/// <summary>
/// Keeps the last events of the game mode. Must be used on the main thread.
/// </summary>
internal sealed class EventLog(EntityReader reader, InspectorOptions options)
{
    private readonly Queue<EventEntry> _entries = new();

    // Kept apart, as creating a few hundred objects would otherwise push every other event out of the log.
    private readonly Queue<EventEntry> _componentEntries = new();
    private long _sequence;

    /// <summary>
    /// Gets the sequence number of the last event. Can be read from any thread.
    /// </summary>
    public long Sequence => Interlocked.Read(ref _sequence);

    public void Attach(IEventDispatcher dispatcher, IEnumerable<string> names)
    {
        foreach (var name in names.Distinct().Where(x => !options.IgnoredEvents.Contains(x)))
        {
            dispatcher.UseMiddleware(name, next => context =>
            {
                // The arguments are read before the handlers run, which may destroy what they refer to.
                Record(context.Name, context.Arguments);
                return next(context);
            });
        }
    }

    public void Record(string name, object[] arguments)
    {
        var isComponentEvent = name is BuiltInEvents.ComponentAdded or BuiltInEvents.ComponentDestroying;
        var entries = isComponentEvent ? _componentEntries : _entries;

        // The first argument of a component event is the component, which is more telling by its type than by the
        // label of its entity, which the second argument has.
        var values = arguments
            .Select((x, i) => isComponentEvent && i == 0 && x is Component
                ? new EventArgumentValue(x.GetType().Name, null)
                : Describe(x))
            .ToArray();

        entries.Enqueue(new EventEntry(_sequence + 1, DateTimeOffset.Now, name, values));
        Interlocked.Increment(ref _sequence);

        while (entries.Count > options.EventLogCapacity)
        {
            entries.Dequeue();
        }
    }

    public EventEntry[] Read(long after)
    {
        return _entries.Concat(_componentEntries)
            .Where(x => x.Sequence > after)
            .OrderBy(x => x.Sequence)
            .ToArray();
    }

    // Logging must never break the event which is logged.
    private EventArgumentValue Describe(object argument)
    {
        try
        {
            var link = reader.GetLink(argument);
            var value = argument is EntityId id && link != null
                ? reader.Reference(id).Label
                : argument is Component component && link != null
                    ? reader.Reference(component.Entity).Label
                    : ValueFormatter.Format(argument);

            return new EventArgumentValue(value, link);
        }
        catch (Exception e)
        {
            return new EventArgumentValue(e.GetType().Name, null);
        }
    }
}
