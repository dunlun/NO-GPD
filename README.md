# NO-GPD 0.9.6

Local map and cockpit point markers for Nuclear Option with BepInEx 5.
Experimental single-player point delivery. Multiplayer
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

## Marker visibility and size

Press **Ctrl+F8** in the cockpit or expanded map to open the live preview.
You can also bind **GPD Settings** in NO-HOTAS to open or discard it.
For keyboard-free use, bind **GPD Menu Up**, **GPD Menu Down**,
**GPD Menu Left**, **GPD Menu Right** and **GPD Menu Save**. These five
buttons are read only while the panel is open. A four-way hat and a
separate save button work if NO-HOTAS exposes the directions as buttons.

| Key | Action |
|---|---|
| Up / Down | Choose cockpit visibility, map visibility, icon size or hold radius |
| Left / Right | Change mode, adjust size by 5 percentage points or radius by 4 pixels |
| Enter | Save all displayed values as defaults, including temporary visibility modes |
| Ctrl+F8 again | Discard the preview and restore the previous settings |

Changing aircraft also discards unsaved edits. The panel suspends NO-GPD
placement, deletion and cycling while open. It leaves the simulation running
and game controls active, including Fire and Select. Check for overlapping
bindings before using the panel in flight. Set `Settings = None` to disable
the keyboard shortcut or replace `F8` to change the key used with Ctrl.

Edit `BepInEx/config/local.no.gpd.cfg` with the game closed. The defaults are:

```ini
[Markers]
Cockpit = All
Map = All
IconSize = 1

[Keys]
Visibility = None
Settings = F8

[Selection]
HoldRadius = 100
```

Set `Visibility` to an unused Unity key or bind **GPD Visibility** under
**Settings > HOTAS > Mods**. Each press cycles the current view through
`All`, `Selected`, and `Hidden`. The expanded map and cockpit remember
their modes independently until you change aircraft. `IconSize` scales
point icons from 0.5 to 2 while keeping native text at its usual size.

Hidden points do not intercept taps or hold selection in that view.
Use `All` to select new points. **Hiding a selected marker leaves it
selected.** Fire, Cancel, the target list, launch cues and EOTS still work.
Placement and deletion remain available in every mode.

## Controls

With NO-HOTAS 0.7.0 or later, open **Settings > HOTAS > Mods** and choose
your device. Bind **GPD Place**, **GPD Cycle**, **GPD Remove** or **GPD Clear all**
by clicking Unbound, pressing a button and choosing Apply. Clear all deletes
every marker in one press. These actions start unbound. Native Select and
Cancel are still game bindings. Keyboard controls work without NO-HOTAS.

The cockpit prepares the first label once the flight HUD exists. The first
successful placement per aircraft logs pick time, elapsed time through label
updates and the frame interval in BepInEx/LogOutput.log (`First marker:`).
The frame interval includes work outside the plugin.

Press `G` (configurable as `Keys.Place`) once per marker on the enlarged map
or at the cockpit reticle. New markers appear as hollow squares.
In single-player, tap the game's **Select** binding over a marker to toggle
it. A direct hit takes priority over nearby units (including friendlies) in
the cockpit and on the enlarged map. Selecting a point clears any selected
units. Outside the marker hit area a tap goes to the game as usual.
Taps prefer the closest marker at button-down, falling back to release
if the initial press missed. The hit radius scales with display height.
Hold **Select** to add nearby points once at the game's hold threshold.
The radius around the map pointer or cockpit reticle defaults to 100 screen
pixels (`Selection.HoldRadius`, 16–300). Existing selections keep their order;
new points follow in placement order. Zoom in to narrow the area on the map.
Overlapping map captions collapse to e.g. `G01 +2`. The range belongs to G01;
the count reflects nearby captions, not the number selected. Squares stay
at their actual locations. Check the TGT page for individual selections.
Map and fallback captions move inside the screen at the edges. At larger
icon sizes, grouping leaves extra vertical space for the name and range.
The physical cockpit HUD renders selected points through the game's marker
job and atlas using the BLD icon, with the generic target sprite as fallback.
The legacy HUD uses the same sprite on UI images. As with unit targets, the
game's target-info field labels the first selection only, with the ID above
and distance below. Unselected squares stay hollow. Map labels use the
target marker's name and range fonts when available.
Selecting a unit clears the point selection. With point targets selected, tap the
game's Unselect (`Cancel`) binding to drop the last selection or hold it to
drop all selections. Both actions retain the markers for later use.

The tactical map's target list shows selected points in selection order.
Each row displays the point ID and aircraft-to-point range in game units.
Click a point row to deselect it without deleting the marker. Point rows
are display-only additions to the native list container; they do not
register a game unit or change the game's reconnaissance state.

`]` cancels selection and cycles the editing cursor. `Backspace` removes the
active marker and `Ctrl+Backspace` clears all markers. F7 is unused.
Changing aircraft clears the list. Key presses also reach the game and other
mods; rebind conflicts in `BepInEx/config/local.no.gpd.cfg`.

On the tested combined installation, CNO-EVIL uses `RightBracket` for
minimap zoom and `F8` for the datalink overlay. NO-Audio also listens
for `F8` even with Ctrl held. Check those assignments before using the
defaults. For HOTAS-only use of those actions, bind **GPD Cycle** and
**GPD Settings** first, then set `Cycle = None` and `Settings = None`.

## One press per selection

Press Fire once for one salvo. Each selected point gets one round in selection
order, subject to loaded ammunition and the station's normal firing interval.
The next release waits for the previous assignment. Holding Fire does not
repeat the salvo. Release and press again to reuse the same selection.
Markers and selections remain after release. Unselect to keep a hollow
marker, or delete it with Backspace. Changes to the selection, switching
stations or losing readiness for too long stop the remaining releases.

The FS-12 restriction has been removed. Other player aircraft, including
helicopters, are experimental. Camera features require a compatible target
camera and gear-up state. Previous FS-12 flights confirmed PAB-80LR,
PAB-125 and PAB-250 impacts and PAB-250LR assignment. Chicane flights
confirmed AGR-24 assignments. The combined 0.9.2 Q-4D flight recorded
two AGM-48 detonations. AGM-68 still needs flight verification.

Additional individually launched weapons are detected by optical or laser
seeker on the HUD projectile prefab, with launcher definitions as a fallback.
Aryx profiles also recognize AryxInertialSeeker
with the expected position fields. These extensions need flight tests.
Guns, nuclear weapons, tanks and standalone submunition entries are excluded.
See [the weapon audit](WEAPONS.md) for the installed prefab inventory and limitations.
Aryx builds include experimental AGM-76 Atlatl support. Assigned Atlatls
use the game's terrain waypoints followed by a fixed-point final approach.
No spotted unit is created. The point association expires with the flight
observation (five minutes or an aircraft change).

## Cockpit launch display

For stations using the standard or physical bombing sight, select a point
to use the game's alignment bar, release cues, REL and ToF automatically.
The game controls cue visibility and timing. Multiple points feed their
average position to the sight; each round still gets its own destination.
The sight uses the current selection. There is no separate LOFT toggle or overlay.
The former interface is archived at Git tag `archive/custom-loft-v0.7.3`.

The sight caches the selection center in global coordinates until selection
changes. Each display update converts it to the current local origin.
`Benchmark.cs` can be compiled with `Points.cs` using `/optimize+` to time
selection lookups independently of Unity rendering, EOTS and game physics.

The game's standard and physical missile HUDs render their own range ladder,
target span, limits and launch hint for compatible point selections, including
glide bombs when assigned to the missile display. The game receives the nearest and farthest distances and
the largest off-axis angle. Dynamic range uses the farthest point.
Marker labels show distance. Outside the native bombing sight a separate ToF estimate refers to the farthest
point. Terrain can obstruct a shot. For non-gliding bombs ToF uses the
game's fall-time calculation; otherwise it estimates straight-line time
at the game's calculated top speed or, if unavailable, aircraft speed.
It ignores acceleration, drag along the route, turns and climb profiles.

When checking new loadouts, look for `Point station:` in BepInEx/LogOutput.log.
`supported=False` leaves Fire under normal game control. `Unassigned release:`
records the projectile and seeker when a launch bypasses the point queue.

## Target camera and impact checks

The aircraft target camera frames all selected points, with one box per point.
Group readouts refer to the center of the selection bounds. The native camera
zoom limits apply. A single selection restores the close view. Deselecting
or deleting the last selected point releases EOTS immediately, even during
flight or the five-second impact readout. Shot tracking continues independently.
Native targets and the landing camera take priority.
The cockpit head view remains independent. `POINT Gxx` identifies the requested
camera location. Native camera limits and terrain can obscure the view.

The target monitor uses the game's own text fields for slant range, grid,
bearing, elevation, relative altitude, magnification and camera mode.
Monitor setup runs only when a ground point drives the target camera. The
`EOTS: bound` log entry reports whether the lock sprite and canvas are available.
`A/C` shows aircraft ground speed and estimated time to the point using horizontal
closing speed. When observing a released bomb, `BOMB` shows its speed and ETA
using 3D closing speed. Both estimates assume constant closing speed; `--:--`
means no usable estimate. After detonation, `ERR` shows the measured offset.

Up to four recent detonation reports appear for eight seconds. The distance is
the 3D separation between the bomb position at the game's Detonate callback
and its assigned point. Terrain and armor labels come from the game flags.
This does not establish damage to an object. Lost bombs without a detonation
callback have no result. Observation expires after five minutes per bomb.

## Flight log report

Run the standalone Windows PowerShell script from the source directory:

```powershell
.\FlightReport.ps1 'I:\logs.7z'
.\FlightReport.ps1 '.\LogOutput.log'
```

For ZIP or 7z input, Windows `tar.exe` streams `LogOutput.log` or, if absent,
`Player.log`. Only one log is read to avoid duplicate events. Use `-PassThru`
to return `Summary`, `Rows`, `Sessions` and `Flights` for further processing.
Sessions show startup messages, including the number of registered GPD
buttons. A false readiness flag means no matching log message was seen.
`WarningsOrErrors` counts NO-GPD logger entries only. Flights start at
each `Point controls active` line. `Placed`, `Saved` and `Assignments`
count observed events; zero counts do not verify functionality. Registration
alone does not demonstrate a binding, and a save requires a separate restart
check for persistence. No game installation
or online service is required.

`Shot` is session:ID. `Lost` has an explicit tracking-end reason; `Open`
means the log contains no outcome. Earlier versions lack IDs, so the report
infers a weapon only when the outstanding releases for that marker agree.
Mixed groups remain ambiguous until all outstanding events are accounted
for or the aircraft changes. Legacy unresolved assignments appear in the
summary only. Median and 10 m counts include all recorded detonation
distances, including ambiguous events. These are 3D offsets, not kill counts.

## Single-player flight test

From 0.9.3, match `Assigned` and `from point` lines by `shot=` within
one plugin session. Each carries the weapon code captured at release.
The ID persists across aircraft changes and marker resets. `release delta XYZ`
and `delta XYZ` are projectile minus marker at release and detonation,
respectively, in metres (Y up). The HUD retains its compact distance display.

`Tracking ended without recorded detonation` records why the observer
stopped: projectile disabled, destroyed or reused, five-minute timeout,
flight or aircraft change, or plugin unload. This does not establish a miss
or interception. An interrupted log may still end with open shots.
To test, release two different weapons on the same point before the first
arrives, then switch stations. Check each outcome against its original ID.

For the T/A-30 Compass PAB-80LR regression, repeat the same single-point
test with the combined profile. Check `Optical native point updates ready`
at startup and `native distance` on each assigned release. The latter shows
the initial fallback and refreshed horizontal distances. The game now
refreshes its distance and time estimates for assigned PAB-80LRs without a
unit lock. Deselecting the marker should leave the released shot tracked.
Compare `optical refreshes`, `delta XYZ` (metres, Y vertical), and event type
at detonation. The displayed distance is three-dimensional. A `Detonation`
event alone does not establish a terrain impact or explain its cause.

Place a marker over a friendly icon. Tap Select on it twice to check that
the point toggles without picking up the unit. Repeat with a unit already
selected, then hold Select over the point and release. Verify that only
points remain. Test both cockpit and enlarged map, then select a unit away
from the marker to check normal unit selection.

With PAB-125 selected, compare a vanilla target and a nearby custom point.
Check the native alignment bar, REL and ToF, then deselect to restore the
untargeted sight. Check `Native bombing sight:` in the log and repeat with
two points to verify the center reference and individual assignments.

1. Fly an FS-12 with PAB-80LR in an ongoing single-player mission. Clear native targets.
2. Press G at three separate locations. Tap Select on empty ground and confirm
   no marker is created or selected.
3. With gear up, select G02, then G01. Check for `2 POINTS` and two EOTS boxes.
4. Open the target list and check for G02 followed by G01. Click G01.
   Verify that G02 remains selected and G01 is hollow. Reselect G01 and
   reopen the list; each point should appear once.
5. Press Fire once. With two or more loaded rounds, expect G02 then G01.
   Both remain selected; G03 stays hollow. Holding Fire should not repeat.
6. After release, unselect all and verify that all three markers remain.
   Select just G03 and check that one press releases only one round.
7. Clear selections. Zoom so G01 and G02 sit within 100 pixels of the
   pointer and G03 is farther away. Hold Select, then release. Verify two
   entries, repeat the hold and check for duplicates. Repeat in the cockpit.

If assignment fails, check BepInEx for `Native Select, target camera and single-player release hooks ready`
or `Local release`. Confirm release without native
targets is allowed and compare against a release with the queue off.

## Build and verify

Use Roslyn from Microsoft.Net.Compilers.Toolset 4.8.0 for Unity.Collections.
Run `.\build.ps1 -Compiler 'path\to\tasks\net472\csc.exe' -Game 'E:\SteamLibrary\steamapps\common\Nuclear Option'`
in Windows PowerShell. The script runs list tests, compiles all four profiles,
checks dependency metadata and the optional HOTAS interface, and verifies
the layout and DLL checksum of each archive in `dist`. It never
installs them. `bin/NO-GPD.dll` is the vanilla build.

For each profile, check the profile log message, FS-12 map pan and zoom,
TrackIR marker alignment, key conflicts, and aircraft changes in single-player.
Check CNO-EVIL's map and cockpit overlays and the Aryx targeting pod separately.
