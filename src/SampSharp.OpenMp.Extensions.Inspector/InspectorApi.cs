using System.Diagnostics;
using System.Runtime.InteropServices;
using SampSharp.Entities.SAMP;

namespace SampSharp.Entities.Extensions.Inspector;

/// <summary>
/// The operations of the page. Must be used on the main thread.
/// </summary>
internal sealed class InspectorApi(
    EntityReader reader,
    EventLog events,
    SystemReader systems,
    TickMeter ticks,
    EventTimings timings,
    IEntityManager entityManager,
    SampSharpEnvironment? environment,
    InspectorOptions options)
{
    public bool AllowModifications => options.AllowModifications;

    public EntityReader Entities => reader;

    public EventLog Events => events;

    public SystemReader Systems => systems;

    public EventTimings Timings => timings;

    public Overview ReadOverview()
    {
        var entities = 0;
        var players = 0;
        var counts = new Dictionary<Type, int>();

        foreach (var (_, components) in reader.Walk())
        {
            entities++;

            if (components.Any(x => x is Player))
            {
                players++;
            }

            foreach (var component in components)
            {
                counts[component.GetType()] = counts.GetValueOrDefault(component.GetType()) + 1;
            }
        }

        using var process = Process.GetCurrentProcess();

        return new Overview(
            entities,
            entityManager.GetRootEntities().Length,
            counts.Values.Sum(),
            players,
            ToComponentTypes(counts).Take(10).ToArray(),
            ticks.TicksPerSecond,
            ticks.LongestTickMilliseconds,
            (DateTime.Now - process.StartTime).TotalSeconds,
            GC.GetTotalMemory(false) / (1024.0 * 1024.0),
            [GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)],
            RuntimeInformation.FrameworkDescription,
            environment?.EnvironmentName ?? "",
            environment?.EntryAssembly.GetName().Name ?? "",
            options.AllowModifications);
    }

    public ComponentType[] ReadComponentTypes()
    {
        return ToComponentTypes(reader.Walk()
                .SelectMany(x => x.Components)
                .GroupBy(x => x.GetType())
                .ToDictionary(x => x.Key, x => x.Count()))
            .ToArray();
    }

    /// <returns>False when the entity does not exist.</returns>
    public bool Destroy(int handle)
    {
        if (!reader.TryGetEntity(handle, out var entity))
        {
            return false;
        }

        // Destroying a player would leave the connection without its entity.
        if (HasPlayer(entity))
        {
            throw new InvalidOperationException("A player, or the parent of a player, cannot be destroyed.");
        }

        entityManager.Destroy(entity);
        return true;
    }

    /// <returns>False when the entity or component does not exist.</returns>
    public bool SetValue(int handle, SetValueRequest request)
    {
        if (!reader.TryGetEntity(handle, out var entity))
        {
            return false;
        }

        var component = entityManager.GetComponents<Component>(entity)
            .Where(x => x.GetType().FullName == request.Component)
            .ElementAtOrDefault(request.Index);

        if (component == null)
        {
            return false;
        }

        // The most derived property, as a hidden one with the same name may exist on a base type.
        var property = component.GetType().GetProperties()
            .Where(x => x.Name == request.Member)
            .MaxBy(x => Depth(x.DeclaringType!));

        if (property == null || !EntityReader.IsEditable(property))
        {
            throw new InvalidOperationException($"{request.Member} cannot be changed.");
        }

        property.SetValue(component, ValueFormatter.Parse(request.Value, property.PropertyType));
        return true;
    }

    private bool HasPlayer(EntityId entity)
    {
        return entityManager.GetComponent<Player>(entity) != null ||
               entityManager.GetChildren(entity).Any(HasPlayer);
    }

    private static int Depth(Type type)
    {
        return type.BaseType == null ? 0 : 1 + Depth(type.BaseType);
    }

    private static IEnumerable<ComponentType> ToComponentTypes(Dictionary<Type, int> counts)
    {
        return counts
            .Select(x => new ComponentType(x.Key.Name, x.Key.FullName!, x.Value))
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.FullName);
    }
}
