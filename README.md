# Platform SDK Cs

[![CI](https://github.com/qualithm/platform-sdk-cs/actions/workflows/ci.yaml/badge.svg)](https://github.com/qualithm/platform-sdk-cs/actions/workflows/ci.yaml)
[![codecov](https://codecov.io/gh/qualithm/platform-sdk-cs/graph/badge.svg)](https://codecov.io/gh/qualithm/platform-sdk-cs)
[![NuGet](https://img.shields.io/nuget/v/Qualithm.Platform)](https://www.nuget.org/packages/Qualithm.Platform)

C# client for the Qualithm Platform API, generated from its OpenAPI spec. Every operation and type
comes from the spec the API serves, so the client changes when the API does.

<!-- hub:about:start -->

[Qualithm](https://qualithm.com) connects what you build, secures it and keeps it running, from
prototype to production. To build with it, start from the [docs](https://docs.qualithm.com).

<!-- hub:about:end -->

<!-- hub:claims:start -->

<!-- hub:claims:end -->

## Features

- **Every management operation** — one typed `async` method per operation, grouped by resource
  (`DevicesApi`, `AutomationsApi`, …), with the spec's names
- **One error type** — every failure is a `PlatformException` carrying the API's stable `Code`
- **Live events** — the event streams as typed `IAsyncEnumerable` records
- **Configured from the environment** — `QUALITHM_API_TOKEN` and `QUALITHM_API_URL`
- **`net10.0`** — one class library on the current .NET LTS

## Installation

```bash
dotnet add package Qualithm.Platform
```

## Quick Start

Create an API token in the Qualithm app, on the team page under **API tokens**, then:

```csharp
using Qualithm.Platform;
using Qualithm.Platform.Api;

using var platform = new PlatformClient(token: "<your-api-token>");

// An API token belongs to one team, so its team list has exactly that team.
var teams = await platform.Api<TeamsApi>().ListTeamsAsync();
var teamId = teams.Data.Items[0].Id;

var page = await platform.Api<DevicesApi>().ListDevicesAsync(teamId);

foreach (var device in page.Data.Items)
{
    Console.WriteLine(device.Name);
}
```

## Usage

### Configure the client

`PlatformClient` reads `QUALITHM_API_TOKEN` and `QUALITHM_API_URL` when you don't pass `token` or
`baseUrl`. The base URL defaults to the production API, `https://api.qualithm.com`. Create one
client and keep it for the life of your app: it owns the HTTP connection pool.

```csharp
using var platform = new PlatformClient(baseUrl: "https://api.qualithm.com");
```

### Call an operation

Each generated `…Api` class in `Qualithm.Platform.Api` is one resource group. `platform.Api<T>()`
returns it bound to your client, created once. Method names match the spec's `operationId`s. Every
response is the API's envelope, so the result is in `Data`. Operations on a team's resources take
its `teamId`:

```csharp
var automations = await platform.Api<AutomationsApi>().ListAutomationsAsync(teamId, limit: 50);
```

### Page through a list

A list returns `Items` and a `NextCursor`. Pass the cursor back to read the next page. A `null`
cursor means you have every item:

```csharp
var automations = new List<Qualithm.Platform.Model.Automation>();
string? cursor = null;
do
{
    var page = await platform.Api<AutomationsApi>().ListAutomationsAsync(teamId, limit: 50, cursor: cursor);
    automations.AddRange(page.Data.Items);
    cursor = page.Data.NextCursor;
} while (cursor is not null);
```

### Read the event stream

The team's live events arrive as Server-Sent Events, so read them with
`platform.StreamEventsAsync`, not the generated `EventsApi.StreamEventsAsync`. Each event is a
`TeamEvent` that wraps its generated model. Leaving the loop, or cancelling the token, closes the
stream:

```csharp
await foreach (var e in platform.StreamEventsAsync(teamId, cancellationToken))
{
    switch (e)
    {
        case TeamEvent.DeviceState state:
            Console.WriteLine($"{state.Data.DeviceId} online: {state.Data.Online}");
            break;
        case TeamEvent.AutomationRun run:
            Console.WriteLine($"{run.Data.AutomationId}: {run.Data.Status}");
            break;
    }
}
```

The stream doesn't reconnect. It ends after `sse:close`: open a new one, unless an `sse:error` came
first, whose `Code` says why. It throws a `PlatformException` when the connection drops or ends
before `sse:close`, so reconnect then too, and when the headers or the next data take longer than 45
seconds; the server sends a heartbeat well within that. A shared dashboard's stream reads the same
way, with its share link's token instead of the API token:
`platform.StreamSharedDashboardEventsAsync(shareToken)`.

### Error Handling

Every error response and failed request throws `PlatformException`. Branch on `Code`, never on
`Message`. A code this version doesn't know yet reads as `PlatformErrorCode.Unknown`. A request that
got no response has `Status` `0`:

```csharp
try
{
    await platform.Api<DevicesApi>().GetDeviceAsync(teamId, deviceId);
}
catch (PlatformException e) when (e.Code == PlatformErrorCode.NotFound)
{
    // the device doesn't exist, or isn't in this team
}
```

## API Reference

The operations and types are generated from the platform's OpenAPI spec, committed as
[`openapi.json`](openapi.json). Every public type carries `///` XML doc comments, which ship in the
package for the editor. CI builds the reference with docfx on every pull request into `main`:

```bash
dotnet tool restore
dotnet docfx docs/docfx.json --serve
```

## Examples

See [`examples/`](examples/README.md):

| Example                              | Description                                                            |
| ------------------------------------ | ---------------------------------------------------------------------- |
| [ListDevices](examples/ListDevices/) | List the devices in the token's team, and report a `PlatformException` |

```bash
QUALITHM_API_TOKEN=<your-api-token> dotnet run --project examples/ListDevices
```

## Development

Everything builds and tests on macOS, Linux or Windows with the .NET SDK `global.json` pins.
Regenerating the client needs [Docker](https://www.docker.com/).

```bash
git config core.hooksPath .githooks   # run the checks before each commit
dotnet restore --locked-mode
dotnet format                         # fix formatting
dotnet test
dotnet pack -c Release                # the .nupkg and .snupkg, in bin/Release
```

`.claude/rules/checks.md` lists the commands CI runs, and `.githooks/pre-commit` runs them.

### Regenerating

`src/Qualithm.Platform/Generated/` comes from `openapi.json` and the generator pinned in
`scripts/generate`. Never edit it by hand: CI regenerates it and fails on any difference. The
platform opens a pull request here with the new spec and the regenerated code whenever its API
changes. To regenerate by hand:

```bash
scripts/generate
```

The hand-written layer is `PlatformClient.cs`, `PlatformException.cs` and the event stream reader.
The generated code sits outside the repo's checks, which hold only the hand-written layer:

- **Format and analyzers:** `scripts/generate` starts every generated file with
  `// <auto-generated/>`, which `dotnet format` and the .NET analyzers skip, and keeps the
  generator's nullable setting (`#nullable enable annotations`). `.editorconfig` silences the one
  compiler warning the generated code trips (`CS8073`), for `Generated/` only.
- **Template overrides:** `openapi-generator.yaml` points the generator at `templates/`, which
  holds copies of the generator's own templates, each with a small change:
  - `modelGeneric.mustache`: an optional value-type property (`DateTime`, `long`, `bool` and the
    like) is nullable, so a field the response leaves out reads as `null`, not as the type's
    default (such as `0001-01-01`); and an optional field left unset is left out of a request body,
    so the server keeps its current value or default instead of receiving `false` or `0`.
  - `modelEnum.mustache` and `modelInnerEnum.mustache`: a string enum reads through
    `UnknownEnumConverter`, so a value the platform added after this SDK was generated reads as the
    enum's `UnknownDefaultOpenApi` member instead of failing the call. Sending
    `UnknownDefaultOpenApi` back in a request writes `"unknown_default_open_api"`, which the server
    rejects, so set a known value before sending.

  Bumping the generator means re-taking each template from the new version and reapplying its
  change.
- **Coverage:** the test project passes `--coverlet-exclude-by-file "**/Generated/**/*.cs"` through
  `TestingPlatformCommandLineArguments`, so the 80% line gate measures the hand-written layer.

## Minimum Supported .NET Version

.NET 10 (SDK pinned in `global.json`).

## Support

<!-- hub:support:start -->

For help, email [support@qualithm.com](mailto:support@qualithm.com). Report a vulnerability
privately, with
[the report form](https://github.com/qualithm/platform-sdk-cs/security/advisories/new).

<!-- hub:support:end -->

## License

Apache-2.0

<!-- hub:licence:start -->

The licence covers this SDK's code. Using Qualithm itself is covered by the
[Terms of Service](https://qualithm.com/legal/terms) and the
[Privacy Policy](https://qualithm.com/legal/privacy).

<!-- hub:licence:end -->
