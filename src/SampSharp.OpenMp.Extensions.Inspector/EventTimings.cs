using System.Diagnostics;

namespace SampSharp.Entities.Extensions.Inspector;

/// <summary>
/// Measures how long the handlers of each event take. Must be used on the main thread.
/// </summary>
internal sealed class EventTimings
{
    private readonly Dictionary<string, (long Count, TimeSpan Total, TimeSpan Longest)> _timings = [];

    public void Attach(IEventDispatcher dispatcher, IEnumerable<string> names)
    {
        foreach (var name in names.Distinct())
        {
            dispatcher.UseMiddleware(name, next => context =>
            {
                var start = Stopwatch.GetTimestamp();

                try
                {
                    return next(context);
                }
                finally
                {
                    Record(context.Name, Stopwatch.GetElapsedTime(start));
                }
            });
        }
    }

    public void Record(string name, TimeSpan duration)
    {
        var (count, total, longest) = _timings.GetValueOrDefault(name);
        _timings[name] = (count + 1, total + duration, duration > longest ? duration : longest);
    }

    public EventTiming[] Read()
    {
        return _timings
            .Select(x => new EventTiming(x.Key, x.Value.Count, x.Value.Total.TotalMilliseconds,
                x.Value.Total.TotalMilliseconds / x.Value.Count, x.Value.Longest.TotalMilliseconds))
            .OrderByDescending(x => x.TotalMilliseconds)
            .ToArray();
    }
}
