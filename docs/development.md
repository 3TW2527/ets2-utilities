# Development

## Requirements

- .NET 8 SDK (`winget install Microsoft.DotNet.SDK.8`)
- For the plugin only: the Visual Studio C++ build tools and SCS's telemetry SDK
  ([scs_sdk_1_16.zip](https://download.eurotrucksimulator2.com/scs_sdk_1_16.zip), MIT) unpacked in `tools/scs_sdk`

## Build and run

```
dotnet test
dotnet run --project src/Ets2u.App
```

One self-contained exe (the publish folder also gets `plugin\ets2u_telemetry.dll`; keep it next to `ets2u.exe`):

```
dotnet publish src/Ets2u.App -c Release -o publish
```

The plugin:

```
plugin\build.cmd        builds plugin\bin\ets2u_telemetry.dll
plugin\test.cmd         builds it and checks it in a fake game host
```

Read-only checks against the real game install and saves on this PC:

```
set ETS2U_LOCAL=1
dotnet test
```

Never commit game files or SCS tools; `.gitignore` excludes them (and anything under `tools/`).

## The plugin's shared memory

The plugin writes one struct to `Local\Ets2uTelemetry`, laid out in `plugin/ets2u_telemetry.cpp` and
`src/Ets2u.Core/Telemetry/Telemetry.cs` (keep the two in step; tests check the offsets). Its version goes up
with every change, and the app ignores a plugin of another version:

| Layout | App | Added |
| --- | --- | --- |
| v5 | 0.12.1 | the game's time scale (`local.scale`) |
| v6 | 0.12.5 | the game's clock |
| v7 | 0.13.0 | 8 KB for a job's attributes |
| v8 | 0.13.1 | the Convoy server's clock, sent every frame |
| v9 | 0.14.1 | the route advisor's distance and time |
| v10 | 0.17.0 | engine rpm, engine on, effective throttle and brake |

Jobs and gameplay events are passed as plain `name=value` text, whatever attributes the game sends: the SDK
doesn't document the bus job's. In 1.62 a bus job lists its stages as arrays (`source_stop.name[i]`,
`destination_stop.name[i]`, planned and actual times, passengers), and ends with `bus_job.completed`
(revenue, XP, `passenger.satisfaction` from 0 to 1, distance); truck jobs end with `job.delivered` or
`job.cancelled`.

## Where things go

| What | Where |
| --- | --- |
| Settings | `%APPDATA%\ets2u\settings.json` |
| Backups (newest 20) | `%LOCALAPPDATA%\ets2u\backups\` |
| Log | `%LOCALAPPDATA%\ets2u\log.txt` |
| Generated mods and optional copies | `Documents\Euro Truck Simulator 2\mod\ets2u_*` |
| Plugin | `<game>\bin\win_x64\plugins\ets2u_telemetry.dll` |
| Saved destination display texts | `%APPDATA%\ets2u\destination_texts.txt` |
| Coach and truck job summaries | `%APPDATA%\ets2u\coach_jobs.json`, `truck_jobs.json` |
| The job in progress | `%APPDATA%\ets2u\coach_job_current.json` |
| Workshop items downloaded by the app | `%LOCALAPPDATA%\ets2u\workshop\<id>\` |
| DepotDownloader (when the app installed it) | `%LOCALAPPDATA%\ets2u\DepotDownloader\` |
| An update being installed (deleted the next time the app starts) | `%LOCALAPPDATA%\ets2u\update\` |
| Mouse driving settings (disabled feature) | `%APPDATA%\ets2u\mouse_drive.ini` |

## Technical notes

- Save decryption and the binary save (BSII) value types follow
  [SII_Decrypt](https://github.com/TheLazyTomcat/SII_Decrypt). Game 1.62 writes BSII version 3, which adds
  types 0x3B-0x3E (IDs and arrays of IDs). Money (s64) and both XP counters (u32) are fixed-size, so a binary
  save is edited by overwriting those bytes. An unknown value type stops the edit with a message instead of
  guessing.
- The archive reader (HashFS v2) follows the format documented by
  [Archive::SCS](https://metacpan.org/pod/Archive::SCS::HashFS2); CityHash64 is Google's algorithm (MIT).
- Coach satisfaction rules live in `def/bus_economy_data.sii`; the coach mod zeroes its penalties only, not
  its rewards, and moves the g-force limits.

## Mouse driving (disabled)

> The UI, the app's calls and the plugin's input device are commented out (search for
> `MOUSE DRIVING DISABLED`; the plugin's part is behind `ETS2U_MOUSE_DRIVING`, plus the two `scs_input_*`
> lines in `plugin\ets2u_telemetry.def`). The Core classes (`MouseDriveConfig`, `MouseDriveControls`) and
> `MouseDriveIndicator` are kept but unused. This describes the feature as it was.

OMSI-style mouse driving, toggled in the game with F8 (or Insert, or the middle mouse button). The maths
follows [openOMSI](https://github.com/openOMSI-org/openOMSI)'s port of Omsi.exe:

- The window's width is full left to full right lock at walking pace. Above 10 km/h the steering is divided
  by the speed in tens of km/h. The wheel eases to the mouse over the first second, then follows within ~60 ms.
- From the middle of the window up is the throttle, down is the brake (with a 5% dead zone).
- Hold the right mouse button to look round: the wheel and pedals stay put.
- ETS2 keeps the mouse from other programs while it has the focus, so the plugin reads it from inside the
  game, as a second (non-exclusive) DirectInput mouse.

Applying it changed the camera's two mouse lines in each profile's `controls.sii` (backed up, put back when
turned off): `camlr` and `camud` take the mouse's movement times `(1 - semantical.camlr?0)` /
`(1 - semantical.camud?0)`, which the plugin sets to 1 while the mouse steers. Steering goes through the
game's `semantical.steering`, `aforward` and `abackward` inputs. While on, the plugin wrote
`%LOCALAPPDATA%\ets2u\mouse_trace.csv`.
