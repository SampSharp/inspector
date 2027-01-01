namespace SampSharp.Entities.Extensions.Inspector;

/// <summary>
/// Keeps the last events of the game mode. Must be used on the main thread.
/// </summary>
internal sealed class EventLog(EntityReader reader, InspectorOptions options)
{
    private readonly Queue<EventEntry> _entries = new();
    private long _sequence;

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
        var values = arguments.Select(Describe).ToArray();

        _entries.Enqueue(new EventEntry(++_sequence, DateTimeOffset.Now, name, values));

        while (_entries.Count > options.EventLogCapacity)
        {
            _entries.Dequeue();
        }
    }

    public EventEntry[] Read(long after)
    {
        return _entries.Where(x => x.Sequence > after).ToArray();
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
