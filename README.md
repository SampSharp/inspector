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
| Systems | The systems of the game mode with their events and timers, and the time spent on each event |
| Events | The last events with their arguments, including components which were added or destroyed |
| Watches | The values which are watched, with a graph for numbers |
| MCP | How to connect an AI assistant, and the tools it gets |

The page highlights values which changed. New events and added or destroyed components show up right away, as the server
announces them with server-sent events; values are read every second. The page of an entity has a timeline of the components which were added to and destroyed on it, and
◉ next to a value watches it: the page then keeps reading it, also while another page is open. `/` focuses the filter and `P` pauses.

## MCP

The inspector is also a [Model Context Protocol](https://modelcontextprotocol.io/) server, so an AI assistant can look
into the running game mode. Add it to your client as a Streamable HTTP server with the URL
`http://localhost:5075/mcp`. Many clients take a configuration like this one; the names of the file and its keys differ
per client.

```json
{
  "mcpServers": {
    "sampsharp": {
      "type": "http",
      "url": "http://localhost:5075/mcp"
    }
  }
}
```

It has tools to read the overview, entities, component types, systems and events, and to search entities. With
`AllowModifications` set, a client which sends the `X-Inspector` header can also change values and destroy entities:

```json
"headers": { "X-Inspector": "1" }
```

The MCP page of the inspector shows these with the port of your server, and lists the tools.

Player names, chat messages and other values which players write reach the assistant. Keep this in mind before allowing
it to change things on a server others play on.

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
- refuses MCP requests from a web page of another origin;
- only starts in the `Development` environment, which `dotnet run` sets;
- is read-only unless `AllowModifications` is set.

To reach the inspector of a remote server, use an SSH tunnel: `ssh -L 5075:localhost:5075 user@server`.

To keep it out of a release build, reference the package only in Debug and put the call behind `#if DEBUG`:

```xml
<PackageReference Include="SampSharp.OpenMp.Extensions.Inspector" Version="1.0.0-prerelease1" Condition="'$(Configuration)' == 'Debug'" />
```

## Limitations

- The event log keeps component events apart from the others, each up to `EventLogCapacity`. Components added before the
  inspector started are not in it.
- Only events with a handler are timed, without the asynchronous part of a handler and including events which a handler
  raises itself. Timers are not timed.
- Watches read a value once a second, so shorter changes are missed, and are forgotten when the page is reloaded.
- A timeline keeps the last 50 changes of an entity since the inspector started.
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

Pushing a tag such as `1.0.0` publishes the package to NuGet with Trusted Publishing and drafts a GitHub release.
