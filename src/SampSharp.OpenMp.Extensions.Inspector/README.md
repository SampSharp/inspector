# SampSharp.OpenMp.Extensions.Inspector

A web page on localhost which shows the entities, components, systems and events of a running SampSharp game mode, for
debugging.

```cs
context.UseEntities()
    .UseInspector();
```

Start the server and open http://localhost:5075/. The inspector only runs in the `Development` environment and is
read-only unless `AllowModifications` is set.

AI assistants can use it as a [Model Context Protocol](https://modelcontextprotocol.io/) server on
http://localhost:5075/mcp.

See https://github.com/SampSharp/inspector for the options and limitations.
