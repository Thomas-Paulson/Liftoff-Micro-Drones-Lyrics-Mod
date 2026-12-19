# Sign styles (1.157.0)

This note describes the four 3D sign styles added beside the current `Neon` look.
It is a design note for the repository and is not part of the release zip.

The default is still `Neon`. Nothing changes for a player until they pick another
style in the companion app list `Sign style (default Neon):` (or set the config key
`Sign style (Neon, Rooftop, Industrial, Marquee or Bracket)` in section `4 - Look`,
or send `sign_style` in the control protocol). A bad or missing value falls back to
`Neon`. `F6` keeps the old word styles.

All numbers below are offline numbers from the same `LiftoffLyrics.Core` code the
game runs. The full table is written to `testout/sign-styles.txt` by the offline
suite. Game look and frame rate in VR are not yet tested in game.

Preview renders live in `docs/renders/` (wireframe and shaded, front and 45 degrees,
`HELLO WORLD` and a longer line, same light for all styles). They are painted
from the real geometry and texture code by `tools/SignRender` and
`tools/render-sign-styles.py`.

## Why these four styles

- `Rooftop` is Thomas's example: a big sign standing on a roof. It has the most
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
- `Neon` stays as it is today, as the default and the fallback.

## How each one is built

All geometry is real and closed: boxes, beams, cylinders, rings, extruded glyph
contours, bolted plates. No flat quad pretends to be a thick sign. The wall plane
is z = 0 and +Z points to the player, so every sign stands upright facing the
player. The text is never mirrored. Nothing moves.

Every sign is built inside the same layout box as the neon word: same width, same
cap height, same letter cells, same baseline. Placement, timing, emphasis words,
most recent colour, wrap and F6 therefore work unchanged. Emphasis and colour tint
the letter faces or tubes of the active style.

| Style | Parts (z stack as a share of letter height h) | Textures |
| --- | --- | --- |
| `Rooftop` | Painted steel back board 0.125-0.165h; letter returns and face to 0.215h; steel tube legs from below the box to the top rail, feet plates, horizontal rails, diagonal lattice braces, bolted mounting plates and bolts; shadow board behind | Steel, Paint, Rust, Face |
| `Industrial` | Backplate 0.035-0.065h; deep letter returns to 0.285h; trim lip at 0.302h; dark acrylic face at 0.272h; inner lit tube at 0.305h with standoff cans; shadow | Metal, Rust, Acrylic, Face |
| `Marquee` | Metal can side walls 0.020-0.140h; painted rim at 0.170h; inner board at 0.160h; three rows of bulbs with sockets in each letter cell; shadow | Paint, Rust, Steel, Face |
| `Bracket` | Wall arm 0.060-0.115h; clips; transformer box and cable; thick glass tube at 0.220h with electrode caps; gas core tube inside; glow halo behind | Steel, Paint, Rust, Acrylic, Face |

Textures are generated in code at startup (128x128 RGBA32, deterministic seed, no
downloads, no baked lighting into textures). Five textures in total: Steel, Paint,
Rust, Acrylic and Face. They are uploaded once per scene and shared by every sign
and every style.

## Performance budget

Target: VR on Quest 3 with several lyric words on screen.

- Parts per base sign: up to 7 meshes (lit, metal, paint, detail, shadow; Bracket
  adds glass and halo). The bright layer adds 1 part for Rooftop, Industrial and
  Marquee and 3 for Bracket (gas, glass, halo), with no frame on the bright layer.
- Materials per sign: 7 materials, all shared shaders. Textures: 5 x 64 KB = 320 KB
  (about 426 KB with mipmaps), one upload per scene.
- Draw calls per sign: Neon 5-9 as before; Rooftop/Industrial/Marquee base 4-7 plus
  1 bright; Bracket base 5-7 plus 3 bright. Twelve signs on screen at once is about
  84 to 120 draw calls.
- Glyph geometry is cached per font, style, letter and level, and shared by every
  word. A word is built once and reused.
- Triangles at 0.35 m word height (base sign):
  - `HELLO WORLD` (10 letters): Rooftop 3224 Close / 1484 Far; Industrial 4352
    Close / 768 Far; Marquee 5891 Mid / 2342 Far; Bracket 5650 Close / 3293 Far.
  - `Flying through the night` (21 letters): Rooftop 5159 Close / 2270 Far;
    Industrial 8472 Close / 1806 Far; Bracket 14021 Close / 8036 Far.
  - Twelve signs at Mid are roughly 40 000 to 60 000 triangles.
  - The current Neon font sign is 5960 triangles for `HELLO WORLD` Close and 10512
    for the 21-letter line, so the new styles stay in the same range.
- LOD: three distance levels (Close, Mid, Far). Far levels use fewer bulb and tube
  sides, fewer rings, drop sockets, bolts, inner tube and lip detail, and coarsen
  the outline until the word fits its budget. Width, height, letter cells and
  placement never change. An adaptive outline walk picks the coarsest curve
  quality that fits the budget, using the whole word so base and bright layers
  match.

## What the offline checks prove

`SignStyleCheck` (in the offline suite) checks for every style:

- names, strict parse and fallback to `Neon`; default unchanged; F6 unchanged;
- geometry builds for one letter and for long words at Close, Mid and Far;
- every part stays inside the placement box; base and bright layers do not
  overlap the next word or each other's cells;
- no degenerate triangles, unit normals, finite UVs, every triangle faces out and
  flat glow and shadow faces point straight at the player;
- triangle counts stay within budget;
- textures are generated with real variation and in range;
- config, control protocol, companion app and runtime wiring.

## What still needs Thomas in game

- How each style looks and reads in the real game and in VR: size, colours, brightness
  under scene light, and whether the four styles read as different at distance.
- Real frame rate with several signs on a Quest 3 (the numbers here are triangle,
  material and draw call budgets, not a frame time measured on the headset).
- Emphasis colour, most recent colour and wrap with each style in the game.
- Whether any style should become the future default. The default stays `Neon`
  until Thomas approves.
