# NO-GPD 0.7.3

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

## Controls

Press `G` (configurable as `Keys.Place`) once per marker on the enlarged map
or at the cockpit reticle. New markers appear as hollow squares.
In single-player with no native targets, tap the game's **Select**
binding over a marker to toggle its selection. Empty ground is ignored.
Taps prefer the closest marker at button-down, falling back to release
if the initial press missed. The hit radius scales with display height.
Hold **Select** to add nearby points once at the game's hold threshold.
The radius around the map pointer or cockpit reticle defaults to 100 screen
pixels (`Selection.HoldRadius`, 16–300). Existing selections keep their order;
new points follow in placement order. Zoom in to narrow the area on the map.
Overlapping map captions collapse to e.g. `G01 +2`. The range belongs to G01;
the count reflects nearby captions, not the number selected. Squares stay
at their actual locations. Check the TGT page for individual selections.
The physical cockpit HUD renders selected points through the game's marker
job and atlas using the BLD icon, with the generic target sprite as fallback.
The legacy HUD uses the same sprite on UI images. As with unit targets, the
game's target-info field labels the first selection only, with the ID above
and distance below. Unselected squares stay hollow. Map labels use the
target marker's name and range fonts when available.
Native unit targets take priority. With only point targets selected, tap the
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
confirmed AGR-24 assignments. AGM-48 and AGM-68 need flight verification.

Additional individually launched weapons are detected by optical or laser
seeker on the HUD projectile prefab, with launcher definitions as a fallback.
Aryx profiles also recognize AryxInertialSeeker
with the expected position fields. These extensions need flight tests.
Guns and nuclear weapons are excluded.
Aryx builds include experimental AGM-76 Atlatl support. Assigned Atlatls
use the game's terrain waypoints followed by a fixed-point final approach.
No spotted unit is created. The point association expires with the flight
observation (five minutes or an aircraft change).

## Cockpit launch display

The game's standard and physical missile HUDs render their own range ladder,
target span, limits and launch hint for compatible point selections. Other
display modes (including the laser circles and bombing sight) keep their
usual behavior. The game receives the nearest and farthest distances and
the largest off-axis angle. Dynamic range uses the farthest point.
Marker labels show distance. A separate ToF estimate refers to the farthest
point. Terrain can obstruct a shot. For non-gliding bombs ToF uses the
game's fall-time calculation; otherwise it estimates straight-line time
at the game's calculated top speed or, if unavailable, aircraft speed.
It ignores acceleration, drag along the route, turns and climb profiles.

When checking new loadouts, look for `Point station:` in BepInEx/LogOutput.log.
`supported=False` leaves Fire under normal game control. `Unassigned release:`
records the projectile and seeker when a launch bypasses the point queue.

## Experimental LOFT advisory

In the cockpit, hold **Left Alt** and tap **G** (the configured Place key)
to toggle LOFT. It starts off on each aircraft. Use one vanilla target or one custom point and
a PAB-80LR, PAB-125, PAB-250 or PAB-250LR in single-player. The normal Fire
binding and salvo behavior are unchanged, including with multiple points.

Vanilla targets (`TGT`) take priority over custom points (`G01`, etc.).
No marker is required. LOFT uses the faction's latest known position without
predicting movement. `NO TRACK` means no position is available. Multiple
selections in the active list show `SELECT ONE TARGET`. The game handles
vanilla releases; `AWAY` and the flight diagnostics below apply to custom points.

LOFT groups ToF, status and steering below the reticle between the countermeasure
and weapon displays. It uses the screen HUD target font (Brass Mono Cozy) to
avoid excessive glow. Turning LOFT off restores the usual upper point ToF position.

- `L` / `R` and the moving circle show the point's direction relative to
  ground track. The center tick means aligned. TrackIR look direction is independent.
- `PULL IN ~…s` estimates time until the start of the climb. `PULL UP`
  indicates that the estimated start has been reached or passed.
- `PATH` shows current and reference flight-path angles. The moving bar
  rises toward the brackets as the reference angle approaches.
- `REL IN` shows estimated time to the release window at the current path angle.
  `RELEASE` is a manual cue within 0.6 seconds of the estimated crossing,
  3° of the reference and 5° of track alignment, subject to the game's current
  range, arc, speed and station checks. `LATE` indicates a missed window.
  `OBSTRUCTED` means the predicted path intersects static scenery before the point.
  `ABOVE CUE` indicates an overshoot. `AWAY` confirms assignment for two seconds.
  The vanilla range ladder can show SHOOT earlier because it has no LOFT timing check.

The `[Loft]` section in `local.no.gpd.cfg` controls `Modifier`, `PathAngle`
(25°) and `PullSeconds` (3 s). These are game tuning defaults. The preview
assumes a constant-speed pull and uses the physical bomb sight's CCIP stepping
and drag inputs, extended to the selected elevation. LOFT ToF estimates time
from the projected release until the angle window, then uses the live sight.
The game's missile range limit is an additional check. This is a ballistic
reference for all four PABs. It cannot reproduce guided turns, LR glide lift,
wind or pull-up speed loss. The static scenery check runs only in the release
window and cannot guarantee clearance.

For flight testing, compare `LOFT release` and the corresponding `flight=`
entry in BepInEx/LogOutput.log. The first records the last displayed cue,
estimated ToF, ground distance, predicted travel, path angle, track error
and speed. The second reports elapsed in-game time at detonation.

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

## Single-player flight test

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
checks the dependency metadata, and creates archives in `dist`. It never
installs them. `bin/NO-GPD.dll` is the vanilla build.

For each profile, check the profile log message, FS-12 map pan and zoom,
TrackIR marker alignment, key conflicts, and aircraft changes in single-player.
Check CNO-EVIL's map and cockpit overlays and the Aryx targeting pod separately.
