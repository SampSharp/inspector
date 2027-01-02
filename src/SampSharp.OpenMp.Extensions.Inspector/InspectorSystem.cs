using Microsoft.Extensions.Logging;

namespace SampSharp.Entities.Extensions.Inspector;

internal sealed partial class InspectorSystem(
    IEntityManager entityManager,
    ISystemRegistry systemRegistry,
    IEventDispatcher eventDispatcher,
    InspectorOptions options,
    SampSharpEnvironment environment,
    ILogger<InspectorSystem> logger) : ITickingSystem, IDisposable
{
    private readonly TickMeter _ticks = new();
    private InspectorServer? _server;

    [Event]
    public void OnGameModeInit()
    {
        if (!options.AllowOutsideDevelopment &&
            !string.Equals(environment.EnvironmentName, "Development", StringComparison.OrdinalIgnoreCase))
        {
            LogNotInDevelopment();
            return;
        }

        // Game mode events run on the main thread, so this is the context which gets back to it.
        var mainThread = SynchronizationContext.Current!;

        var history = new EntityHistory(entityManager);
        var timings = new EventTimings();
        var reader = new EntityReader(entityManager, history);
        var events = new EventLog(reader, options);
        var changes = new ChangeFeed();
        var server = new InspectorServer(
            new InspectorApi(reader, events, new SystemReader(systemRegistry), _ticks, timings,
                entityManager, environment, options),
            changes, mainThread, options.Port);

        try
        {
            server.Start();
        }
        catch (Exception e)
        {
            server.Dispose();
            LogStartFailed(e, options.Port);
            return;
        }

        _server = server;
        changes.Attach(eventDispatcher);
        history.Attach(eventDispatcher);

        if (options.EventLogCapacity > 0)
        {
            events.Attach(eventDispatcher, BuiltInEvents.Names.Concat(SystemReader.GetEventNames(systemRegistry)));
        }

        // After the log, so logging is not part of the time. Only events with a handler have one to measure.
        timings.Attach(eventDispatcher, SystemReader.GetEventNames(systemRegistry));

        LogListening(options.Port);
    }

    public void Tick()
    {
        _ticks.Tick();
    }

    public void Dispose()
    {
        _server?.Dispose();
        _server = null;
    }

    [LoggerMessage(LogLevel.Information, "Inspector listening on http://localhost:{Port}/")]
    private partial void LogListening(int port);

    [LoggerMessage(LogLevel.Warning, "The inspector only runs in the Development environment.")]
    private partial void LogNotInDevelopment();

    [LoggerMessage(LogLevel.Error, "Could not start the inspector on port {Port}.")]
    private partial void LogStartFailed(Exception exception, int port);
}
