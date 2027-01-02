# SampSharp Inspector: guide for AI agents

## Rules

- Never commit or push directly to `main`; work on a feature branch.
- Never create or push tags unprompted.
- Reference SampSharp with `PackageReference` (version in `Directory.Packages.props`), never with `ProjectReference`.

## Structure

- `src/SampSharp.OpenMp.Extensions.Inspector`:
  - `InspectorSystem` starts and stops the inspector with the game mode.
  - `InspectorServer` serves the page, the JSON API and the event stream with `HttpListener`.
  - `McpEndpoint` is the MCP server, written by hand to keep the package free of ASP.NET Core.
  - `ChangeFeed` counts added and destroyed components for the event stream.
  - `EntityHistory` and `EventTimings` keep the timeline of an entity and the time spent on events.
  - `InspectorApi`, `EntityReader`, `SystemReader` and `EventLog` read the game mode.
  - `wwwroot` is the page: plain HTML, CSS and JavaScript without a build step, embedded in the assembly.
- `test/SampSharp.OpenMp.Extensions.Inspector.Tests`: xUnit v3 and Shouldly.
- `test/TestMode.Inspector`: a game mode to try the page with.

## Threading and security

- Entities are only read on the main thread. A request goes there with `OnMainThreadAsync` and is serialised afterwards.
- Return plain records from the main thread, never components.
- Values come from the game mode and players: the page only sets them as text, never as HTML.
- A request which changes something needs `AllowModifications` and the `X-Inspector` header. Never use `GET` for one.
- Keep the loopback and host name checks.

## Code conventions

- `.editorconfig` is authoritative. Namespace `SampSharp.Entities.Extensions.Inspector`.
- Name tests `<subject>_should_<scenario>`.
- `BuiltInEvents` lists the events SampSharp raises; update it with the SampSharp version.

## Building and testing

```
dotnet test SampSharp.Inspector.slnx
```
