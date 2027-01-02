namespace SampSharp.Entities.Extensions.Inspector;

/// <summary>
/// Counts the components which are added to and destroyed in the game mode, so the page knows when to read again.
/// </summary>
internal sealed class ChangeFeed
{
    private long _structure;

    /// <summary>
    /// Gets a number which changes when a component is added or destroyed. Can be read from any thread.
    /// </summary>
    public long Structure => Interlocked.Read(ref _structure);

    public void Attach(IEventDispatcher dispatcher)
    {
        foreach (var name in (string[])[BuiltInEvents.ComponentAdded, BuiltInEvents.ComponentDestroying])
        {
            dispatcher.UseMiddleware(name, next => context =>
            {
                // Counted after the handlers, so a component which is being destroyed is read once it is gone.
                var result = next(context);
                Interlocked.Increment(ref _structure);
                return result;
            });
        }
    }
}
