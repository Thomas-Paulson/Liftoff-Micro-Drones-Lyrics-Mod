# Sign styles (1.161.26)

This note describes the five 3D sign styles added beside the current `Neon` look.
It is a design note for the repository and is not part of the release zip.

The default is still `Neon`. Nothing changes for a player until they pick another
style in the companion app list `Sign style (default Neon):` (or set the config key
`Sign style (Neon, Rooftop, Industrial, Marquee or Bracket)` in section `4 - Look`,
or send `sign_style` in the control protocol). A bad or missing value falls back to
`Neon`. `F6` keeps the old word styles.

All numbers below are offline numbers from the same `LiftoffLyrics.Core` code the
game runs. The full table is written to `testout/sign-styles.txt` by the offline
suite. The renders and numbers are offline; the game look was checked in an interactive preview.

Render previews can be regenerated on demand from the real geometry and texture code
by `tools/SignRender` and `tools/render-sign-styles.py`. Generated preview images are
not kept in the repository.

## Why these four styles

- `Rooftop` is the roof sign example: a big sign standing on a roof. It has the most
  structure around the letters, so it reads as a real sign object from far away
  (frame, legs, feet) and up close (lattice ties, bolts, boards).
- `Industrial` is the common channel-letter sign on a building wall. It shows
  letter depth best: deep returns, a trim lip, a backplate and a lit tube inside,
  so it reads as a different object from neon tubes and from a scaffold.
- `Marquee` is the vintage bulb sign. Its metal can and bulb rows give a warm,
  hand-made look that is clearly unlike every line-based style.
- `Bracket` is the current neon idea built as a real object: thick glossy glass
  tubes with electrode ends, wall arm, clips, transformer box and cable. It bridges
  the old look and the new physical set.
- `Painted` (1.159.0) is one thick extruded metal letter, taken from the
  Blender reference letter: weathered blue paint on the shell, a raised painted
  rim around the original letter and an off-white plastic face inside it (1.161.0).
  See its own section below.
- `Neon` stays as it is today, as the default and the fallback.

## How each one is built

All geometry is real and closed: boxes, beams, cylinders, rings, extruded glyph
contours, bolted plates. No flat quad pretends to be a thick sign. The wall plane
is z = 0 and +Z points to the player, so every sign stands upright facing the
player. The text is never mirrored. Nothing moves.

Every sign is built inside the same layout box as the neon word: same width, same
cap height, same letter cells, same baseline. Placement, timing, emphasis words,
most recent colour, wrap and F6 therefore work unchanged. Emphasis and colour tint
the letter faces or tubes of the active style. The bigger `Painted` letters (0.90 of
the box height) are centred in the box, so their ascenders and descenders lean a
little past it, the same way the outline word styles do.

A sign-object style renders the same finished object with every word style: the
word style only chooses whether words show (`Off` hides them). `Neon` sign style is
the unchanged font look and still uses the word style for its tube, box and metal
shapes.

| Style | Parts (z stack as a share of letter height h) | Textures |
| --- | --- | --- |
| `Rooftop` | Painted steel back board 0.125-0.165h; letter returns and face to 0.215h; steel tube legs from below the box to the top rail, feet plates, horizontal rails, diagonal lattice braces, bolted mounting plates and bolts; shadow board behind | Steel, Paint, Rust, Face |
| `Industrial` | Backplate 0.035-0.065h; deep letter returns to 0.285h; trim lip at 0.302h; dark acrylic face at 0.272h; inner lit tube at 0.305h with standoff cans; shadow | Metal, Rust, Acrylic, Face |
| `Marquee` | Metal can side walls 0.020-0.140h; painted rim at 0.170h; inner board at 0.160h; three rows of bulbs with sockets in each letter cell; shadow | Paint, Rust, Steel, Face |
| `Bracket` | Wall arm 0.060-0.115h; clips; transformer box and cable; thick glass tube at 0.220h with electrode caps; gas core tube inside; glow halo behind | Steel, Paint, Rust, Acrylic, Face |
| `Painted` | Closed back face at 0.010h; glyph outline offset outward 0.045h for the painted shell; outer wall to 0.156h; chamfer 0.014h to raised rim at 0.180h; flat rim from the offset outline inward to the original letter at 0.180h; inner rim wall down to the original letter as the plastic face at 0.126h | WornBlue, Face |

Textures are generated in code at startup (128x128 RGBA32, deterministic seed, no
downloads, no baked lighting into textures). Six textures in total: Steel, Paint,
Rust, Acrylic, Face and WornBlue (chipped blue paint for Painted). They are
uploaded once per scene and shared by every sign and every style.

## Performance budget

Target: several lyric words on screen at once.

- Parts per base sign: up to 7 meshes (lit, metal, paint, detail, shadow; Bracket
  adds glass and halo). The bright layer adds 1 part for Rooftop, Industrial and
  Marquee and 3 for Bracket (gas, glass, halo), with no frame on the bright layer.
- Materials per sign: 7 materials, all shared shaders. Textures: 6 x 64 KB = 384 KB
  (about 490 KB with mipmaps), one upload per scene.
- Painted is the lightest sign: 2 parts per sign (the lit plastic face and the
  painted shell) and 2 draw calls plus the bright layer.
- Draw calls per sign: Neon 5-9 as before; Rooftop/Industrial/Marquee base 4-7 plus
  1 bright; Bracket base 5-7 plus 3 bright. Twelve signs on screen at once is about
  84 to 120 draw calls.
- Glyph geometry is cached per font, style, letter and level, and shared by every
  word. A word is built once and reused.
- Triangles at 0.35 m word height (base sign, after the 1.158.0 hero detail):
  - `HELLO WORLD` (10 letters): Rooftop 4376 Close (Mid 4376) / 1484 Far;
    Industrial 5900 Close / 3351 Mid / 768 Far; Marquee 11304 Close / 3536 Mid /
    1317 Far; Bracket 6148 Close / 4781 Mid / 3293 Far.
  - `Flying through the night` (21 letters): Rooftop 7103 Close / 2270 Far;
    Industrial 11370 Close / 8055 Mid / 1806 Far; Marquee 17093 Close / 5891 Mid /
    2342 Far; Bracket 14876 Close / 11408 Mid / 8036 Far.
  - Painted: `HELLO WORLD` (10 letters) 3378 Close / 2700 Mid / 1248 Far;
    `Flying through the night` (21 letters) 8946 Close / 4364 Mid / 3232 Far.
  - Fifteen Mid signs (three of each physical style, `HELLO WORLD`) use 56 256
    triangles, under the 80 000 target. The longest test line at Close stays under
    20 000 triangles in every style.
  - The current Neon font sign is 5960 triangles for `HELLO WORLD` Close and 10512
    for the 21-letter line, so the new styles stay in the same range.
- LOD: three distance levels (Close, Mid, Far). Far levels use fewer bulb and tube
  sides, fewer rings, drop sockets, bolts, inner tube and lip detail, and coarsen
  the outline until the word fits its budget. Width, height, letter cells and
  placement never change. An adaptive outline walk picks the coarsest curve
  quality that fits the budget, using the whole word so base and bright layers
  match.

## Hero detail (1.158.0)

The small parts that read at arm's length are real closed geometry at Close, and
the cheaper ones stay at Mid. Far drops all of them, so the Far triangle counts
did not change from 1.157.1.

- `Rooftop`: hex washers under every board bolt and foot bolt, thicker foot plates
  (0.032 h tall, 0.205 h deep), and raised weld beads at the leg-to-foot,
  leg-to-top-rail and mid-rail joints.
- `Industrial`: round standoff tube sockets behind the inner tube (three per
  letter), rivets along the top and bottom backplate edges, and rivets on the
  trim lip.
- `Marquee`: a wider base cup with a front lip under every bulb at Close, bare
  rusty steel strips along the chipped paint edge of the rim, and rim screws.
- `Bracket`: the cable sags in a six-segment curve at Close (four at Mid) instead
  of two straight pieces, thick glass collars sit at the tube ends at Close, each
  wall plate has three more screws and a weld bead at the arm joint.
- `Neon` is unchanged.

The Marquee Close budget is a little higher (1600 + 780 per letter) because of
the bulb cups; half of that is the base. The Mid and Far budgets are unchanged.
`SignStyleDetailCheck` proves the detail counts, the Far drop and the budgets.

## Painted letter (1.159.0, outward rim 1.161.0, fitted UVs and larger letters 2026-12-23)

Letter size is 0.90 of the word box height (was 0.76, then 0.70), centred with the
font's ascender and descender so those edges lean slightly past the box like the
outline styles. The painted rim keeps its full width except on narrow punctuation,
where it shrinks only enough to stay inside the glyph's own advance cell.

The `WornBlue` texture is fitted to each actual letter shell, not projected as one
world-scale sheet cut for the reference letter S: flat faces and the rim use the
shell's own X/Y bounds, and walls and chamfers use contour arc and shell depth. Every
narrow or wide letter gets one full texture tile.

Built from the Blender reference `text prev.obj` (letter S,
height 0.770, painted shell width 0.456, white face width 0.386, depth 0.139 =
0.18 h, raised rim, face dropped 0.042 = 0.055 h below the rim): take the glyph,
offset the curve outward, extrude the offset shape to the full height, then
extrude the original letter a little less and give the inner face its second
material. One thick extruded letter per glyph:

- Painted shell (`Paint` mesh, `WornBlue` texture): closed back face at 0.010 h,
  the glyph contour offset outward by 0.045 h (shrunk only to keep narrow
  punctuation inside its advance cell), vertical outer side walls to
  0.156 h, a small chamfer of 0.014 h up to the raised flat rim at 0.180 h, the
  flat rim from the offset outline inward to the original letter, then the inner
  rim wall that drops down to the face at 0.126 h. All walls are real ring
  geometry with outward, up and inward normals. Holes shrink by at most a share
  of their inradius so they stay open; narrow notches and loops are cleaned so
  no contour crosses itself.
- Plastic face (`Lit` mesh, shared `Face` texture): the ORIGINAL glyph outline as
  one flat face at 0.126 h, facing the player, so the letter keeps its real
  shape and the painted rim shows around every side. It takes the lyric colour,
  emphasis and most recent colour.
- Levels: Close keeps the chamfer, rim and inner rim wall; Mid skips the chamfer
  and keeps the rim and inner wall; Far is a closed wall at the offset outline,
  a flat rim ring and the original face at rim height. The adaptive outline walk
  picks the coarsest curve that fits the word budget, the same way as the other
  styles.

`SignStylePaintedCheck` proves the depth profile, the closed back, the rim, the
chamfer width on every glyph, the chamfer drop at Mid, the flat Far, the
original face in the lit mesh, the outward rim for all 74 testable glyphs
(letters, digits and punctuation, holes open, no crossings, inside the box), the
WornBlue texture content, the budgets and the style switch isolation.

## What the offline checks prove

`SignStyleCheck` (in the offline suite) checks for every style:

- names, strict parse and fallback to `Neon`; default unchanged; F6 unchanged;
- geometry builds for one letter and for long words at Close, Mid and Far;
- every part stays inside the placement box (Painted ascenders and descenders
  may lean up to 7% of the cap height past it, centred); base and bright layers
  do not overlap the next word or each other's cells;
- no degenerate triangles, unit normals, finite UVs, every triangle faces out and
  flat glow and shadow faces point straight at the player;
- triangle counts stay within budget;
- textures are generated with real variation and in range;
- config, control protocol, companion app and runtime wiring.

## Distance read (1.160.0)

The offline numbers below come from `SignStyleDistanceCheck` and `testout/sign-styles.txt`.

- `Neon`: the bright gas core is 0.70 of the glass radius (was 0.60) and sits 0.24 of
  the radius toward the viewer (was 0.22), still fully inside the faceted glass at 3, 4
  and 5 sides. From the side the gas front reaches 0.85 to 0.94 of the radius in front
  of the tube centre (was 0.74 to 0.82) and the gas depth is 1.21 to 1.40 of the radius
  (was 1.04 to 1.20), so an angle view shows a round tube.
  The Close triangle count is unchanged: 5960 for `HELLO WORLD`, 10512 for the long line.
  Far keeps the glass and gas tube with 3 sides (3576 triangles for `HELLO WORLD`).
- `Marquee`: letter bulb radius is 0.040 of the cap height (was 0.027), border bulb
  radius 0.038 (was 0.026) and the dome is 0.95 of the radius (was 0.86). A letter bulb
  is 13 % of the letter height, up from 9 %. The bulb grid, bulb count (205 for
  `HELLO WORLD`) and all triangle counts are unchanged: Close 11304, Mid 3536, Far 1317.
  Far keeps every lit bulb and drops the cups, edge strips, screws and corner rivets.
  Far lit bulb front area for `HELLO WORLD` is 0.079 m2. The bulb tips stand 0.016 m
  in front of the letter board, so they also read from the side.
- Far readability and detail drop, all styles: the 1.158.0 hero parts are absent at Far
  (counters zero), the frame or shell spans at least 95 % of the word width, and the lit
  front area per letter stays above the threshold in the check. Far triangle counts did
  not grow: Rooftop 1484, Industrial 768, Marquee 1317, Bracket 3293, Painted 1248 for
  `HELLO WORLD`; long line 2270, 1806, 2342, 8036, 3232.
- No pop: Close, Mid and Far give the same width, box and letter cells for every style
  and test letter. The largest visible depth change between levels is 0.7 % of the cap
  height (Industrial); the other styles change by 0.9 % or less.

## 1.161.5 updates

- No look changes from 1.161.4. Words, the six sign styles, colours, placement and timing are unchanged.
- Frame pacing pass: cached phrase character offsets, cheaper 1 s stage budget line, offsets reload reuses its file stamp object, and the 1 s diagnostic log line in the placement loop is removed. See `CHANGELOG.md`.

## 1.161.4 updates

- No look changes from 1.161.3. Words, the six sign styles, colours, placement and timing are unchanged.

## 1.161.3 updates

- No look changes from 1.161.2. Words, the six sign styles, colours, placement and timing are unchanged.
- Offline checks only for Rooftop edges and very short or long words, Painted very long words and mixed letter heights, and the AI emphasis cache path. See `CHANGELOG.md`.

## 1.161.1 updates

- `Rooftop` placement: a `Rooftop` sign may stand only on the floor. Its posts and
  feet sit flat on the floor, the letter faces stand at 90 degrees to the floor
  (upright, facing the player), and it is never placed on a wall or in the air. If
  there is no valid floor spot near the player, the cue is skipped with one plain
  log line: `Rooftop skipped: no valid floor spot near the player`.
- `Rooftop` frame: one proper framed board per word with a steel border, visible
  posts with feet and base plates on the floor, lower X cross-braces, corner and
  mid bolts with washers, inner worn strips and real board edge depth.
- Other styles: `Industrial` gets steel backplate edge trims with side bracket
  tabs and bolts; `Bracket` gets standoff sockets behind the tubes and arm edge
  trims; `Marquee` is unchanged. All detail is static and calm.
- `Painted` UVs: one texture tile fits each actual glyph shell, with flat faces mapped
  by the shell's X/Y bounds and walls and chamfers by contour arc and shell depth, so
  narrow and wide letters no longer show a slice cut for the reference S. The `WornBlue`
  grain stays isotropic. `PaintedUvCheck` checks the full-tile fit on narrow and wide
  letters and at several sign sizes.
- All six styles stay; none was dropped. `Neon` remains the default and F6 is
  unchanged.

## What still needs an in-game check

- How each style looks and reads in the real game: size, colours, brightness
  under scene light, and whether the styles read as different at distance.
- Real frame rate with several signs on screen (the numbers here are triangle,
  material and draw call budgets, not a frame time measured in game).
- Emphasis colour, most recent colour and wrap with each style in the game.
- Whether any style should become the future default. The styles are approved
  for main and the default stays `Neon`.
