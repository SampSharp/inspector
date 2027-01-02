namespace SampSharp.Entities.Extensions.Inspector;

internal sealed record EntityNode(int Handle, string Label, string[] Components, int ChildCount);

internal sealed record EntityList(EntityNode[] Items, int Total);

internal sealed record EntityReference(int Handle, string Label);

internal sealed record EntityDetails(
    int Handle,
    string Label,
    EntityReference[] Path,
    ComponentDetails[] Components,
    HistoryEntry[] History);

/// <param name="Time">When it happened.</param>
/// <param name="Component">The name of the type of the component.</param>
/// <param name="Added">Whether the component was added, as opposed to destroyed.</param>
internal sealed record HistoryEntry(DateTimeOffset Time, string Component, bool Added);

internal sealed record EventTiming(
    string Name,
    long Count,
    double TotalMilliseconds,
    double AverageMilliseconds,
    double LongestMilliseconds);

internal sealed record ComponentDetails(string Type, string FullType, MemberValue[] Members);

/// <param name="Name">The name of the property or field.</param>
/// <param name="Type">The name of the type of the property or field.</param>
/// <param name="Value">The formatted value.</param>
/// <param name="Link">The handle of the entity the value refers to.</param>
/// <param name="Error">Whether reading the value threw an exception.</param>
/// <param name="Editable">Whether the value can be changed.</param>
/// <param name="Options">The values to choose from, when there is a fixed set.</param>
internal sealed record MemberValue(
    string Name,
    string Type,
    string Value,
    int? Link = null,
    bool Error = false,
    bool Editable = false,
    string[]? Options = null);

internal sealed record SearchResult(int Handle, string Label, string? Match);

internal sealed record ComponentType(string Name, string FullName, int Count);

internal sealed record Overview(
    int Entities,
    int RootEntities,
    int Components,
    int Players,
    ComponentType[] TopComponents,
    double TicksPerSecond,
    double LongestTickMilliseconds,
    double UptimeSeconds,
    double ManagedMemoryMegabytes,
    int[] GarbageCollections,
    string Runtime,
    string Environment,
    string GameMode,
    bool AllowModifications);

internal sealed record SystemInfo(string Name, string FullName, bool Ticking, string[] Events, TimerDescription[] Timers);

internal sealed record TimerDescription(string Method, double Interval);

internal sealed record EventArgumentValue(string Value, int? Link);

internal sealed record EventEntry(long Sequence, DateTimeOffset Time, string Name, EventArgumentValue[] Arguments);

internal sealed record SetValueRequest(string Component, int Index, string Member, string Value);
