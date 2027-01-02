using Microsoft.Extensions.DependencyInjection;

namespace SampSharp.Entities.Extensions.Inspector.Tests;

internal static class Fakes
{
    // The entity manager of SampSharp is internal, so it is created by reflection.
    public static IEntityManager CreateEntityManager()
    {
        var type = typeof(IEntityManager).Assembly.GetType("SampSharp.Entities.EntityManager", true)!;
        return (IEntityManager)ActivatorUtilities.CreateInstance(new ServiceCollection().BuildServiceProvider(), type);
    }

    // The event dispatcher too, so tests see what a game mode receives.
    public static IEventDispatcher CreateEventDispatcher(IEntityManager entityManager, object system)
    {
        var assembly = typeof(IEventDispatcher).Assembly;
        var registry = new Registry(system.GetType());

        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(entityManager)
            .AddSingleton<ISystemRegistry>(registry)
            .AddSingleton(system.GetType(), system)
            .AddSingleton(typeof(IUnhandledExceptionHandler),
                assembly.GetType("SampSharp.Entities.UnhandledExceptionHandlerImpl", true)!)
            .BuildServiceProvider();

        var dispatcher = (IEventDispatcher)ActivatorUtilities.CreateInstance(services,
            assembly.GetType("SampSharp.Entities.EventDispatcher", true)!);
        registry.Load();
        return dispatcher;
    }

    public static InspectorApi CreateApi(IEntityManager entityManager, InspectorOptions options)
    {
        var reader = new EntityReader(entityManager);
        return new InspectorApi(reader, new EventLog(reader, options), new SystemReader(new Registry(typeof(object))),
            new TickMeter(), new EventTimings(), entityManager, null,
            options);
    }

    public sealed class Registry(Type type) : ISystemRegistry
    {
        private Action? _handlers;

        public void Load() => _handlers?.Invoke();

        public ReadOnlyMemory<ISystem> Get(Type systemType) => default;

        public ReadOnlyMemory<ISystem> Get<TSystem>() where TSystem : ISystem => default;

        public ReadOnlyMemory<Type> GetSystemTypes() => new[] { type };

        public void Register(Action handler) => _handlers += handler;
    }
}

internal sealed class Wallet : Component
{
    private readonly string _secret = "hunter";

    public int Money { get; set; } = 5000;

    public DayOfWeek Payday { get; set; } = DayOfWeek.Friday;

    public string Frozen { get; init; } = "frozen";

    public int Broken => throw new InvalidOperationException($"broken {_secret.Length}");
}
