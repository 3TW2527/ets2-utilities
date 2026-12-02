# Playing in Convoy (SCS multiplayer)

By default Convoy makes every player run the same mods. Every mod this app generates is marked optional for
multiplayer (`mp_mod_optional: true` in its manifest), so you can keep yours on and still join players who
don't have them, provided the session allows optional mods.

Each player's mod files get their own name (`<tag>`: six characters made once from your Steam account, or
at random). The game tells local mods apart by file name, so your Coach comfort and a friend's, built from
different settings, count as two separate optional mods rather than one mod in two versions. The tag never
changes with your settings, so a mod stays enabled in Mod Manager when you change them. (v0.4 and earlier
used names without a tag; on first start the app replaces those files, and you enable the mods once more.)

When you host from inside the game, tick **Enable optional mods** on the Convoy create screen.

## If you host a dedicated Convoy server

1. In your own game, enable the mods everyone must have (map mods are always required), open the console
   and run `export_server_packages`.
2. Copy the exported `server_packages.sii` and `server_packages.dat` to the server's config folder.
3. In the server's `server_config.sii`, set `mods_optioning: true`. Without it, optional mods are treated as
   required.
4. Restart the server (it reads its config only at start).

## As a player

- In the Convoy session browser, turn on the filter that shows sessions with optional mods.
- Your ETS2 Utilities mods can stay enabled; other players don't need them.

## What each feature does in a convoy

| Feature | In Convoy |
| --- | --- |
| No damage | Applies to your own truck or coach only |
| Coach passengers | Applies to your own passengers only |
| Speed limiter | Applies to your own vehicle only; a session can still force the game's own limiter |
| Destination display | Only changes what you see on your own coach |
| Livery pack | Others see your livery only if they have it too; the pack is optional for them |
| Make optional | The copy is optional for others; what you change (an engine, tires) applies to your own vehicle |
| HUD | Only changes your HUD |
| Bigger earnings | Applies to your own jobs; not checked for jobs shared by the host |
| Money & XP | Edits your own profile's save; other players aren't affected |
| Speed overlay, driving alerts, Driving view, trip and job summaries | Run on your PC only |

Don't use any of this on TruckersMP, which has its own rules and anti-cheat.
