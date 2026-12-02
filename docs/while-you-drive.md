# While you drive

These pages run alongside the game and need the app's plugin, `ets2u_telemetry.dll`, installed in the
game's plugin folder (Start here or any of these pages has a button). ETS2 shows an "SDK plugins" notice
when it starts; that's this plugin. The overlays need the app open, and the game in borderless or
windowed mode (exclusive fullscreen may hide them). They're click-through and never take the game's
focus, and hide while the game is paused or closed.

- [Destination display](destination-display.md) has its own page.
- [Trip summary](trips-and-jobs.md) has its own page.

## The plugin

The plugin reads the game's telemetry and passes it to the app through shared memory: speed and the road's
limit, the truck's g-forces, the engine's revs, whether it runs, the throttle and brake, the game's clock,
the route advisor's distance and time, the current job and the game's events (delivered, cancelled...). It
also draws the [LED signs](destination-display.md#led-signs-in-real-sizes).

When the app brings a new plugin, Start here says it's out of date: install it again with the game
closed. (0.17.0 brings layout v10, with the engine and the pedals for the Openmatics-style icons.)

## Speed overlay

Your speed in km/h and mph together in a corner of the screen. The game's dashboards have one speed field
and the game picks its unit, so both can't be shown there. Pick the corner and size; optionally also show:

- the road's speed limit in both units (from the route advisor);
- the speed limiter's limit for the vehicle you're driving, when the
  [Speed limiter](game-mods.md#speed-limiter) page sets one.

## Driving alerts

Alerts in two styles, each imitating an in-cab driver feedback unit, each switched on for coaches, trucks
or both (the app tells which you're driving). GreenRoad and Openmatics are trademarks of their owners;
this app isn't connected with either (see the [README](../README.md#names-and-trademarks)).

Both show in one small on-screen panel, side by side: the traffic light and the icons. Pick its corner
and size at the top of the page.

### GreenRoad style

Harsh acceleration, braking and cornering, measured in g, and speeding. Each event is yellow or red:

- Thresholds: coaches 0.35 / 0.7 g (yellow / red), trucks 0.4 / 0.8 g, in every direction. Each vehicle
  can instead use the [coach mod's passenger limits](game-mods.md#coach-passengers) (yellow at the normal
  limit, red at the harsh one: cornering from the limit across the coach, accelerating and braking from
  the one along it) or its own numbers, and the defaults or the coach mod can be relaxed 10% or 20%.
- Speeding is red, from the road's limit + 10% + 2 km/h, while **Speeding alerts** is ticked. Unticked,
  it isn't counted anywhere, trip and job summaries included.
- The plugin works out cornering g itself: the SDK's `truck.local.acceleration.linear` is how the velocity
  seen from the truck changes, which stays near zero through a steady corner, so the plugin adds the
  turning part (speed x yaw rate), as an accelerometer in the cab would feel it.

Shown as cards at the top of the screen (what happened and its peak g, for a few seconds), on the traffic
light, both or neither. With neither, the trip and job summaries still count every event. A floating live
g-force meter can show now and peak in each direction, coloured by the same thresholds.

#### Traffic light

Three lamps in a row, green on the left. It shows two things:

- **An event**: the light switches to its lamp (the worst one when there are several) while it lasts and
  for 4 seconds after it. How is yours to set: the lamp flashes (slow, normal or fast: once, twice or four
  times a second), lights up steady, or the event isn't shown on the light at all; and it stays for 0, 2,
  4, 8, 15 or 30 seconds after the event ends.
- **Between events**: one lamp stays lit for how the recent driving has gone. It counts the points of the
  events in the last 60 in-game minutes of driving (or 30 or 120): a yellow event is 1 point, a red one 2.
  It rolls on as you drive, so each event drops out once you've driven the window past it.

How many points it takes is set by the strictness, the same whatever the window:

| Strictness | Stays yellow from | Stays red from |
|---|---|---|
| Realistic (GreenRoad's bands over an hour) | 2 points | 4 points |
| Normal (default) | 4 points | 8 points |
| Relaxed | 8 points | 16 points |

The window is game time spent moving, so 60 in-game minutes are about 3 real minutes on roads, and standing
still or a paused game doesn't age it. Only the events the alerts show count, and only while the alerts are
on for that vehicle. It starts afresh each time the app starts, and F5 on the Driving view clears it.

### Openmatics style

Icons that light red for what a fleet doesn't like, with a beep: high revs, speeding, idling and hard
braking. They read the engine and the pedals, not g-forces, so they count nothing in trips or job
summaries. Defaults:

| Icon | Lights up | Goes off |
|---|---|---|
| Engine: high revs | above 2000 rpm with the throttle past 80% | below 1700 rpm |
| Speedometer: speeding | above 71 km/h | at 71 km/h or less |
| Exhaust: idling | after 10 minutes off the throttle with the engine running | as soon as the throttle moves |
| Brake: hard braking | brake past 70% above 10 km/h | brake under 30% |

Every number can be changed, and **Default rules** puts them back. Speeding can follow the road's limit
instead (over it by 10% + 2 km/h, as the GreenRoad style counts it), and idling can count only while
standing still (by default coasting off the throttle counts too). The throttle is the one the truck gets,
so cruise control counts as throttle. The beep sounds once when an icon lights up, every second while one
is lit, or never.

## Driving view

A page to leave open on another screen while you drive, in big figures that scale with the window:

- the traffic light and its points;
- speed and the road's limit;
- the job: route, stop n of m, and its schedule on the game's clock (start, next stop and when it's due,
  end, and the ETA when the next stop is the last one);
- a table of the job's or trip's events (a column per kind, a row each for yellow and red), and its safety
  score, driving time, distance, top speed and latest event.

**F5** clears the view's counts and the traffic light without touching the job's own summary.
