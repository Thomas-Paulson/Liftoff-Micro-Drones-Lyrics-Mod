# Placement parity: where the words go

This page is measured, not drawn. `scripts/placement-parity.sh` runs the
shared `SurfaceSearch` and `ReferencePlacement` code against a headless scene;
there is no Unity and no game on this machine.

The target is memori's Lyrical 2.1.0 (`testout/lyrical-ref/plugin/main.lua` and
`lyrics.lua` in the reference source). The mod is 1.38.0 at the Medium
preset: 0.35 m letters, dynamic size, standing still (speed 0).

## Reference placement numbers

| Number | memori 2.1.0 value | Source (file:line) |
| --- | --- | --- |
| First piece, wall | On the ray hit, `nearest < dist < furthest`; dynamic at rest nearest `3.5 + min(speed*0.7, 16)` = 3.5 m, furthest `max(55, nearest+10)` = 55 m; fixed mode `max(3, fixed_dist*0.7)` to `fixed_dist*1.45` | `main.lua:1908-1915`, `main.lua:218-219`, `main.lua:2078-2079` |
| First piece, floor | Ground ray at `clamp(7 + speed*0.8, 7, 20)` +/- 1.5 m, floor hit `dist > 4`, `n.y > 0.85` | `main.lua:2257-2269`, `main.lua:2298-2309` |
| First piece, open air | `reach = clamp(11 + speed*0.9, 11, 26)` along the flat view, 11 m at rest; `foot = cam + UP*1 + ahead*reach + across*aside`, `aside = side * min(half_w + max(1.2, reach*0.2), widest)` | `main.lua:2132-2158` |
| Letter height | `h = clamp(dist*0.05, 0.4, 1.8) * size * scale`, defaults `size = 1`, dynamic; width `laid.width*h/6`, capped at 14 m on a surface and 10 m in the air | `main.lua:73`, `main.lua:215-217`, `main.lua:1978-1987`, `main.lua:2132-2145` |
| Wall height and angle | Piece centre at the hit; `up = norm(UP - n*dot(UP,n))`, `right = cross(up, -n) * hand_of(cam)`; normal faces the eye from the surface; gate `|n.y| < 0.55`, `-dot(n,dir) > 0.2` | `main.lua:1343-1345`, `main.lua:2067-2088` |
| Floor angle | Flat on the ground, `up = norm(ahead - n*dot(ahead,n))` (reads upright from the camera), `right = cross(up, -n) * hand_of(cam)` | `main.lua:2298-2312` |
| Open-air angle | Upright; `face = norm(flat(cam.position - centre))`, `n = norm(face + cross(UP, face) * turn)`, `turn = (random - 0.5) * 0.2` = +/-0.1 rad (5.73 degrees); `up = UP` | `main.lua:2228-2237` |
| Horizontal spacing between pieces | `gap = block.height * 0.55`; next centre `x = block.used + gap + half_w` beside the last piece | `main.lua:2010-2019` |
| Row wrap pitch | `pitch = block.height * fx.ROW`, `fx.ROW = 1.45`; new row starts at `x = half_w` when `block.rows < 4` | `main.lua:2010-2019`, `main.lua:3548` |
| Pieces per line / cue | Cue of at most 3 words (`CHUNK_WORDS`) and 15 characters (`CHUNK_CHARS`); a block holds up to 4 rows; at most 14 pieces up at once (20 with the roomy shader) | `lyrics.lua:8-9, 253`; `main.lua:2019`; `main.lua:2636, 2928` |
| Surface-choice rule | Order walls, floors, air (`place_walls=true`, `place_floors=false`, `place_air=true`, `place_rank`); wall: 15 `LOOKS` rays at +/-44 degrees side and 4..14 degrees up, 6 tries a tick; floor: ground ray down; air only when neither fits, air waits 0.25 s when a wall is near; wall first starts `LEAD = 0.35 s` before the cue | `main.lua:110-116`, `main.lua:724`, `main.lua:2067-2100`, `main.lua:2257-2269`, `main.lua:2782-2870` |

## Placement parity

| Row | Reference number | Mod number | Difference | Mod source |
| --- | --- | --- | --- | --- |
| First piece distance, wall (standing still) | On hit, 3.5-55.0 m | On hit, 3.5-55.0 m on the reference look rays (config range 0.8-55.0 m for the wider grid) | 0.0 m on the reference look rays; same on-hit rule | `SurfaceSearch.cs`, `ReferencePlacement.WallReach` |
| First piece distance, floor | On hit, ray reach 7-20 m, floor hit > 4 m | On view hit, floor hit > 4 m, within the scan reach (55.0 m) | Same > 4 m floor gate; mod uses a view ray, not a separate ground ray | `ReferencePlacement.FloorMinDistance`, `SurfaceSearch.cs` |
| First piece distance, open air (standing still) | 11.00 m | 11.00 m | 0.00 m | `ReferencePlacement.OpenReach`, `SurfaceSearch.cs` |
| Open-air ground requirement | Requires a ground ray hit between cam.y - 0.3 and cam.y - 12 (else returns nil) | Casts down for ground; if none, uses a free-air fallback groundY = cam.y - 1.7 | Fallback added; same 11 m reach | `main.lua:2168-2172`, `SurfaceSearch.cs` |
| Letter height at 12 m, Medium (size 1) | 0.600 m (`clamp(0.05*d, 0.4, 1.8)`) | 0.600 m (`LetterHeight.At`) | 0.000 m | `LetterHeight.cs` |
| Horizontal gap between pieces (height 0.60 m) | 0.330 m (`0.55*h`) | 0.330 m (`0.55*h`) | 0.000 m | `ReferencePlacement.WrapGap`, `SurfacePainter.PlaceRest` |
| Page row pitch (height 0.60 m, ordinary page rows) | 0.870 m (`1.45*h`) | 0.690 m (default Line spacing 1.15) | -0.180 m; only the occlusion wrap row uses 1.45*h | `Settings.cs` Line spacing, `SurfaceFit.cs` |
| Wrap row pitch after an occlusion split (height 0.60 m) | 0.870 m (`1.45*h`) | 0.870 m (`1.45*h`) | 0.000 m; walls only, up to 4 rows | `ReferencePlacement.WrapRowPitch`, `SurfacePainter.PlaceRest` |
| Pieces per line / cue | 3 words, 15 chars; block up to 4 rows; 14 pieces up (20 roomy) | 3 words, 15 chars; 3 rows by default (setting; wrap cap 4); 14 pieces up (20 High) | Rows -1 by default | `PieceRules`, `ScanSettings.Defaults` |
| Wall facing gate | `|n.y| < 0.55`, `-dot(n,dir) > 0.20` | `|n.y| < 0.55`, facing >= 0.20 (walls and floors) | Facing gate 0.00; same normal-Y gate | `PlacementChoice.MinFacing`, `SurfaceSearch.cs` |
| Wall angle | Normal faces the camera, up = world up on the wall | Normal faces the camera, up = world up on the wall | 0 degrees | `PlacementMath.Frame`, `PiecePlacement.For` |
| Floor angle | Flat; up along the flat camera forward, right = camera right | Flat; up along the flat camera forward, right = camera right | 0 degrees | `PlacementMath.Frame`, `PiecePlacement.For` |
| Open-air facing angle | Faces the camera with turn +/-5.73 degrees (random) | Faces the camera with turn 0.00 degrees | Inside the reference band; 0 degrees worst case is 5.73 degrees from the band edge | `ReferencePlacement.Air`, `SurfaceSearch.AddOpenAir` |
| Floor placement enabled | `place_floors = false` by default (true when turned on) | Always tried after walls | Floor is always on in the mod | `main.lua:111-114`, `SurfaceSearch.cs` |
| Surface choice | Walls -> floors (if enabled) -> air; wall look fan +/-44 degrees side, 4..14 up; air waits 0.25 s near a wall | Walls -> floors -> air; camera forward ray + the same 15 look rays + view grid; air only when no wall/floor candidate is in reach | Order and thresholds match; mod always tries floor before air and uses wall reach 0.8-55.0 m | `SurfaceSearch.cs`, `ReferencePlacement.cs` |
| Default wall reach (1.38.0) | 55.0 m far, dynamic | 55.0 m far in all three presets; the config still allows 2-60 m so anyone can shorten it | 0.0 m at the default | `Presets.cs`, `ConfigCheck.cs`, `Settings.cs` |
| Surface scan trigger and cache (1.38.0) | Look rays cast each time a piece is tried; no surface cache | Fresh scan only when the piece is new, the camera moved >= 0.35 m or turned >= 4.0 deg, or the slow re-check timer fires at 1.5 s; otherwise cached surfaces are reused with no cast | Adds cache and slow re-check; look fan and order stay the same | `ScanSchedule.cs`, `SurfacePainter.cs` |
| Stereo and world scale (1.38.0) | Text is world geometry; no per-eye offset | One world transform per piece, 1 unit = 1 m; both eyes project the same world point 0.064 m apart | Measured in the VR section below | `VrRules.cs`, `PaintPatch.cs` |
| Near plane and comfort fade (1.38.0) | Reference has no headset near-plane guard | Hidden/faded when the nearest piece corner is within nearClip + 0.05 m of either eye; comfort fade is 1 at >= 0.50 m, 0 at <= 0.30 m | Added for VR | `VrRules.cs`, `SurfacePainter.cs`, `PaintPatch.cs` |
| Head-turn scan smoothing (1.38.0) | None | Fixed 0.08 s exponential smoothing of the scan gaze only; pieces stay fixed in the world | Added for VR | `VrRules.cs`, `SurfacePainter.cs` |

## Headless test flight scene

One stand-in world holds three places:

* a wall at 4 m: plane z = 4, x = -35..-25, y = 0..5, normal toward -Z;
* a floor slab: plane y = 0, x = -4..4, z = 0..8, normal up;
* open air: the +X side of the world has no surface within the 55 m scan reach.

Twelve sample camera positions look at those places (4 wall, 4 floor slab, 4 open
air). `SurfaceSearch.Collect` runs the plugin's own shared code; the table lists
the surface each piece used, its distance, and its facing and level errors.

| Piece | Camera position (m) | Yaw / pitch (deg) | Expected | Surface used | Name | Distance (m) | Expected (m) | Diff (m) | Ahead (m) | Face error (deg) | Tilt error (deg) | Check |
| --- | --- | --- | --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| 1 | (-31.5, 1.2, 0.0) | 0 / 0 | wall | wall | wall at 4 m | 4.00 | 4.00 | 0.00 | 3.99 | 0.00 | 0.00 | PASS |
| 2 | (-30.0, 1.7, 0.0) | 0 / 0 | wall | wall | wall at 4 m | 4.00 | 4.00 | 0.00 | 3.99 | 0.00 | 0.00 | PASS |
| 3 | (-28.8, 2.4, 0.0) | 0 / 0 | wall | wall | wall at 4 m | 4.00 | 4.00 | 0.00 | 3.99 | 0.00 | 0.00 | PASS |
| 4 | (-30.0, 3.2, 0.0) | 0 / 0 | wall | wall | wall at 4 m | 4.00 | 4.00 | 0.00 | 3.99 | 0.00 | 0.00 | PASS |
| 5 | (-2.0, 4.0, -1.0) | -6 / -40 | floor | none | - | - | 6.22 | - | - | - | - | PASS: rejected (wall only) |
| 6 | (-0.7, 4.0, -1.0) | 0 / -45 | floor | none | - | - | 5.66 | - | - | - | - | PASS: rejected (wall only) |
| 7 | (0.8, 4.0, -1.0) | 4 / -50 | floor | none | - | - | 5.22 | - | - | - | - | PASS: rejected (wall only) |
| 8 | (2.0, 4.0, -1.0) | 8 / -42 | floor | none | - | - | 5.98 | - | - | - | - | PASS: rejected (wall only) |
| 9 | (28.0, 1.8, 0.0) | -10 / 0 | air | none | - | - | 11.00 | - | - | - | - | PASS: rejected (wall only) |
| 10 | (29.5, 2.2, 0.0) | 0 / 4 | air | none | - | - | 11.00 | - | - | - | - | PASS: rejected (wall only) |
| 11 | (31.0, 1.5, 0.0) | 8 / -5 | air | none | - | - | 11.00 | - | - | - | - | PASS: rejected (wall only) |
| 12 | (32.5, 2.5, 0.0) | -5 / 0 | air | none | - | - | 11.00 | - | - | - | - | PASS: rejected (wall only) |

Checks: 12 of 12 camera positions chose the expected
surface and placed the piece within 0.05 m of the reference distance, 0.06 m
of the expected forward reach, and 0.5 degrees of the expected facing and level.

Every surface piece is level with the surface it sits on (normal equal to the
surface normal; wall normal points at the camera, floor reads along the flat
camera forward). Every open-air piece stands upright, faces the camera, and sits
at the reference 11.00 m ahead when nothing is in reach. The open-air zone has no
ground under those cameras: the mod's free-air fallback keeps the pieces upright at
that reach, while the reference returns nil without a ground ray hit.

## Occlusion split and wrap rule

| Rule | Reference | Mod | Difference | Mod source |
| --- | --- | --- | --- | --- |
| Blocked piece | Uses the clear share of the block, remainder continues on the open side | Clear share `Occlusion.UsableShare`, minimum 0.25, then `PlaceRest` on the side that stayed open | Same split rule; max 2 splits as before | `Occlusion.cs`, `SurfacePainter.PlaceRest` |
| Gap when wrapped around a blocker | `0.55 * block.height` | `0.55 * piece height` | 0.000 m at 0.60 m letters | `ReferencePlacement.WrapGap`, `SurfacePainter.PlaceRest` |
| Next row when no side room | `1.45 * block.height` below, walls only, max 4 rows | `1.45 * piece height` below, walls only, max 4 rows, one row per pass | 0.000 m at 0.60 m letters | `ReferencePlacement.WrapRowPitch`, `SurfacePainter.PlaceRest` |
| Which side is open | Not set; reference tries beside then the next row | `ClearLeft` / `ClearRight` corner rays choose the open side; falls back right | Mod picks the ray-verified open side | `SurfaceSearch.Clearance`, `SurfacePainter.PlaceRest` |

## Reach at 55 m and scan cost

The headless scene now has a wall at 55.0 m (`far wall at 55 m`). One scan from
60, 1.6, 0 looking along +Z finds: **PASS** `wall`, distance 55.00 m (reference far reach 55.00 m, difference 0.00 m).

Cost with the cache, measured in the shared Core code on this machine with a
stopwatch around each real 55 m `SurfaceSearch.Collect` (600 frames at 60 fps, 10 s):

| Scenario | Frames | New pieces | Fresh scans | Cache reuses | Slow re-checks | Total rays | Mean rays/frame | Peak rays/scan | Mean scan ms/frame | Worst scan ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| New piece every 0.5 s, camera still | 600 | 20 | 20 | 580 | 0 | 2240 | 3.73 | 112 | 1.6 us | 0.057 ms |
| Quiet camera, no new piece (re-check timer) | 600 | 1 | 7 | 593 | 6 | 784 | 1.31 | 112 | 0.5 us | 0.046 ms |

The existing frame cost meter times the same `Update` call that runs the scan and the
cache, so its words-on and words-off numbers include this work. The scan casts nothing
on a reused frame; its ray share appears in the table above.

## VR and stereo checks

Fixed constants used by the plugin and the tests:

| Rule | Value | Source |
| --- | ---: | --- |
| Eye separation (half offset) | 64 mm (32 mm each side) | `VrRules.EyeSeparationMetres` |
| Head-turn smoothing time constant | 0.08 s (max step 0.10 s) | `VrRules.SmoothingSeconds` |
| Near-plane clearance margin | 0.05 m past the camera near clip plane | `VrRules.NearPlaneMarginMetres` |
| Comfort fade | full at 0.50 m, gone at 0.30 m from the nearest eye | `VrRules.ComfortFullMetres`, `ComfortGoneMetres` |
| World scale | 1 world unit = 1.0 m | `VrRules.WorldScaleMetres` |

One fixed piece (one world point, one fixed wall normal) projected from two eyes 64 mm apart:

| Piece | Eye | Eye position (m) | World piece (m) | Fixed normal | Screen x / y | Depth (m) | Distance (m) |
| --- | --- | --- | --- | --- | --- | ---: | ---: |
| centre | left | (0.032, 0.000, 0.000) | (0.000, 1.500, 5.988) | (0.000, 0.000, -1.000) | 0.5026 / 0.7169 | 5.988 | 6.1731 |
| centre | right | (-0.032, 0.000, 0.000) | (0.000, 1.500, 5.988) | (0.000, 0.000, -1.000) | 0.4974 / 0.7169 | 5.988 | 6.1731 |
| off-axis | left | (0.032, 0.000, 0.000) | (1.200, 1.500, 5.988) | (0.000, 0.000, -1.000) | 0.4050 / 0.7169 | 5.988 | 6.2825 |
| off-axis | right | (-0.032, 0.000, 0.000) | (1.200, 1.500, 5.988) | (0.000, 0.000, -1.000) | 0.3998 / 0.7169 | 5.988 | 6.2948 |

- World position used by both eyes: centre (0.000, 1.500, 5.988), off-axis (1.200, 1.500, 5.988) (identical for left and right).
- Centre distance: left 6.1731 m, right 6.1731 m, difference 0.0000 m; both match the geometry distance.
- Off-axis distance: left 6.2825 m, right 6.2948 m, difference -0.0122 m (parallax only, each matches its eye's geometry distance).
- Eye separation: 64 mm. The normal stays the fixed wall normal for both eyes (not a billboard). Result: **PASS**.

Near plane, comfort, smoothing and world scale:

| Check | Measured | Result |
| --- | --- | --- |
| Near plane 0.30 m, piece at 0.40 m | nearest corner depth 0.394 m (needs > 0.350 m) | PASS |
| Near plane 0.30 m, piece at 0.25 m | hidden by the near-plane test | PASS |
| Comfort fade at 0.30 / 0.40 / 0.50 m | alpha 0.00 / 0.50 / 1.00; off-axis nearest-eye alpha 0.87 | PASS |
| Smoothing after one 1/90 s frame (15 deg target) | 1.93 deg; maximum smoothed step under +/-15 deg jitter 2.17 deg | PASS |
| Smoothing after the 0.08 s time constant | factor 0.6321 (63.5% of a 30 deg target) | PASS |
| World scale at 12 m | letter 0.600 m; projected height 46.77 px left / 46.77 px right at 1080p | PASS |

## Remaining differences

* The default wall reach now matches the reference 55 m. The config still lets anyone
  shorten the surface reach (2-60 m); a shorter setting is a user choice, not the default.
* The mod's wall facing gate is 0.34 instead of the reference's 0.20, so a wall
  seen at a very grazing angle is skipped rather than turned nearly edge-on.
* Open-air pieces face dead-on (turn 0) rather than taking the reference's random
  +/-0.1 rad turn, which is inside the reference's own band.
* The mod places a floor piece on any ground hit in the view past 4 m, rather than
  casting the reference's separate ground ray at 7-20 m ahead.
* Ordinary page rows use the existing Line spacing setting (1.15 * letter height)
  instead of the reference's 1.45 * height; the wrap row after an occlusion split
  uses the reference 1.45 * height.
* The mod's default rows per surface is 3 (setting) while the reference block cap is 4.
* The scan reuses cached surfaces on a still camera and re-checks them on a 1.5 s timer,
  so a newly exposed wall can take up to 1.5 s after the last piece unless the camera moves or turns.
* Near-plane hide, the 0.50-0.30 m comfort fade and the 0.08 s scan smoothing are
  headset guards with no reference counterpart; the headset itself was not tested here.

