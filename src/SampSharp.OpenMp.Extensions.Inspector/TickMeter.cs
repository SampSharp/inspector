using System.Diagnostics;

namespace SampSharp.Entities.Extensions.Inspector;

/// <summary>
/// Measures the tick rate of the server over the last second.
/// </summary>
internal sealed class TickMeter
{
    private long _start = Stopwatch.GetTimestamp();
    private long _previous = Stopwatch.GetTimestamp();
    private int _count;
    private double _longest;

    public double TicksPerSecond { get; private set; }

    public double LongestTickMilliseconds { get; private set; }

    public void Tick()
    {
        var now = Stopwatch.GetTimestamp();
        _longest = Math.Max(_longest, Stopwatch.GetElapsedTime(_previous, now).TotalMilliseconds);
        _previous = now;
        _count++;

        var elapsed = Stopwatch.GetElapsedTime(_start, now).TotalSeconds;

        if (elapsed >= 1)
        {
            TicksPerSecond = _count / elapsed;
            LongestTickMilliseconds = _longest;
            _start = now;
            _count = 0;
            _longest = 0;
        }
    }
}
