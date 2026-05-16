# SimHub Tasmota Plugin

![Tasmota REST plugin running in SimHub](docs/images/tasmota-rest-plugin.png)

Minimal SimHub plugin for driving local REST endpoints from SimHub telemetry.

This started as a small Tasmota-focused tool to toggle or sync a smart plug from a SimHub value such as `EngineIgnitionOn`. The core is a little more general than that now: it can target local REST-style endpoints too, as long as the action can be expressed as an HTTP `GET` request. The implementation is still intentionally small so it fits the current rig needs without turning into a generic automation platform too early.

## Current Scope

- SimHub 9.11.13 plugin built against the bundled SimHub SDK.
- Device list with base URL, timeout, optional auth, and default headers.
- Rule list mapping one normalized SimHub telemetry value to HTTP `GET` requests.
- True/false request mapping for state sync scenarios.
- Background HTTP dispatcher so requests do not run on SimHub's data update path.
- Request coalescing: while a request is in flight, only the latest pending state is kept.
- xUnit tests covering rule evaluation and local HTTP integration behavior.

## Requirements

- SimHub 9.11.13
- .NET Framework 4.8 runtime and targeting pack
- Visual Studio/MSBuild capable of building .NET Framework WPF projects
- `SIMHUB_INSTALL_PATH` pointing to the SimHub install directory

On the development machine used for this project, the expected SimHub path is:

```text
C:\Program Files (x86)\SimHub\
```

## Build and Deploy

Close SimHub before redeploying the plugin, then run:

```powershell
.\redeploy.cmd
```

For a release build:

```powershell
.\redeploy.cmd -Configuration Release
```

Restart SimHub after deployment. The plugin appears as `Tasmota REST`.

## Example Rule

Device base URL:

```text
http://tasmota.local
```

Rule:

- Source: `EngineIgnitionOn`
- Condition: `Equals`
- Value: `1`
- True request: `GET /cm?cmnd=Power1%20On`
- False request: `GET /cm?cmnd=Power1%20Off`

## Tests

Run the automated tests with:

```powershell
dotnet test .\tests\User.SimHubTasmotaPlugin.Tests\User.SimHubTasmotaPlugin.Tests.csproj --configuration Debug
```

The tests use a local HTTP server and do not require a physical Tasmota device.

## Notes

This is a pragmatic first version. It uses normalized SimHub telemetry fields only and avoids undocumented SimHub internals. Broader formula support, richer request presets, and more advanced UI workflows can be added later if the real use case grows into them.
