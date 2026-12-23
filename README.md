# NO-GPD 0.2.0

Local map and cockpit point markers for Nuclear Option with BepInEx 5.
Experimental single-player FS-12 point delivery for PAB-80LR. Multiplayer
is markers only; there is no server plugin or point synchronization yet.

## Choose one client build

| Archive suffix | Additional plugins required by NO-GPD |
|---|---|
| Vanilla | None |
| Aryx | Aryx Weapons Pack (`AryxWeaponryExpansion`) |
| CNO-EVIL | CNO-EVIL (`com.cnoevil.nuclearoption.overhaul`) |
| Aryx-CNO-EVIL | Both |

Extract one `NO-GPD.dll` into `BepInEx/plugins/NO-GPD/` with the game closed.
Replace the previous DLL when switching. All profiles share `local.no.gpd` and
the same settings. Install add-ons and their own prerequisites separately.
The profile determines BepInEx dependency checks and load order. All builds
use the game's map and camera APIs. In-game compatibility remains unverified.

## Controls

Hover over the enlarged map or look through the cockpit camera. Press `G`
to replace the list or `Shift+G` to append. `]` cycles the active point;
`Backspace` removes it and `Ctrl+Backspace` clears the list.
Changing aircraft clears the list. Key presses also reach the game and other
mods; rebind conflicts in `BepInEx/config/local.no.gpd.cfg`.

## Single-player flight test

1. Fly an FS-12 with PAB-80LR in an ongoing single-player mission. Clear native targets.
2. Place one marker with `G`. Append another using `Shift+G`. Verify the
   numbered crosses remain fixed when moving your head and zooming the map.
3. Press `F7` to start at G01. This queues every marker in placement order.
4. Release normally, once per point. Check for `Assigned G01` then `Assigned G02`.
   The message confirms assignment in the seeker, not arrival at the point.
   The queue stops after one pass. The markers remain available.
5. Press `F7` while active to cancel. Editing or cycling cancels the queue too.
   An optical bomb with a native target cancels the queue and keeps its target.
   Other weapons do not consume points. No release is automated.

If assignment fails, check BepInEx for `Single-player optical bomb hook ready`,
`Aircraft identifiers` or `Skipped weapon`. Confirm release without native
targets is allowed and compare against a release with the queue off.

## Build and verify

Run `.\build.ps1 -Game 'E:\SteamLibrary\steamapps\common\Nuclear Option'`
in Windows PowerShell. The script runs list tests, compiles all four profiles,
checks the dependency metadata, and creates archives in `dist`. It never
installs them. `bin/NO-GPD.dll` is the vanilla build.

For each profile, check the profile log message, FS-12 map pan and zoom,
TrackIR marker alignment, key conflicts, and aircraft changes in single-player.
Check CNO-EVIL's map and cockpit overlays and the Aryx targeting pod separately.
