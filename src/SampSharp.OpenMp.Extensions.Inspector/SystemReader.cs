using System.Reflection;

namespace SampSharp.Entities.Extensions.Inspector;

/// <summary>
/// Describes the systems of the game mode, their events and their timers.
/// </summary>
internal sealed class SystemReader(ISystemRegistry systemRegistry)
{
    public SystemInfo[] Read()
    {
        return systemRegistry.GetSystemTypes().ToArray()
            .Select(type => new SystemInfo(
                type.Name,
                type.FullName!,
                typeof(ITickingSystem).IsAssignableFrom(type),
                Methods<EventAttribute>(type).Select(x => x.Attribute.Name ?? x.Method.Name).Order().ToArray(),
                Methods<TimerAttribute>(type)
                    .Select(x => new TimerDescription(x.Method.Name, x.Attribute.Interval))
                    .OrderBy(x => x.Method)
                    .ToArray()))
            .OrderBy(x => x.FullName)
            .ToArray();
    }

    public static IEnumerable<string> GetEventNames(ISystemRegistry systemRegistry)
    {
        return systemRegistry.GetSystemTypes().ToArray()
            .SelectMany(Methods<EventAttribute>)
            .Select(x => x.Attribute.Name ?? x.Method.Name);
    }

    private static IEnumerable<(MethodInfo Method, T Attribute)> Methods<T>(Type type) where T : Attribute
    {
        return type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .SelectMany(method => method.GetCustomAttributes<T>().Select(attribute => (method, attribute)));
    }
}
