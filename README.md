# NO-GPD 0.2.2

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

Press `G` (configurable as `Keys.Place`) once per marker on the enlarged map
or at the cockpit reticle. New markers are cyan and unselected.
In a single-player FS-12 with no native targets, tap the game's **Select**
binding over a marker cross to toggle its selection. Empty ground is ignored.
The next marker is yellow and subsequent selections are green. Native unit
targets take priority. Deselect Last and Deselect All retain the markers.

`]` cancels selection and cycles the editing cursor. `Backspace` removes the
active marker and `Ctrl+Backspace` clears all markers. F7 is unused.
Changing aircraft clears the list. Key presses also reach the game and other
mods; rebind conflicts in `BepInEx/config/local.no.gpd.cfg`.

## Single-player flight test

1. Fly an FS-12 with PAB-80LR in an ongoing single-player mission. Clear native targets.
2. Press G at three separate locations. Tap Select on empty ground and confirm
   no marker is created or selected.
3. Select G02, then G01. Check `NEXT G02 / 2 LEFT`.
4. Release normally, once per point. G02 should disappear first, then G01.
   G03 should remain cyan. Removal confirms assignment, not impact.
5. Select G03 and deselect it. It should remain available. Clear it manually.

If assignment fails, check BepInEx for `Native Select and single-player release hooks ready`,
or `Local release`. Confirm release without native
targets is allowed and compare against a release with the queue off.

## Build and verify

Run `.\build.ps1 -Game 'E:\SteamLibrary\steamapps\common\Nuclear Option'`
in Windows PowerShell. The script runs list tests, compiles all four profiles,
checks the dependency metadata, and creates archives in `dist`. It never
installs them. `bin/NO-GPD.dll` is the vanilla build.

For each profile, check the profile log message, FS-12 map pan and zoom,
TrackIR marker alignment, key conflicts, and aircraft changes in single-player.
Check CNO-EVIL's map and cockpit overlays and the Aryx targeting pod separately.
