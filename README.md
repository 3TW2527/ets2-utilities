# ETS2 Utilities

A Windows app for Euro Truck Simulator 2 (1.62) that switches a few things on and off for truck and coach profiles:

The app has one page per mod or feature, grouped in a list on the left. A dot before each shows whether
it's on (green), off (hollow), or on but waiting for the plugin to be installed or updated (amber). Each
page opens with one line on what it's for and what it needs (a mod, the plugin, the game closed...); the
details are behind the small ⓘ beside a heading or setting: hover it to read them. The app opens on the
page it showed last.

| Page | What it does | How |
| --- | --- | --- |
| **Overview** · Start here | The three steps (pick a feature, apply it, switch it on in the game) with where you stand on each: how many features are on, whether the game is closed, whether the plugin is installed and every mod enabled in Mod Manager; then every mod and plugin the app makes, its file and state; rebuild all mods, (re)install or remove the plugin; the app's version, and updating it from GitHub | |
| **Overview** · Game & profiles | Where the game, mods and profiles are | |
| **Mods** · No damage | No damage or wear (trucks, coaches, trailers, cargo) | Generated mod `ets2u_nodamage_<tag>.scs` |
| **Mods** · Bigger earnings | Bigger truck job pay and XP (x1 to x50) | Generated mod `ets2u_economy_<tag>.scs` |
| **Mods** · Coach passengers | How much g-force passengers take (a normal and a harsh limit for each of cornering, bumps, and accelerating and braking, and the job-failure limit, with presets); choose what lowers satisfaction; board at 100% | Generated mod `ets2u_coach_<tag>.scs` |
| **Mods** · HUD | Route advisor map position (trucks and coaches) | Generated mod `ets2u_ui_<tag>.scs` ("ETS2 Utilities: HUD") |
| **Mods** · Speed limiter | The speed the game's speed limiter holds, for trucks and coaches separately: common limits in km/h (80 to 130) and mph (50 to 75), or your own number in either | Generated mod `ets2u_limiter_<tag>.scs` |
| **Mods** · Destination display | Your own text or pictures on the coaches' destination displays: the game's own (a static display, and during trips the game's text or yours with a route number) and LED signs in real sign sizes (128 × 32, 144 × 19, 160 × 24) as coach upgrades, drawn live through the plugin: the destination, your text, two rows with the next stop, override pictures, a local API | Generated folder mod `ets2u_busdisplay_<tag>` (+ telemetry plugin for the LED signs) |
| **Mods** · Livery pack | Packs many livery mods (local files or folders, and Steam Workshop items, added by link without subscribing) into one optional mod; rebuilt on start when a source mod changes | Generated mod `ets2u_liveries_<tag>.scs` |
| **Mods** · Make optional | An optional copy of any mod that isn't optional for Convoy (e.g. an engine or tire mod from the Workshop): its files as they are, with `mp_mod_optional: true` added to the manifest; rebuilt on start when the original changes | Copy `ets2u_opt_<id>_<tag>.scs` |
| **With the plugin** · Driving view | A page to leave open on another screen while you drive, in big figures: the traffic light and its points, speed and limit, the job (route, stop n of m, and its schedule on the game's clock: start, next stop and when it's due there, end, and the ETA when the next stop is the last one), a table of the job's or trip's events (a column per kind, a row each for yellow and red), and a table of its safety score, driving time, distance, top speed and latest event; **F5** clears the view's counts and the traffic light without touching the job's own summary; it scales with the window | Telemetry plugin |
| **With the plugin** · Speed overlay | Speed in km/h and mph together | Telemetry plugin `ets2u_telemetry.dll` + on-screen overlay |
| **With the plugin** · Driving alerts | GreenRoad-style alerts: yellow or red cards for harsh acceleration, braking and cornering, red for speeding (limit + 10% + 2 km/h); separate switches and thresholds for coaches and trucks; defaults 0.35 / 0.7 g (yellow / red) for coaches and 0.4 / 0.8 g for trucks, in every direction; each vehicle can instead use the coach mod's g-force limits (yellow = normal, red = harsh) or its own numbers, and the defaults or coach mod can be relaxed 10% or 20%, separately for coaches and trucks; a floating live g-force meter shows now and peak in each direction; shown as the cards, a traffic light (green, yellow and red lamps in a row, green on the left, flashing on an event (or lit steady, or not shown; flash speed and how long after the event are yours to set) and steady for the events of the last 60 in-game minutes of driving, or 30 or 120, at a Realistic, Normal or Relaxed strictness), both or neither | Telemetry plugin + on-screen overlay |
| **With the plugin** · Driver panel | The Openmatics panel from the OMSI Volvo/Wright buses: four icons that light red for high revs, speeding, idling too long and hard braking, with a beep; the original's rules (2000 rpm with 80% throttle, 71 km/h, 10 minutes, 70% brake), each changeable, plus speeding from the road's limit and idling only while standing still; separate switches for coaches and trucks | Telemetry plugin (0.17.0 or later) + on-screen overlay |
| **With the plugin** · Trip summary | GreenRoad-style trip summary: press Start capturing and Stop capturing in the app; every harsh acceleration, braking, cornering and speeding event (speeding only while its alerts are on) is listed with its time on the game's clock and the real one, a yellow or red icon and how it happened (e.g. "Braking to a stop", "Accelerating while exiting a turn"), with details on click, sorted by time, type, level or duration, and each can be removed; driving time in game time (with the real one beside it) and distance in game terms, top speed, counts per category and a safety score (events per 10 hours of game time, red counting double, a trip under an hour counting as an hour; green under 20, yellow under 40); copy as text; also a summary of every coach job and every truck job, kept automatically from when you take the job to when it's delivered or cancelled, whether the alerts are on or off (last 200 of each, in separate logs) | Telemetry plugin, uses the Driving alerts thresholds |
| **Tools** · Money & XP | Set or add money, truck XP and coach XP | Edits the save in place: binary (the game's default) or text |
| **Tools** · Game information | Fuel price per country, in any currency the game's options offer (at the game's own rates), and every city of the installed game with its name ready to copy for the console's `goto` | Read from `def.scs` (currencies from `def/economy_data.sii`), the installed `dlc_*.scs` and `locale.scs` |
| **Tools** · Backups | Undo any change the app made (except the livery pack and optional copies, which are rebuilt from their sources) | Copies taken before every write |

Mods are built from the game's own files, read straight out of its `.scs` archives (a few milliseconds,
nothing extracted). When the game updates, the app rebuilds them on its next start. Every generated mod
is marked `mp_mod_optional`, so you can join Convoy sessions that allow optional mods without the other
players having them.

## Coach g-forces

The game decides when coach passengers complain in `def/bus_economy_data.sii`, in m/s² per direction
(x across the coach, y up, z along it): a normal limit (6 m/s², 0.61 g, in every direction), a harsh one
(only along the coach, 11 m/s², 1.12 g) and a job-failure limit (along the coach, 22 m/s²). The Workshop's
"Realistic Coach G-Force" mod raises the two limits to 13 m/s². This app's version lets you set each
direction and tier on its own, in g, with Stock / Forgiving / Relaxed starting points, and keeps every
penalty and reward (only where they start moves). Every direction gets a harsh limit: the game has one for
braking only, so a corner taken far too fast costs no more than a slightly brisk one. The Stock starting
point keeps the game's numbers and uses its braking harsh limit (1.12 g) in every direction.

The driving alerts can follow these limits, for coaches, trucks or both (an option on the Driving alerts
page): yellow at the normal limit, red at the harsh one (accelerating and braking use the limit along the
coach, cornering the one across it), as they are or 10% / 20% looser. Until the coach mod changes the limits, that uses the Stock ones.

The plugin works out cornering g itself: the SDK's `truck.local.acceleration.linear` is how the velocity seen
from the truck changes, which stays near zero through a steady corner, so the plugin adds the turning part
(angular velocity x velocity, i.e. speed x yaw rate), as an accelerometer in the cab would feel it. It's part of the Coach comfort mod, because both change the same
file; turn off other mods that change `bus_economy_data.sii`, or only one of them wins.

## Job summaries

With **Keep a summary of every coach job** and **and every truck job** on (Trip summary page, both on by
default), the app keeps a trip
summary for each job without any buttons: the same events, totals and score as a captured trip, plus how
the job ended (delivered, with revenue and XP, or cancelled, with the penalty) and a line about the job (pay,
planned distance, passengers). Pick a job under **Show**; **Copy summary** and **Forget this job** work on it.

- The plugin passes on the game's `job` and `bus_job` configurations and its gameplay events as plain
  `name=value` text. The SCS SDK doesn't document the bus job's attributes, so the app keeps whatever the
  game sends (in `coach_jobs.json`), but shows only the few that matter to a player. In 1.62 a bus job lists its stages as arrays
  (`source_stop.name[i]`, `destination_stop.name[i]`, planned and actual times, passengers), and ends with
  `bus_job.completed` (revenue, XP, `passenger.satisfaction` from 0 to 1, distance); truck jobs end with
  `job.delivered` or `job.cancelled`. The route runs from the first stage's start to the last one's end.
  Before 0.13.0 the plugin passed a job in 1 KB, which a job of three or more stages overran, so its last
  stages were lost and the route ended at the last one that arrived; those jobs now say so, e.g.
  "Barcelona → Clermont (+1 stop not recorded)". The plugin now has 8 KB for it: reinstall it after updating.
- The game's clock is the one the game shows. In a Convoy session that's the server's clock, which the
  game sends apart from its own (`multiplayer.time.offset` on top of `game.time`); before 0.13.1 the plugin
  read only its own, so in a convoy events were dated by a clock that could be hours off, and stopped while
  you were on the desktop. The plugin now sends both every frame, so the time is right again on the first
  frame after a pause, a load or joining a convoy (while paused the game sends nothing, so it shows the
  last time it sent). A job's due time stays on the game's own clock, which is the one its times are on.
  Plugin layout v8: reinstall it after updating.
- When a coach job starts, the app says so and the Trip summary page switches to it, unless you're
  capturing a trip by hand.
- A job starts when its configuration appears and ends when it clears (or the next job starts after a
  delivered or cancelled event). Bus jobs are kept, and any job driven only in a coach; truck jobs aren't.
  A job that was never driven (a profile loaded and left) isn't kept.
- A job outlives the game and the app being closed. The app saves the job in progress to
  `%APPDATA%\ets2u\coach_job_current.json` whenever it changes (and every 30 seconds while you drive),
  and holds it when the game restarts or the app starts again. When the game sends the same job (same
  stops or cities, pay, planned distance and market), the same summary carries on; another job, or 10
  seconds of driving with none, ends the held one (as "Ended"). Loading an older save on the same job
  carries on too.
- While the app is closed nothing is recorded: driving then has no events, and its time and distance are
  missing. Such a job is marked as such, and when it's delivered its distance is the game's own, with
  the driving time stretched to match, so the score is taken over the whole job (a little kinder than it
  should be, as the missing stretch had no events counted). With the app open the whole time, closing
  and restarting the game loses nothing: no driving happens while it's closed.
- Summaries are kept in `%APPDATA%\ets2u\coach_jobs.json` and `truck_jobs.json` (newest 200 of each). A job
  counts as a coach job when it's a bus job, or was driven in a coach only.

## Safety events list

The Trip summary page lists the trip's or job's events. **Sort by** orders them by time, type
(acceleration, braking, cornering, speeding), level (yellow, red) or how long each lasted, ascending or
descending; ties go by time. The order is remembered. **Remove** on an event takes it off the list, and it
no longer counts in the totals or the score: on a trip being captured or a job being driven (an event
still going on stays off when it turns red), and on a saved job, whose file is updated.

Speeding is only detected while **Speeding alerts** is ticked on the Driving alerts page. Unticked, it
isn't counted anywhere: not as cards, not on the traffic light and not in trip or job summaries. (Before
0.12.4 trips and jobs counted it anyway.) Events already in a summary stay until removed.
- This needs plugin version 5 (0.12.1): install the plugin again from the app.

## Safety score

The trip and job summaries score the driving the way GreenRoad does: harsh events per 10 hours of driving,
a red one counting as two yellows.

    score = (yellow + 2 x red) / hours driven x 10

Green is under 20, yellow under 40, red from 40. The hours (and the distance) are the game's, not the real
ones: ETS2's map is smaller than the world it stands for and its clock runs faster, by the game's time
scale (the SDK's `local.scale`, about 19 on roads and less in towns). A route packs the corners, junctions
and stops of a real 1½-hour run into a few real minutes, so counting real minutes would make every drive
look 15 to 20 times worse than the same driving on a real road. In game time the summary's driving time
and distance match the game's own job figures. The events themselves are measured live, in real g and real
km/h, as a box in a real cab would. A trip shorter than one game hour counts as an hour, the rest of it as
clean driving, so a few events in the first minutes don't scale up to a score in the hundreds.

Jobs saved by 0.12.0 counted real time; the app converts them using the job's own distance from the game.

## Traffic light

The Driving alerts page can show the alerts as cards, as a traffic light, as both or as neither. The light
is three lamps in a row, green on the left, and shows two things:

- **An event**: when harsh acceleration, braking, cornering or speeding reaches yellow or red, the light
  switches to that lamp and flashes it while the event lasts and for 4 seconds after it, as long as a card
  stays. With several at once, the worst one flashes. All of that can be changed: the lamp can flash or
  light up steady, or events can be left off the light altogether (it then shows only the recent driving);
  the flash can be slow, normal or fast (once, twice or four times a second); and the light can keep
  showing the event for 0, 2, 4, 8, 15 or 30 seconds after it ends.
- **Between events**: one lamp stays lit, steady, for how the recent driving has gone. It counts the
  points of the events in the last 60 in-game minutes of driving (30 or 120 can be picked instead): a
  yellow event is 1 point, a red one 2. It rolls on as you drive, so each event drops out once you've
  driven the window past it.

How many points it takes is set by the strictness, and is the same whatever the window, so one event
weighs the same in every window; the window only sets how long an event is remembered:

| Strictness | Stays yellow from | Stays red from |
|---|---|---|
| Realistic (GreenRoad's bands over an hour) | 2 points | 4 points |
| Normal (default) | 4 points | 8 points |
| Relaxed | 8 points | 16 points |

The driving time is the trip's, game time spent moving, so 60 in-game minutes are about 3 real minutes on
roads, and standing still or a paused game doesn't age the window. Only the events the alerts show count
(speeding only with its alerts on), and only while the alerts are on for that vehicle. It starts afresh
each time the app starts.

Each event in the trip and job summaries is dated both ways, e.g. "Wed 14:32 in game · 20:15:07 real", and
its length too ("1 min 16 s in game · 4.0 s real"). Events saved before 0.12.5 show the real time only.

It's click-through, hidden while the game is paused and in a vehicle whose alerts are off. Pick its corner,
size, window and strictness on the same page.

## Speed limiter

The game's speed limiter (its "Speed limiter" switch in the gameplay options) holds trucks at 90 km/h and
coaches at 100. Trucks get theirs from the game itself: `def/game_data.sii` has no `truck_speed_limit`,
and adding one changes it for every truck, which is how the Workshop's "120 km/h" mods work. Coaches set
theirs in each coach interior (`speed_limiter_value: 100`); `game_data` also takes a `bus_speed_limit`. The
mod writes the game's own `game_data.sii` with the limits added (and, for coaches, the 5 coach interiors
with theirs changed), built from the installed game so nothing else in the file changes. It's one small
mod: disable it in Mod Manager and every limit is the game's again.

- Pick a common limit (80, 90, 100, 105, 110, 120 or 130 km/h; 50, 56, 60, 62, 65, 70 or 75 mph) or type
  your own in either unit. mph is turned into km/h for the game: 56 mph is 90.1 km/h.
- The limiter only holds you back with the game's switch on. World of Trucks jobs stay at 90 km/h.
- Other mods that replace `game_data.sii` (such as other speed limit mods) clash with it: only one wins.

## Driver panel

The OMSI Volvo/Wright buses have an Openmatics unit on the dash: four icons that light red while the
driver does something the fleet doesn't like, and a beep. The Driver panel page puts the same panel on
screen, with the same rules to start with (from the bus's `openmatics.osc`):

| Icon | Comes on | Goes off |
|---|---|---|
| Engine: high revs | above 2000 rpm with the throttle past 80% | below 1700 rpm |
| Speedometer: speeding | above 71 km/h | at 71 km/h or less |
| Exhaust: idling | after 10 minutes off the throttle with the engine running | as soon as the throttle moves |
| Brake: hard braking | brake past 70% above 10 km/h | brake under 30% |

Every number can be changed. Two options go beyond the original: speeding can follow the road's limit
(over it by 10% + 2 km/h, as the Speeding alert counts it), and idling can count only while standing still
(the original also counts coasting off the throttle). The throttle is the one the truck gets, so cruise
control counts as throttle. The beep sounds once when a light comes on, every second while one is lit (as
the original), or never. The panel reads the engine and the pedals, which the plugin sends from 0.17.0
(plugin layout v10): reinstall the plugin after updating. It counts nothing in trips or job summaries.

## The game's g-force meter

The game has its own switch to hide the coaches' g-force meter on the route advisor, in its options, so no
mod is needed. 0.12.0 to 0.12.2 could hide it with a mod (first Coach comfort, then HUD); from 0.12.3 the HUD
mod no longer ships those files, and the app says so once when it rebuilds the mods for someone who had it on.

## Destination display

The coaches' front display ("standard destination display" upgrade) is a small UI window
(`ui/dashboard/bus_panel_generic.sii` in `dlc_bus.scs`) whose one text element the game fills with the
job's destination, through the template `txt.dlc_bus.bus_panel` in `ui/template/dashboard_text.dlc_bus.sii`:
font, size, colour, and `%0` for the game's text.

The page covers two displays: the game's own, and LED signs in real sign sizes (below). Each can be
turned on alone. It has three tabs: **Static display**, **During a trip** and **Override**. Each display
has its own static display (a fixed text or picture): the fallback, what shows without a trip, and during
a trip when that display's trip mode is Off. The game's display has one, and each LED sign size has its own.

**The game's display during a trip**: off (the static display stays), the game's own display, or the
game's display with a route number (your text with `{destination}` and a fixed or random 3-digit route
number, in the game's font). It's all in the template: the static display and a fixed text are baked
into the mod and work without the app. Switching between the static display and the trip display, and a
random route number, need the app running: the game gives plugins no way to write to this display, so the
app rewrites the template in the game's memory and makes the game redraw. That stays off while
TruckersMP runs. The game won't redraw on the first trip after it starts, so that trip keeps the static
display. A static picture shows in plain pixels under the game's own LED grid.

The mod is one unpacked folder, `ets2u_busdisplay_<tag>`.

### LED signs in real sign sizes

**Add LED signs in real sign sizes** adds three destination display upgrades to every coach (Volvo 9700,
MAN Lion's, Scania Touring) in the upgrade shop: 128 × 32, 144 × 19 and 160 × 24 LEDs, at the stock
sign's price. Each is a model the app generates, not the stock frame: one round LED per pixel on a dark
backing box, 10 mm apart (9 mm for the Volvo's 128 × 32), centred where the stock sign sits. On the MAN
and Scania it's seen from the cab too (the Volvo's sign sits in a closed box).

The app draws them, one pixel per LED, so pictures for them must be exactly the sign's size: each LED shows one pixel of a small texture (128 × 33, 144 × 20 or
160 × 25, the last row a marker), and the app's plugin rewrites that texture on the graphics card. So they
change at once, on every trip (the first after starting the game too) and without one, with none of the
game's display's limits:

- **Static display**: per size, nothing, a fixed text in an LED colour, or a picture of that exact size.
- **During a trip**: off (each size's static display stays), the destination, your text with `{destination}` and
  a fixed or random route number, or two rows (the destination, and the next stop below it; one row on
  the last leg), in an LED colour, with a preview on every size. These settings take effect at once,
  without Apply.
- **Override picture**: one of your pictures (each with a nickname, its size listed), on the signs of its
  size at once until you press Wash, in its own colours or one LED colour. A picture of no sign's size
  can't be sent.
- **API**: other programs on the same PC can send pictures and text through a small local API (off by
  default). The release includes `examples\display_api.py`, a Python example that uses only the standard
  library: `python display_api.py text "Venice" "Next Stop: Verona"`, `image sign.png`,
  `preset <nickname>`, `wash`.

Text on the signs is real LED lettering: a 5 × 7 dot font with European accents, made two, three or four
times bigger for taller rows (filling in the steps of curves and diagonals, keeping corners square), as
big as fits. Characters it doesn't have (Chinese, for example) are drawn from a system font at the row's
size.

They need the app's plugin, `ets2u_telemetry.dll`: the same plugin as the speed overlay and driving
alerts (the page says whether it's installed and up to date, with a button to install it). They also
need the app running and the game on DirectX 11 (its default) or OpenGL; with Vulkan the signs stay
dark. Off while TruckersMP runs.

The saved-texts list is a plain text file (`%APPDATA%\ets2u\destination_texts.txt`, one `route | text`
per line), searched from disk, so it can hold millions of lines.

## Livery pack

Every new livery comes as its own mod. The Livery pack page puts the ones you choose into one mod,
`ets2u_liveries_<tag>.scs` (your own tag, like every mod here, and optional for Convoy). Sources can be
local mods (`.scs` as zip or HashFS v2, `.zip`, or an unpacked folder) or Steam Workshop items. For a Workshop
item the app picks the package the game would load for its version (`versions.sii`). Files at a mod's root
(manifest, pictures) are left out; if two mods hold the same file, the one higher in the list wins and the
clash is shown. A source that's gone stops a rebuild instead of silently dropping its liveries.

### Workshop items without subscribing

Paste a Workshop link or ID and press **Check**. The app asks Steam's public Web API (no key or login) about
the item and shows its title, creator, size, update date and tags, whether it's for ETS2 and whether it's
tagged as a paint job, before anything is downloaded. **Download and add** then downloads it into
`%LOCALAPPDATA%\ets2u\workshop\<id>\` with [DepotDownloader](https://github.com/SteamRE/DepotDownloader),
so you don't subscribe and no stray mod appears in Mod Manager.

- DepotDownloader runs as its own program. The app uses a copy installed with winget
  (`winget install SteamRE.DepotDownloader`) if there is one, otherwise a `DepotDownloader\` folder beside
  `ets2u.exe`, otherwise it downloads its own: release 3.4.0 from GitHub, checked against a pinned SHA-256,
  into `%LOCALAPPDATA%\ets2u\DepotDownloader\`.
- ETS2 Workshop content needs a Steam account that owns the game. The first download shows a QR code in the
  app; scan it in the Steam mobile app (Steam Guard → Scan a QR code). DepotDownloader remembers that
  login (in .NET isolated storage), so later downloads, including the update checks on start, run without
  asking. The app only keeps the account name. If the remembered login stops working, the next download you
  start asks for a QR code again; the check on start never does, it only reports it. **Forget sign-in**
  drops the account name; to end DepotDownloader's session, remove it from Authorized devices in your
  Steam account settings.
- On every start (with the pack switched on), the app asks Steam when each downloaded item last changed,
  downloads the ones that did and rebuilds the pack. **Download missing** does the same on demand.
- Items you're subscribed to are still read from Steam's own copy, which Steam keeps up to date. If you
  unsubscribe from one, the app downloads its own copy.

**Only repack Workshop items whose creators allow editing and redistribution.** The app asks you to
confirm this before it builds a pack that contains Workshop items, and lists every creator in the pack's
description. Don't share a pack with other people's work in it without their permission. After enabling
the pack, turn off any of the original livery mods you're subscribed to in Mod Manager.

## Make optional

Convoy only lets players without a mod join when the mod's `manifest.sii` says `mp_mod_optional: true`.
Many mods that only change your own vehicle don't, such as engine, gearbox or tire packs. The Make optional
page copies such a mod into the mod folder as `ets2u_opt_<id>_<tag>.scs` (`<id>` is the Workshop ID, or the
file name of a local mod): every file as it is, picture and description included, and the manifest with
`mp_mod_optional: true` added and "(optional)" after its name. Nothing else in the mod changes.

- The original isn't touched. Editing a Workshop item in place wouldn't last: Steam puts its own files back
  when the item updates or the game files are verified, and Convoy tells Workshop mods apart by their ID.
- Pick subscribed Workshop items from the list, or add a local `.scs`, `.zip` or folder. Workshop titles are
  read from Steam, since many manifests have no name.
- On start, a copy whose original changed (Steam updated it) is rebuilt. Unticking a mod removes its copy;
  **Remove** also forgets it.
- In Mod Manager, enable the copy and switch the original off, or the mod loads twice. The page says which
  profiles still have the original on.
- Physics of your own vehicle (engine, gearbox, tires) is worked out on your PC, so you get the full effect.
  What players without the mod see or hear of your vehicle depends on the game; test it in a convoy.
- The copies are for your own use. Don't share them, and if a creator asks that their mod isn't modified,
  ask them first.

## Install

1. Download `ets2-utilities-v<version>-win-x64.zip` from the Releases page and unzip it anywhere.
2. Keep the `plugin` folder next to `ets2u.exe` (it holds the speed plugin).
3. Close ETS2, run `ets2u.exe`. Changes to mods apply the next time the game starts; enable each new
   "ETS2 Utilities" mod once in Mod Manager.

Every change is backed up first (Backups page). Don't use edited saves or the plugin on TruckersMP.

### Updating

From 0.14.0 the app updates itself. When it starts it looks at the latest release on GitHub (switch this
off on Start here, or press Check for updates there), and a blue bar says when there's a newer one:

- **Update now** downloads the release's zip and checks it against its SHA-256 (GitHub's digest of the
  file, and the one in the release notes; a zip that doesn't match isn't installed). The app then closes,
  its new copy puts the new files over the old ones and starts the app again. Settings, backups and
  summaries stay where they are.
- **What's new** opens the release page; **Later** hides the bar until the app next starts.
- When the plugin is installed and the new version brings a new one, the app replaces it the next time
  it starts with ETS2 closed (with a backup, as every change).
- An app in a folder it can't write to (e.g. under Program Files) opens the release page instead: unzip
  the new version over the old one by hand.

The check asks GitHub only for the latest release's details, with no information about you or the game.

## Playing in Convoy (SCS multiplayer)

By default Convoy makes every player run the same mods. Every mod this app generates is marked
optional for multiplayer (`mp_mod_optional: true` in its manifest), so you can keep yours on and still
join players who don't have them, provided the session allows optional mods.

Each player's mod files get their own name (`<tag>` above: six characters made once from your Steam
account, or at random). The game tells local mods apart by file name, so your Coach comfort and a
friend's, built from different settings, count as two separate optional mods rather than one mod in two
versions. The tag never changes with your settings, so a mod stays enabled in Mod Manager when you change
them. v0.4 and earlier used names without a tag; on first start the app replaces those files, and you
enable the mods once more in Mod Manager.

When you host from inside the game, tick **Enable optional mods** on the Convoy create screen.

**If you host a dedicated Convoy server**

1. In your own game, enable the mods everyone must have (map mods are always required), open the
   console and run `export_server_packages`.
2. Copy the exported `server_packages.sii` and `server_packages.dat` to the server's config folder.
3. In the server's `server_config.sii`, set `mods_optioning: true`. Without it, optional mods are treated
   as required.
4. Restart the server (it reads its config only at start).

**As a player**

- In the Convoy session browser, turn on the filter that shows sessions with optional mods.
- Your ETS2 Utilities mods can stay enabled; other players don't need them.

**What each feature does in a convoy**

| Feature | In Convoy |
| --- | --- |
| No damage | Applies to your own truck or coach only |
| Coach comfort and g-force limits | Applies to your own passengers only |
| Destination display | Only changes what you see on your own coach |
| Livery pack | Others see your livery only if they have it too; the pack is optional for them |
| Make optional | The copy is optional for others; what you change (an engine, tires) applies to your own vehicle |
| HUD (map position) | Only changes your HUD |
| Bigger earnings | Applies to your own jobs; not checked for jobs shared by the host |
| Money & XP | Edits your own profile's save; other players aren't affected |
| Speed overlay, driving alerts, traffic light, trip and job summaries, mouse driving | Run on your PC only |

Don't use any of this on TruckersMP, which has its own rules and anti-cheat.

## Mouse driving

> **Currently disabled.** The UI, the app's calls and the plugin's input device are commented out (search for
> `MOUSE DRIVING DISABLED`; the plugin's part is behind `ETS2U_MOUSE_DRIVING`, plus the two `scs_input_*`
> lines in `plugin\ets2u_telemetry.def`). The Core classes (`MouseDriveConfig`, `MouseDriveControls`) and
> `MouseDriveIndicator` are kept but unused. The text below describes the feature as it was.

Install the plugin (Start here page), tick **Let the mouse drive** on the Driving alerts page, then press F8
(or Insert, or the middle mouse button) while driving to switch it on and off. It works the way
OMSI 2 does; the maths follows [openOMSI](https://github.com/openOMSI-org/openOMSI)'s port of Omsi.exe:

- The window's width is full left to full right lock at walking pace. Above 10 km/h the steering is
  divided by the speed in tens of km/h, so at 50 km/h the same hand movement turns the wheel a fifth
  as far. The wheel eases to the mouse over the first second after switching on, then follows within ~60 ms.
- From the middle of the window up is the throttle, down is the brake (with a 5% dead zone so you can coast).
- Hold the right mouse button to look round: the wheel and pedals stay put, as in OMSI.
- ETS2 reads the mouse through DirectInput and keeps it from other programs while it has the focus,
  so the plugin reads it the same way from inside the game, as a second (non-exclusive) DirectInput mouse.
  The app doesn't need to be open.

Applying it (with ETS2 closed) changes the camera's two mouse lines in each profile's `controls.sii` (for a
Steam Cloud profile that's the local copy in `Documents\Euro Truck Simulator 2\steam_profiles\<id>`),
backed up first and put back when you turn it off: `camlr` and `camud` take the mouse's movement times
`(1 - semantical.camlr?0)` / `(1 - semantical.camud?0)`. The plugin reports 1 on those while the mouse
steers, so the camera holds still, and 0 otherwise (switched off with F8, right button held, menus), so the
mouse looks round as usual. Steering and keyboard steering are left alone. The app sets this up again on
start if the game reset its controls.
The steering itself goes
through the game's `semantical.steering`, `aforward` and `abackward` inputs. While it's on, the plugin
writes `%LOCALAPPDATA%\ets2u\mouse_trace.csv` (what the mouse asked for and what the wheel did).

## Requirements (to build)

- .NET 8 SDK to build (`winget install Microsoft.DotNet.SDK.8`)
- For the speed plugin only: the Visual Studio C++ build tools and SCS's telemetry SDK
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

The speed plugin:

```
plugin\build.cmd        builds plugin\bin\ets2u_telemetry.dll
plugin\test.cmd         builds it and checks it in a fake game host
```

Read-only checks against the real game install and saves on this PC:

```
set ETS2U_LOCAL=1
dotnet test
```

## Where things go

| What | Where |
| --- | --- |
| Settings | `%APPDATA%\ets2u\settings.json` |
| Backups (newest 20) | `%LOCALAPPDATA%\ets2u\backups\` |
| Log | `%LOCALAPPDATA%\ets2u\log.txt` |
| Generated mods and optional copies | `Documents\Euro Truck Simulator 2\mod\ets2u_*.scs` |
| Speed plugin | `<game>\bin\win_x64\plugins\ets2u_telemetry.dll` |
| Mouse driving settings (read by the plugin) | `%APPDATA%\ets2u\mouse_drive.ini` |
| Saved destination display texts | `%APPDATA%\ets2u\destination_texts.txt` |
| Coach and truck job summaries | `%APPDATA%\ets2u\coach_jobs.json`, `truck_jobs.json` |
| Workshop items downloaded by the app | `%LOCALAPPDATA%\ets2u\workshop\<id>\` |
| DepotDownloader (when the app installed it) | `%LOCALAPPDATA%\ets2u\DepotDownloader\` |
| An update being installed (deleted the next time the app starts) | `%LOCALAPPDATA%\ets2u\update\` |

Never commit game files or SCS tools; `.gitignore` excludes them.

## Notes

- Coaches share the truck bank (`money_account`) but level up separately (`bus_experience_points`).
- Coach jobs have no pay or XP rates in the game files, so "bigger earnings" is trucks only.
- Coach satisfaction rules live in `def/bus_economy_data.sii`; the coach mod zeroes its penalties only, not its rewards,
  and moves the g-force limits (see Coach g-forces).
- Save decryption and the binary save (BSII) value types follow [SII_Decrypt](https://github.com/TheLazyTomcat/SII_Decrypt).
  Game 1.62 writes BSII version 3, which adds types 0x3B-0x3E (IDs and arrays of IDs). Money (s64) and both XP
  counters (u32) are fixed-size, so a binary save is edited by overwriting those bytes; the edited file is written
  back unencrypted, still binary. An unknown value type stops the edit with a message instead of guessing.
- Money limit: when a binary save declares `money_account` as s64, money can go up to 9,223,000,000,000,000,000
  (just under the s64 maximum of 9,223,372,036,854,775,807, leaving headroom so job income can't overflow it). Text saves, and any other field type, keep the
  2,000,000,000 limit, because a text save doesn't show how wide the field is.
- The archive reader (HashFS v2) follows the format documented by
  [Archive::SCS](https://metacpan.org/pod/Archive::SCS::HashFS2); CityHash64 is Google's algorithm (MIT).

## Licence

GPL-3.0; see [LICENSE](LICENSE). The speed plugin is built against SCS Software's telemetry SDK (MIT), which
is not included here. DepotDownloader (GPL-2.0, SteamRE) is not included either: it's run as a separate
program, downloaded from its own GitHub release when needed. Euro Truck Simulator 2 and its game files belong to SCS Software; this project ships none of them.
