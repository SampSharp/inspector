using System.Reflection;

namespace SampSharp.Entities.Extensions.Inspector;

/// <summary>
/// Copies entities into plain objects. Must be used on the main thread.
/// </summary>
internal sealed class EntityReader(IEntityManager entityManager, EntityHistory? history = null)
{
    public const int PageSize = 200;

    // EntityId does not expose its value, so the page refers to entities by a number of its own.
    private readonly Dictionary<EntityId, int> _handles = [];
    private readonly Dictionary<int, EntityId> _entities = [];
    private int _lastHandle;
    private int _pruneAt = 1024;

    /// <summary>
    /// Gets the children of an entity, or the root entities when <paramref name="parent" /> is null.
    /// </summary>
    public EntityList? ReadChildren(int? parent, int limit = PageSize)
    {
        EntityId[] children;

        if (parent is null)
        {
            children = entityManager.GetRootEntities();
        }
        else if (TryGetEntity(parent.Value, out var entity))
        {
            children = entityManager.GetChildren(entity);
        }
        else
        {
            return null;
        }

        var items = children
            .Select(x => (Handle: GetHandle(x), Entity: x))
            .OrderBy(x => x.Handle)
            .Take(limit)
            .Select(x =>
            {
                var components = entityManager.GetComponents<Component>(x.Entity);
                return new EntityNode(x.Handle, GetLabel(components), components.Select(c => c.GetType().Name).ToArray(),
                    entityManager.GetChildren(x.Entity).Length);
            })
            .ToArray();

        return new EntityList(items, children.Length);
    }

    public EntityDetails? ReadEntity(int handle)
    {
        if (!TryGetEntity(handle, out var entity))
        {
            return null;
        }

        var path = new List<EntityReference>();

        for (var parent = entityManager.GetParent(entity); !parent.IsEmpty; parent = entityManager.GetParent(parent))
        {
            path.Insert(0, Reference(parent));
        }

        var components = entityManager.GetComponents<Component>(entity);

        return new EntityDetails(handle, GetLabel(components), path.ToArray(), components
            .Select(x => new ComponentDetails(x.GetType().Name, x.GetType().FullName!, ReadMembers(x).ToArray()))
            .ToArray(), history?.Read(entity) ?? []);
    }

    /// <summary>
    /// Finds entities which have a component of the type <paramref name="type" /> and of which a component type,
    /// property name or value contains <paramref name="query" />.
    /// </summary>
    public SearchResult[] Search(string query, string? type = null)
    {
        var results = new List<SearchResult>();

        foreach (var (entity, components) in Walk())
        {
            if (type != null && components.All(x => x.GetType().FullName != type))
            {
                continue;
            }

            var match = query.Length == 0 ? null : FindMatch(components, query);

            if (query.Length == 0 || match != null)
            {
                results.Add(new SearchResult(GetHandle(entity), GetLabel(components), match));

                if (results.Count == PageSize)
                {
                    break;
                }
            }
        }

        return results.ToArray();
    }

    /// <summary>
    /// Enumerates all entities, parents before their children.
    /// </summary>
    public IEnumerable<(EntityId Entity, Component[] Components)> Walk()
    {
        var queue = new Queue<EntityId>(entityManager.GetRootEntities());

        while (queue.TryDequeue(out var entity))
        {
            foreach (var child in entityManager.GetChildren(entity))
            {
                queue.Enqueue(child);
            }

            yield return (entity, entityManager.GetComponents<Component>(entity));
        }
    }

    public bool TryGetEntity(int handle, out EntityId entity)
    {
        return _entities.TryGetValue(handle, out entity) && entityManager.Exists(entity);
    }

    /// <summary>
    /// Gets the handle of the entity which the value refers to.
    /// </summary>
    public int? GetLink(object? value)
    {
        return value switch
        {
            EntityId { IsEmpty: false } id when entityManager.Exists(id) => GetHandle(id),
            Component { IsComponentAlive: true } c when entityManager.Exists(c.Entity) => GetHandle(c.Entity),
            _ => null
        };
    }

    public EntityReference Reference(EntityId entity)
    {
        return new EntityReference(GetHandle(entity), GetLabel(entityManager.GetComponents<Component>(entity)));
    }

    private int GetHandle(EntityId entity)
    {
        if (!_handles.TryGetValue(entity, out var handle))
        {
            Prune();

            handle = ++_lastHandle;
            _handles.Add(entity, handle);
            _entities.Add(handle, entity);
        }

        return handle;
    }

    // Forgets destroyed entities once in a while, so the handles do not grow with every entity which ever existed.
    private void Prune()
    {
        if (_handles.Count < _pruneAt)
        {
            return;
        }

        foreach (var (entity, handle) in _handles.ToArray())
        {
            if (!entityManager.Exists(entity))
            {
                _handles.Remove(entity);
                _entities.Remove(handle);
            }
        }

        _pruneAt = Math.Max(1024, _handles.Count * 2);
    }

    private string? FindMatch(Component[] components, string query)
    {
        bool Matches(string value) => value.Contains(query, StringComparison.OrdinalIgnoreCase);

        var type = components.FirstOrDefault(x => Matches(x.GetType().Name));

        return type?.GetType().Name ?? components
            .SelectMany(component => ReadMembers(component)
                .Select(member => $"{component.GetType().Name}.{member.Name} = {member.Value}"))
            .FirstOrDefault(Matches);
    }

    /// <summary>
    /// A label such as <c>Vehicle #3</c>, named after the built-in component when there is one.
    /// </summary>
    private static string GetLabel(Component[] components)
    {
        var main = components.FirstOrDefault(x => IsBuiltIn(x.GetType())) ?? components.FirstOrDefault();

        if (main == null)
        {
            return "(no components)";
        }

        var label = main.GetType().Name;

        if (TryGet(main, "Id") is int id)
        {
            label += $" #{id}";
        }

        if (TryGet(main, "Name") is string { Length: > 0 } name)
        {
            label += $" \"{name}\"";
        }

        return label;
    }

    private static object? TryGet(Component component, string property)
    {
        try
        {
            return component.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance)
                ?.GetValue(component);
        }
        catch (Exception)
        {
            // A label is not worth failing for; the details show the exception.
            return null;
        }
    }

    public static bool IsBuiltIn(Type type)
    {
        return type.Assembly == typeof(Component).Assembly;
    }

    private IEnumerable<MemberValue> ReadMembers(Component component)
    {
        var names = new HashSet<string> { nameof(Component.Entity), nameof(Component.Parent) };

        // From the most derived type to Component, so a hidden member is only listed once.
        for (var type = component.GetType(); type != null && type != typeof(object); type = type.BaseType)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic |
                                       BindingFlags.DeclaredOnly;

            foreach (var property in type.GetProperties(flags))
            {
                if (property.GetMethod is { IsPublic: true } && property.GetIndexParameters().Length == 0 &&
                    IsReadable(property.PropertyType) && names.Add(property.Name))
                {
                    yield return ReadMember(property.Name, property.PropertyType, () => property.GetValue(component),
                        IsEditable(property));
                }
            }

            // Private fields of built-in components are handles; those of the game mode are its state.
            if (IsBuiltIn(type))
            {
                continue;
            }

            foreach (var field in type.GetFields(flags))
            {
                // Compiler generated fields, such as the backing field of a property, have a <name>.
                if (!field.Name.StartsWith('<') && IsReadable(field.FieldType) && names.Add(field.Name))
                {
                    yield return ReadMember(field.Name, field.FieldType, () => field.GetValue(component), false);
                }
            }
        }
    }

    public static bool IsEditable(PropertyInfo property)
    {
        return property.SetMethod is { IsPublic: true } setter &&
               !setter.ReturnParameter.GetRequiredCustomModifiers()
                   .Contains(typeof(System.Runtime.CompilerServices.IsExternalInit)) &&
               ValueFormatter.CanParse(property.PropertyType);
    }

    private static bool IsReadable(Type type)
    {
        return !type.IsPointer && !type.IsByRef && !type.IsByRefLike;
    }

    private MemberValue ReadMember(string name, Type type, Func<object?> read, bool editable)
    {
        var typeName = Nullable.GetUnderlyingType(type) is { } underlying ? underlying.Name + "?" : type.Name;

        try
        {
            var value = read();
            var options = !editable ? null
                : type == typeof(bool) ? ["True", "False"]
                : type.IsEnum && !type.IsDefined(typeof(FlagsAttribute)) ? Enum.GetNames(type)
                : null;

            return new MemberValue(name, typeName, ValueFormatter.Format(value), GetLink(value),
                Editable: editable, Options: options);
        }
        catch (Exception e)
        {
            var actual = e is TargetInvocationException { InnerException: { } inner } ? inner : e;
            return new MemberValue(name, typeName, $"{actual.GetType().Name}: {actual.Message}", Error: true);
        }
    }
}
