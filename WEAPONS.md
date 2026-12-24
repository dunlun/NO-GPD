# NO-GPD 0.9.2 weapon audit

Static inspection of the local game and Aryx Weapons Pack 1.1.4 with
CNO-EVIL 1.1.9. The 89 game and 30 Aryx `WeaponInfo` records include
equipment and cargo. The tables count distinct projectile prefabs carrying
`Missile` components: 44 game and 19 Aryx. The same display name can have
two definitions. A prefab does not establish player loadout availability.
Results are not in-flight accuracy measurements.

## Point assignment paths

| Class | Game | Aryx | Result |
|---|---|---|---|
| Optical glide bombs | PAB-80LR, PAB-250LR, GBM-500LR | PGM-400LR, P3KLR (PAB-3000LR) | Refresh cached timing on assignment and during native slow updates. |
| Optical missiles and other optical projectiles | AGM-48, AGM-68, Eyeball Mk.II, ATP-1, Tusko-B (HE), AT-145 | AGM-27 Pyre | Same timing path as the optical glide bombs. |
| Laser rockets | AGR-18, AGR-24 | AGR-37 | Accept a tracked point in the native timing block. No synthetic laser lock. Native drift and laser acquisition still apply. |
| Conventional bomb seeker | PAB-125HD, PAB-125, PAB-250, GPO-500, GPO-2P, CBO-400, Demolition Bomb | CBO-400 | Already refreshes from `knownPos` independently of a unit. Native fuses and payload behavior remain active. |
| Cruise | — | AGM-76 Atlatl | Existing Aryx-specific adapter, separate from ordinary optical seekers. |
| Inertial | — | HSM-750 Starfall | Existing Aryx adapter sets the point and datalink origin. Its own phase logic supplies subsequent aimpoints. |

These are 25 definitions. The mod also requires the local player's matching
station, an eligible single-player release and no native target. A unit
selection retains normal game behavior. Neither point timing hook creates
a unit or changes the game's destruction checks. CNO-EVIL patches seeker
initialization and tracking; actual interactions require combined-profile
testing.

## Vanilla behavior / excluded

| Class | Game | Aryx |
|---|---|---|
| Infrared | MMR-S3, IRM-S2, IRM-S1 | MRM-S4, IRM-S5 |
| Active and semi-active radar | AAM-29, AAM-36, NL-98, RAM-45, R9 | — |
| Anti-radiation | ARAD-116, ARAD-45 | ARAD-45 |
| Interceptor | — | R-100N |
| Other cruise seekers | ASHM-300, AGM-99, ALM-C450 | AGM-111 |
| Ballistic | TBM HE | — |
| Shells | MLRS R, 76 mm, 127 mm, 155 mm guided shells | — |
| Nuclear flag | GPO-N (1.5 kt and 250 kt), AIR-2, TBM 20kt, ALND-4 | Tusko_N, GSB-N, HSM-N |
| Secondary payloads and tanks | GS25 | TIOD, TNK (450, 1200, 2000 kg) |
| Special | Two `???` UFO projectiles | — |

These are 38 definitions. Aryx also references an external projectile in
its ASD-16 and GS25 records; these references are excluded and were not
counted as additional local prefabs. No `OpticalSeekerHighDrag` prefab was
found; the installed PAB-125HD uses `OpticalSeekerBomb`.

## Verification

Build checks inspect the native distance/time method, both unit-presence
tests and the conventional bomb refresh. Standalone tests check the weapon
codes and remove timing associations after detonation, expiry or object reuse.
For flight tests compare the same point with each profile and keep the
`Point station`, `Local release`, `Assigned`, `native distance` (optical only)
and detonation lines. `delta XYZ` is the world-space offset with Y vertical;
airburst, payload separation and detonation are not necessarily ground impacts.
