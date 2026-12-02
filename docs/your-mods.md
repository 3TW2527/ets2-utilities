# Your mods

Two pages that work on other people's mods rather than the game's files.

## Livery pack

Every new livery comes as its own mod. The Livery pack page puts the ones you choose into one mod,
`ets2u_liveries_<tag>.scs` (optional for Convoy, like every mod here).

- Sources can be local mods (`.scs` as zip or HashFS v2, `.zip`, or an unpacked folder) or Steam Workshop
  items. For a Workshop item the app picks the package the game would load for its version
  (`versions.sii`).
- Files at a mod's root (manifest, pictures) are left out. If two mods hold the same file, the one higher
  in the list wins and the clash is shown.
- A source that's gone stops a rebuild instead of silently dropping its liveries. The pack is rebuilt on
  start when a source changes.

After enabling the pack, turn off the original livery mods in Mod Manager.

**Only repack Workshop items whose creators allow editing and redistribution.** The app asks you to confirm
this before it builds a pack that contains Workshop items, and lists every creator in the pack's
description. Don't share a pack with other people's work in it without their permission.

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
  app; scan it in the Steam mobile app (Steam Guard → Scan a QR code). DepotDownloader remembers that login
  (in .NET isolated storage), so later downloads, including the update checks on start, run without asking.
  The app only keeps the account name. If the remembered login stops working, the next download you start
  asks for a QR code again; the check on start never does, it only reports it.
- **Forget sign-in** drops the account name; to end DepotDownloader's session, remove it from Authorized
  devices in your Steam account settings.
- On every start (with the pack switched on), the app asks Steam when each downloaded item last changed,
  downloads the ones that did and rebuilds the pack. **Download missing** does the same on demand.
- Items you're subscribed to are still read from Steam's own copy. If you unsubscribe from one, the app
  downloads its own copy.

## Make optional

Convoy only lets players without a mod join when the mod's `manifest.sii` says `mp_mod_optional: true`.
Many mods that only change your own vehicle don't, such as engine, gearbox or tire packs. The Make optional
page copies such a mod into the mod folder as `ets2u_opt_<id>_<tag>.scs` (`<id>` is the Workshop ID, or the
file name of a local mod): every file as it is, picture and description included, and the manifest with
`mp_mod_optional: true` added and "(optional)" after its name. Nothing else in the mod changes. Start here
lists the copies apart from the mods the app makes.

- The original isn't touched. Editing a Workshop item in place wouldn't last: Steam puts its own files back
  when the item updates or the game files are verified, and Convoy tells Workshop mods apart by their ID.
- Pick subscribed Workshop items from the list, or add a local `.scs`, `.zip` or folder. Workshop titles are
  read from Steam, since many manifests have no name.
- On start, a copy whose original changed is rebuilt. Unticking a mod removes its copy; **Remove** also
  forgets it.
- In Mod Manager, enable the copy and switch the original off, or the mod loads twice. The page says which
  profiles still have the original on.
- Physics of your own vehicle (engine, gearbox, tires) is worked out on your PC, so you get the full effect.
  What players without the mod see or hear of your vehicle depends on the game; test it in a convoy.
- The copies are for your own use. Don't share them, and if a creator asks that their mod isn't modified,
  ask them first.
