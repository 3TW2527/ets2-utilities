# Trips and jobs

The Trip summary page records the [GreenRoad-style alerts](while-you-drive.md#greenroad-style)' events in
two ways: a trip you capture by hand, and a summary of every job, kept automatically. Both need the plugin
and the app open while you drive.

## Trips

Press **Start capturing** and **Stop capturing**. Every harsh acceleration, braking, cornering and speeding
event (speeding only while its alerts are on) is listed with:

- its time on the game's clock and the real one, e.g. "Wed 14:32 in game · 20:15:07 real", and its length
  both ways ("1 min 16 s in game · 4.0 s real");
- a yellow or red icon and how it happened, e.g. "Braking to a stop", "Accelerating while exiting a turn",
  with details on click.

The summary has the driving time in game time (with the real one beside it) and distance in game terms,
top speed, counts per category and a [safety score](#safety-score). **Copy summary** copies it as text.

## Job summaries

With **Keep a summary of every coach job** and **and every truck job** on (both on by default), the app
keeps a summary for each job without any buttons: the same events, totals and score as a trip, plus how
the job ended (delivered, with revenue and XP, or cancelled, with the penalty) and a line about the job
(pay, planned distance, passengers). Pick a job under **Show**; **Copy summary** and **Forget this job**
work on it. When a coach job starts, the app says so and the page switches to it, unless you're capturing
a trip.

- A job starts when the game sends it and ends when it clears (or the next job starts after a delivered or
  cancelled event). A job that was never driven (a profile loaded and left) isn't kept. A job counts as a
  coach job when it's a bus job, or was driven in a coach only.
- A job outlives the game and the app being closed. The app saves the job in progress to
  `%APPDATA%\ets2u\coach_job_current.json` whenever it changes (and every 30 seconds while you drive), and
  holds it when the game or the app starts again. When the game sends the same job (same stops or cities,
  pay, planned distance and market), the same summary carries on; another job, or 10 seconds of driving
  with none, ends the held one (as "Ended"). Loading an older save on the same job carries on too.
- While the app is closed nothing is recorded. Such a job is marked, and when it's delivered its distance
  is the game's own, with the driving time stretched to match, so the score is taken over the whole job (a
  little kinder than it should be). With the app open the whole time, closing and restarting the game
  loses nothing.
- Summaries are kept in `%APPDATA%\ets2u\coach_jobs.json` and `truck_jobs.json` (newest 200 of each).

The game's clock is the one the game shows: in a Convoy session that's the server's clock (`game.time`
plus `multiplayer.time.offset`). A job's due time stays on the game's own clock, which its times are on.

## Events list

**Sort by** orders the events by time, type (acceleration, braking, cornering, speeding), level (yellow,
red) or how long each lasted, ascending or descending; ties go by time. The order is remembered.

**Remove** on an event takes it off the list, and it no longer counts in the totals or the score: on a trip
being captured or a job being driven (an event still going on stays off when it turns red), and on a saved
job, whose file is updated.

## Safety score

The summaries score the driving the way GreenRoad does: harsh events per 10 hours of driving, a red one
counting as two yellows.

    score = (yellow + 2 x red) / hours driven x 10

Green is under 20, yellow under 40, red from 40.

The hours (and the distance) are the game's, not the real ones. ETS2's map is smaller than the world it
stands for and its clock runs faster, by the game's time scale (the SDK's `local.scale`, about 19 on roads
and less in towns). A route packs the corners, junctions and stops of a real 1½-hour run into a few real
minutes, so counting real minutes would make every drive look 15 to 20 times worse. In game time the
driving time and distance match the game's own job figures. The events themselves are measured live, in
real g and real km/h, as a box in a real cab would.

A trip shorter than one game hour counts as an hour, the rest of it as clean driving, so a few events in
the first minutes don't scale up to a score in the hundreds.

## History

- Before 0.12.4 trips and jobs counted speeding even with its alerts off. Events already in a summary stay
  until removed.
- Events saved before 0.12.5 show the real time only. Jobs saved by 0.12.0 counted real time; the app
  converts them using the job's own distance.
- Before 0.13.0 the plugin passed a job in 1 KB, which a job of three or more stages overran, so its last
  stages were lost; those jobs say so, e.g. "Barcelona → Clermont (+1 stop not recorded)".
- Before 0.13.1 the plugin read only the game's own clock, so in a convoy events were dated by a clock that
  could be hours off.
