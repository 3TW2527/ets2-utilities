# ETS2 Utilities

A Windows app for Euro Truck Simulator 2 (1.62) that adds a few things to truck and coach profiles:
mods built from the game's own files, live displays and driving alerts through a small plugin, and a few
tools for your saves.

The app has one page per feature, grouped in a list on the left. A dot before each shows whether it's on
(green), off (hollow), or on but waiting for the plugin to be installed or updated (amber). Each page
opens with one line on what it's for and what it needs (a mod, the plugin, the app open while driving...);
the details are behind the ⓘ beside a heading or setting. The app opens on the page it showed last.

## What's in it

| Group | Page | What it does | Needs |
| --- | --- | --- | --- |
| Overview | Start here | Three steps to get going and where you stand on each; every mod and plugin the app makes, and the optional copies of your mods, each with its state; rebuild, plugin install, updates | |
| | Game & profiles | Where the game, mods and profiles are | |
| [Game mods](docs/game-mods.md) | No damage | No damage or wear (trucks, coaches, trailers, cargo) | Mod |
| | Bigger earnings | Bigger truck job pay and XP (x1 to x50) | Mod |
| | Coach passengers | How much g-force passengers take, and what lowers their satisfaction | Mod |
| | Speed limiter | The speed the game's speed limiter holds, for trucks and coaches, in km/h or mph | Mod |
| | HUD | Moves the route advisor map | Mod |
| [While you drive](docs/while-you-drive.md) | [Destination display](docs/destination-display.md) | Your own text or pictures on the coaches' destination displays, and LED signs in real sign sizes drawn live | Mod, plugin for the LED signs |
| | Speed overlay | Speed in km/h and mph, the road's limit and your speed limiter's | Plugin |
| | Driving alerts | Alerts in two styles: GreenRoad style (cards and a traffic light for harsh driving and speeding) and Openmatics style (icons for high revs, speeding, idling and hard braking) | Plugin |
| | Driving view | A page to leave on another screen: the traffic light, speed, the job and its schedule, events and score | Plugin |
| | [Trip summary](docs/trips-and-jobs.md) | Every harsh event of a trip or job, with a safety score; a summary of every coach and truck job, kept automatically | Plugin |
| [Your mods](docs/your-mods.md) | Livery pack | Many livery mods (local or Steam Workshop) packed into one optional mod | |
| | Make optional | An optional copy of a mod that isn't optional for Convoy | |
| [Tools](docs/tools.md) | Money & XP | Set or add money, truck XP and coach XP in a save | Game closed |
| | Game information | Fuel prices per country in any currency, and every city's name for the console's `goto` | |
| | Backups | Undo any change the app made | |

Mods are built from the game's own files, read straight out of its `.scs` archives (nothing extracted).
When the game updates, the app rebuilds them on its next start. Every generated mod is marked
`mp_mod_optional`, so you can join [Convoy](docs/convoy.md) sessions that allow optional mods without the
other players having them.

## Install

1. Download `ets2-utilities-v<version>-win-x64.zip` from the Releases page and unzip it anywhere.
2. Keep the `plugin` folder next to `ets2u.exe` (it holds the plugin).
3. Close ETS2, run `ets2u.exe`. Changes to mods apply the next time the game starts; enable each new
   "ETS2 Utilities" mod once in Mod Manager. For the pages under **While you drive**, install the plugin
   from Start here, and play in borderless or windowed mode so the overlays show over the game.

Every change is backed up first (Backups page). Don't use edited saves or the plugin on TruckersMP.

### Updating

The app updates itself. When it starts it looks at the latest release on GitHub (switch this off on Start
here, or press Check for updates there), and a blue bar says when there's a newer one:

- **Update now** downloads the release's zip and checks it against its SHA-256 (GitHub's digest of the
  file, and the one in the release notes; a zip that doesn't match isn't installed). The app then closes,
  its new copy puts the new files over the old ones and starts the app again. Settings, backups and
  summaries stay where they are.
- **What's new** opens the release page; **Later** hides the bar until the app next starts.
- When the new version brings a new plugin, the app replaces the installed one the next time it starts
  with ETS2 closed (with a backup, as every change).
- An app in a folder it can't write to (e.g. under Program Files) opens the release page instead: unzip
  the new version over the old one by hand.

The check asks GitHub only for the latest release's details, with no information about you or the game.

## More

- [Game mods](docs/game-mods.md): no damage, earnings, coach g-forces, speed limiter, HUD
- [While you drive](docs/while-you-drive.md): the plugin, speed overlay, driving alerts (GreenRoad and Openmatics style), Driving view
- [Destination display](docs/destination-display.md): the game's display and the LED signs, and the local API
- [Trips and jobs](docs/trips-and-jobs.md): trip and job summaries, the events list, the safety score
- [Your mods](docs/your-mods.md): livery pack, Workshop items without subscribing, optional copies
- [Tools](docs/tools.md): money and XP, game information, backups
- [Convoy](docs/convoy.md): playing with others, and what each feature does there
- [Development](docs/development.md): building, the plugin, where files go, technical notes

## Names and trademarks

GreenRoad and Openmatics are trademarks of their owners, named here only to say which in-cab driver
feedback units the Driving alerts imitate. ETS2 Utilities isn't made by, connected with or endorsed by
either, and uses none of their logos or artwork: its lamps and icons are its own drawings.
Euro Truck Simulator 2 and its game files belong to SCS Software; this project ships none of them.

## Licence

GPL-3.0; see [LICENSE](LICENSE). The plugin is built against SCS Software's telemetry SDK (MIT), which is
not included here. DepotDownloader (GPL-2.0, SteamRE) is not included either: it's run as a separate
program, downloaded from its own GitHub release when needed.
