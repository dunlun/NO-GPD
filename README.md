# NO-GPD 0.1.1

Local map and cockpit point markers for Nuclear Option with BepInEx 5.
This prototype does not change weapon behavior, synchronize points, or provide a server plugin.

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

## Build and verify

Run `.\build.ps1 -Game 'E:\SteamLibrary\steamapps\common\Nuclear Option'`
in Windows PowerShell. The script runs list tests, compiles all four profiles,
checks the dependency metadata, and creates archives in `dist`. It never
installs them. `bin/NO-GPD.dll` is the vanilla build.

For each profile, check the profile log message, FS-12 map pan and zoom,
TrackIR marker alignment, key conflicts, and aircraft changes in single-player.
Check CNO-EVIL's map and cockpit overlays and the Aryx targeting pod separately.
