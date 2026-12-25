# NO-GPD development order

**0.9.6: single-player compatibility checks in progress.** The target list,
controls and readability changes are implemented. The current build has
passed offline checks. Local logs establish initialization only.

The local Git tag `v0.4.0` preserves the FS-12 reference build before the
next interface changes. It is a rollback point, not a compatibility guarantee.

1. **Single-player target list.** Show selected points in selection order
   with their IDs and ranges. Clicking a row should deselect the point and
   keep its marker. Verify tap/hold Unselect, changing aircraft, and the
   vanilla target list with and without CNO-EVIL.
2. **Controls and readability.** Add a dedicated HOTAS designation binding,
   reduce label overlap, and expose marker appearance and visibility settings.
   Preserve the game's Select and Cancel bindings.
3. **Single-player compatibility.** Verify the FS-12 across vanilla, Aryx,
   CNO-EVIL, and combined installations. Test additional aircraft and
   helicopters, including camera and display differences. Document which
   combinations have actually been tested.
4. **Multiplayer last.** After the single-player work, address player-hosted
    sessions and administrator-enabled dedicated servers.

## Compatibility evidence

| Version / profile | Aircraft | Observed | Still open |
|---|---|---|---|
| Earlier builds, profile unspecified | FS-12 | PAB-80LR, PAB-125 and PAB-250 impacts; PAB-250LR assignment | Repeat on each current profile |
| Earlier builds, profile unspecified | Chicane | AGR-24 assignment | Flight outcome and camera behavior |
| 0.9.0 combined | T/A-30 Compass | Ten large PAB-80LR offsets before the timing fix | Repeat the original case |
| 0.9.2 combined | Q-4D Hammerhead | Two AGM-48 events, 0.2 and 0.4 m | Repeat with shot IDs |
| 0.9.2 combined | A-19 Brawler | Two PAB-250LR events, 0.2 and 1.5 m; conventional bomb events | Four ambiguous outcomes and one unresolved assignment in the old log |
| 0.9.3 combined | FS-12 | Flight controls and marker font initialized; NO-HOTAS 0.8.1 registered four original actions | No shot records in this session |
| 0.9.6 combined | FS-12, KR-67, SAH-46 | Two sessions, five aircraft activations, font initialized each time. NO-HOTAS 0.10.0 registered 11 GPD actions in each session. | No placements, settings saves or assignments. Game mode not established by these lines. |

Two keyboard overlaps were found on the 0.9.6 test installation: `F8`
with NO-Audio and CNO-EVIL, and `RightBracket` with CNO-EVIL minimap
zoom. Check the [controls](README.md#controls) before testing. The latest
Unity log also shows five `CameraTVState.UpdateState` exceptions around
mission teardown. No NO-GPD frames appear in those stacks; cause unknown.

## Single-player verification checklist

Record game and plugin versions, profile, aircraft, input device and log
for each run. Keep one log per run before restarting the game. Follow the
[flight procedure](README.md#single-player-flight-test) for the detailed steps.

1. Start with the installed combined profile. Check `NO-GPD profile` and
   the NO-HOTAS button list (11 GPD actions if installed). Open settings,
   change each view independently, discard, then save different values.
   Restart and check both settings and joystick bindings. Confirm the
   five menu buttons leave NO-GPD unchanged when the panel is closed.
2. With the FS-12, test TrackIR alignment, map pan and zoom, edge labels,
   placement timing, overlapping friendly units, hold selection, list rows,
   hidden-marker hit testing, native cues and immediate EOTS release.
   Check at 50%, 100% and 200% icon size. Repeat the FS-12 checks on
   vanilla, Aryx alone and CNO-EVIL alone with matching add-ons.
3. Repeat the T/A-30 PAB-80LR case first among the weapon regressions.
   Review IDs, native distance, optical refreshes and event offsets. Test
   mixed overlapping releases and inspect any lost or open shots using
   [FlightReport](README.md#flight-log-report).
4. Repeat on the A-19, Q-4D and Chicane. Record actual outcomes separately
   from assignments for laser, conventional, optical and Aryx-specific
   seekers in [the inventory](WEAPONS.md). Check unsupported weapons
   and native unit selection for regressions.

Before multiplayer work, document the tested combinations, resolve
reproducible single-player regressions and explicitly list remaining
untested combinations. A successful build alone cannot verify these checks.

## Target list implementation note

`TargetListSelector.AddItem` expects a `Unit`. `TargetListSelector_UnitItem`
reads unit state during setup and refresh. Use separate point rows in the
list UI and leave the game's unit collection unchanged. Handle the native
list clearing its container and verify repeated refreshes do not duplicate rows.
