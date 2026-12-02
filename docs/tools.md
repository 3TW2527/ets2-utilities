# Tools

## Money & XP

Set or add money, truck XP and coach XP in a save, with the game closed. Pick a profile and a save; the page
shows today's values and the level each XP gives, and previews the result.

- The save is edited in place: binary (the game's default) or text. A binary save is written back
  unencrypted, still binary.
- Coaches share the truck bank (`money_account`) but level up separately (`bus_experience_points`).
- Money limit: when a binary save declares `money_account` as s64, money can go up to
  9,223,000,000,000,000,000 (just under the s64 maximum, leaving headroom so job income can't overflow it).
  Text saves, and any other field type, keep the 2,000,000,000 limit, because a text save doesn't show how
  wide the field is.

## Game information

- Fuel price per country, in any currency the game's options offer (at the game's own exchange rates), read
  from `def.scs` and the installed map DLCs. Countries of DLCs this PC doesn't have are left out.
- Every city of the installed game, with its name ready to copy for the console's `goto` (double-click or
  Ctrl+C). Names in other scripts (Cyrillic, Greek) are copied in English, since the console can't type
  them. After `goto` moves the camera, press Ctrl+F9 to bring the truck there.

## Backups

A copy is taken before every write. The Backups page lists them (newest 20, in
`%LOCALAPPDATA%\ets2u\backups\`) and puts any one back, with the game closed. The livery pack and optional
copies aren't backed up: they're rebuilt from their sources.
