# SampSharp Inspector

A web page which shows what is going on inside a running [SampSharp](https://github.com/ikkentim/SampSharp) game mode on
open.mp: its entities, components, systems and events. It is meant for debugging.

| Package | Contents |
|---|---|
| `SampSharp.OpenMp.Extensions.Inspector` | The inspector |

```cs
public void Initialize(IStartupContext context)
{
    context.UseEntities()
        .UseInspector();
}
```

Start the server and open http://localhost:5075/.

## Pages

| Page | Shows |
|---|---|
| Overview | Number of entities, components and players, tick rate, memory, and the most used components |
| Entities | The entity tree, search by component, property or value, and the values of every component |
| Components | Every component type and how often it is used |
| Systems | The systems of the game mode with their events and timers |
| Events | The last events with their arguments |

The page refreshes every second and highlights values which changed. `/` focuses the filter and `P` pauses.

## Options

```cs
context.UseEntities()
    .UseInspector(options =>
    {
        options.Port = 5075;
        options.AllowModifications = true;
        options.EventLogCapacity = 500;
        options.IgnoredEvents.Add("OnPlayerKeyStateChange");
    });
```

| Option | Default | |
|---|---|---|
| `Port` | 5075 | Port on localhost |
| `AllowOutsideDevelopment` | `false` | Also run when `sampsharp.environment` is not `Development` |
| `AllowModifications` | `false` | Allow changing property values and destroying entities from the page |
| `EventLogCapacity` | 500 | Number of events which are kept, 0 disables the log |
| `IgnoredEvents` | frequent update events | Events which are not logged |

## Security

The inspector shows everything the game mode holds, including private fields of its components, to anyone who can open
it. It therefore:

- only listens on localhost and refuses requests for another host name;
- only starts in the `Development` environment, which `dotnet run` sets;
- is read-only unless `AllowModifications` is set.

To reach the inspector of a remote server, use an SSH tunnel: `ssh -L 5075:localhost:5075 user@server`.

To keep it out of a release build, reference the package only in Debug and put the call behind `#if DEBUG`:

```xml
<PackageReference Include="SampSharp.OpenMp.Extensions.Inspector" Version="1.0.0-prerelease1" Condition="'$(Configuration)' == 'Debug'" />
```

## Limitations

- Values are read on the main thread. The overview, the component list and a search visit every entity, which can cause
  a hitch on a full server while their page is open.
- Property getters of your components run when the page shows them, including their side effects.
- The event log has the events of SampSharp and those handled by a system. A custom event without a handler is missing.
- At most 200 search results, 20 items of a collection and 200 characters of a value are shown.
- A player, or an entity with a player below it, cannot be destroyed from the page.

## Test mode

```
dotnet run --project test/TestMode.Inspector
```

It allows modifications. Add `-p:OpenMpPort=7778` when the port of the server is taken.

## Building

.NET SDK 10 or later. `build.cmd` (Windows) and `build.sh` (Linux) take `build`, `test`, `publish` and `clean`.

## Releasing

Pushing a tag such as `1.0.0` publishes the package to NuGet with Trusted Publishing and drafts a GitHub release. Add
changes to `CHANGELOG.md`.
