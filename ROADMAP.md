# NO-GPD development order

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

## Target list implementation note

`TargetListSelector.AddItem` expects a `Unit`. `TargetListSelector_UnitItem`
reads unit state during setup and refresh. Use separate point rows in the
list UI and leave the game's unit collection unchanged. Handle the native
list clearing its container and verify repeated refreshes do not duplicate rows.
