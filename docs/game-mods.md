# Game mods

Each page here builds one mod into the game's mod folder, named `ets2u_<name>_<tag>.scs` (`<tag>` is six
characters made once for you, see [Convoy](convoy.md)). Apply with the game closed, then enable the mod
once in Mod Manager. An unticked feature leaves its mod with the game's own files, so it can stay enabled.

| Page | Mod | File it changes |
| --- | --- | --- |
| No damage | `ets2u_nodamage` | the game's damage file |
| Bigger earnings | `ets2u_economy` | `def/economy_data.sii` |
| Coach passengers | `ets2u_coach` ("Coach comfort") | `def/bus_economy_data.sii` |
| Speed limiter | `ets2u_limiter` | `def/game_data.sii`, the 5 coach interiors |
| HUD | `ets2u_ui` ("HUD") | `ui/adviser.sii` |

Turn off Workshop mods that change the same file: only one of them wins.

## No damage

No damage or wear for trucks, coaches, trailers and cargo. Built from the game's own damage file, so it
follows game updates.

## Bigger earnings

Truck job pay and XP from x1 to x50. Coach jobs have no pay or XP rates in the game files, so this is
trucks only.

## Coach passengers

The game decides when coach passengers complain in `def/bus_economy_data.sii`, in m/s² per direction
(x across the coach, y up, z along it): a normal limit (6 m/s², 0.61 g, in every direction), a harsh one
(only along the coach, 11 m/s², 1.12 g) and a job-failure limit (along the coach, 22 m/s²). The Workshop's
"Realistic Coach G-Force" mod raises the two limits to 13 m/s².

- Set each direction and tier on its own, in g, from Stock, Forgiving or Relaxed starting points. Every
  penalty and reward stays; only where they start moves.
- Every direction gets a harsh limit. The game has one for braking only, so a corner taken far too fast
  costs no more than a slightly brisk one. Stock keeps the game's numbers and uses its braking harsh limit
  (1.12 g) in every direction.
- Choose what no longer lowers satisfaction (driving style, crashes, speeding, lateness, coach wear,
  offences), switch off the job-failure limit, and have passengers board at 100%. Rewards for smooth,
  on-time driving are never changed.

The [GreenRoad-style alerts](while-you-drive.md#greenroad-style) can follow these limits: yellow at the
normal limit, red at the harsh one, as they are or 10% / 20% looser.

The game has its own switch to hide the coaches' g-force meter on the route advisor, in its options, so no
mod is needed for that. (0.12.0 to 0.12.2 could hide it with a mod; the app says so once when it rebuilds
the mods for someone who had it on.)

## Speed limiter

The game's speed limiter (its "Speed limiter" switch in the gameplay options) holds trucks at 90 km/h and
coaches at 100. This mod changes those speeds, for trucks and coaches separately.

- Pick a common limit (80, 90, 100, 105, 110, 120 or 130 km/h; 50, 56, 60, 62, 65, 70 or 75 mph) or type
  your own in either unit. mph is turned into km/h for the game: 56 mph is 90.1 km/h.
- It only holds you back with the game's switch on. World of Trucks jobs stay at 90 km/h.
- The [speed overlay](while-you-drive.md#speed-overlay) can show the limit for the vehicle you're driving.

How it works, as tested in 1.62:

| Vehicle | What sets it | What the mod does |
| --- | --- | --- |
| Trucks | Built into the game: `def/game_data.sii` has no `truck_speed_limit` | Adds `truck_speed_limit` to the game's own `game_data.sii` (the way the Workshop's "120 km/h" mods work). A `speed_limiter_value` in a truck interior does nothing. |
| Coaches | `speed_limiter_value: 100` in each coach interior | Changes it in the 5 coach interiors, in whole km/h (the game won't read a decimal there, so 70 mph is written as 113). A `bus_speed_limit` in `game_data.sii` is ignored. |

The mod is built from the installed game's files, so nothing else in them changes. It's one small mod:
disable it in Mod Manager and every limit is the game's again. Other mods that replace `game_data.sii`
(such as other speed limit mods) clash with it.

## HUD

Moves the route advisor map: to the side opposite the game's default (still following left- or right-hand
drive), or always bottom-left or bottom-right. The game puts the map bottom-right in left-hand-drive
vehicles and bottom-left in UK right-hand-drive ones. The tachometer block moves to the other corner so the
two never overlap. Trucks and coaches share this file.
