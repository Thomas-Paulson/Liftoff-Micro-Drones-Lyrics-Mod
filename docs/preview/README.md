# Offline previews (1.2.0 to 1.27.0)

These images come from the plugin's own code, not from a drawing guess: the same surface
search and scoring, the same word fitting, the same text frame (the angle of the words on
the surface), the same line colours and the same dark outline. They are seen by a 90 degree
monoscopic camera, the same picture to both eyes, at 1920 x 1080.

| Image | What it shows |
| --- | --- |
| `two-walls.png` | one lyric line fills a wall, then carries on to the next wall |
| `spread.png` | several surfaces carry words at the same time, left, middle and right |
| `low-pass.png` | a low, fast pass 1 m off the ground |
| `after-turn.png` | straight after a hard 90 degree turn: the old words are behind the drone |
| `midair-gate-8m.png` | the midair gates, the nearest at 8 m |

`numbers.txt` in this folder lists the exact numbers: word height, row height, block width,
the gap in the gates, distances, colours, and the word height on screen in pixels.

## The three 1.6.0 proof pictures

These three use the plugin's preset table (`src/LiftoffLyrics.Core/Presets.cs`) for every
size, so no number is typed twice. Each one carries a caption in the picture that says it is
drawn from the numbers, not captured in the game.

| Image | What it shows |
| --- | --- |
| `wall-closeup.png` | a brick wall 3.3 m away with one lyric line at Medium size, 0.40 m letters |
| `gate-at-speed.png` | the Large gate: 0.75 m words, a clear 2.6 m hole, one gate every 0.68 s at 25 m/s |
| `large-preset.png` | the Large preset down a street: 0.60 m size, 0.8-55 m search, 14 surfaces; letters 0.86 m at 10 m and 1.11 m at 13 m |

`numbers-proof.txt` lists the preset numbers behind them: the size setting, the letter and
row heights at the pictured distances, the gate panel and hole, the letter height in pixels,
and the seconds between gates at 25 m/s.

Real in these three: the preset sizes, the surface search and score, the word fitting, the
text angle, the gate layout and the projection. Stand-in: the flat walls, the brick and road
textures, and the font (Archivo Black instead of TextMeshPro).

## The three 1.7.0 neon pictures

The neon pictures use the plugin's own stroke table (`src/LiftoffLyrics/NeonGlyphs.txt`),
its typesetter, the tube curl and the mounting code, so every letter in them is the glass
the mod would build: no glyph texture, no font.

| Image | What it shows |
| --- | --- |
| `neon-wall.png` | one lyric line as a neon sign on a brick wall, 0.40 m letters, 10 mm tubes |
| `neon-gates.png` | the gates with each column hung from a top bar |
| `neon-night.png` | the same kind of sign in a dark room: brighter, cooler glass and a wider halo |

Real in these three: the letter shapes, the tube paths and their curled ends, the tube
radius, the standoff, the sign size, the line colour and the placement of the sign on the
surface. There is no backing plate or hardware: the glass and its halo are the sign.

Stand-in: the glow itself (a blurred halo and a hot core drawn by the renderer), the scene
light reading (`night` and `warmth` are fixed values in the picture, not read from a level),
and the walls and textures.

## The 1.8.0 placement picture

| Image | What it shows |
| --- | --- |
| `neon-placement.png` | a gate 7 m ahead carrying one line, and the next line on the wall behind it, above the gate and clear of the doorway |

Real in it: the gate layout and the gate words, the wall block and its rows, the neon
geometry of both, and the rule that the block keeps clear of the opening. The wall and the
gate positions are drawn to show the placement rules; they are not a scan of a real level.

## The four 1.9.0 pictures

These share one wall, one camera and one light, so the three styles can be compared, and the
last one shows the new glow.

| Image | What it shows |
| --- | --- |
| `style-block.png` | the line as painted blocks, the look of 1.5.0; the TextMeshPro glow is drawn separately in `text-effects.png`, because this renderer has no shader |
| `neon-style.png` | the same line as a neon sign, in a bright room: tight halo, no blob |
| `neon-led.png` | the same line as a LED matrix board: lit dots, frame, brackets |
| `neon-reflection.png` | a neon sign and the dim, stretched glow on the floor under it |

Real in them: the dot grid and its spacing (7 dots per cap height, from the same stroke
table), the panel, frame and bracket sizes, the tube paths, and every patch of the
reflection (its centre, its size, its stretch and its fade come from `ReflectionPlanner`).

Stand-in: the glow and the halo are blurred passes drawn by the renderer, the dot brightness
is a fixed gain, and the scene is flat panels. The positions of signs, words and patches are
drawn, not captured.

## The 1.27.0 text effects picture

| Image | What it shows |
| --- | --- |
| `text-effects.png` | painted letters with the default letter glow, then the same line with the top-down gradient, the per-letter colour offset and the slow cycle |

Real in it: the line colour, the top gain 1.30 and bottom gain 0.62, the 0.06 hue step per letter, and the 12.5 s cycle, all from `src/LiftoffLyrics.Core/TextFx.cs`. Stand-in: the glow is a blurred shape drawn here, not the TextMeshPro shader; the wall and font are drawings. The game's A and O counters are the real test, which is why the picture uses both.

## The three 1.23.0 highlight pictures

One phrase on one wall, at three song times. The word times come from the plugin's own
`PhrasePlan`. Each picture has two objects: the whole phrase as a dim base, and the fully
lit words as a second neon sign 12 mm in front of it. That is the split the plugin makes.

| Image | What it shows |
| --- | --- |
| `highlight-dim.png` | the whole phrase dim; the first word is a separate bright object |
| `highlight-half.png` | the first half of the words are bright, the rest are still dim |
| `highlight-all.png` | every word is bright, over the dim base |

A 1.27.0 neon sign draws its outer halo from one generated texture (128, or 256 at High)
and one quad per letter, with a soft shadow and a thin depth copy behind the glass; a write
or highlight still moves one character at a time. The pictures still draw the halo as a
renderer blur, not as that texture: the exact curve, the texel grid and the quad size are
tested in `HaloTexturePlan.cs` and shown in `docs/reference-lyrical.md`.

These are **drawn from the plugin's numbers and geometry, not captured in the game**. The
bright sign is a second object in the plugin too, not a vertex colour on the base. The base
is drawn at 0.42 of the line colour here so the split is easy to see; the plugin's glass
keeps the 0.75 dim setting and its halo 0.55. The 12 mm gap is drawn at its real size.

Regenerate them:

```
dotnet run --project src/LiftoffLyrics.Preview
python tools/render-previews.py  # the block pictures
python tools/render-neon.py     # the neon, LED and highlight pictures, needs Pillow
```

## What is real in these images

* The surface search: the ray fan, the samples, and the score that picks a surface.
* The text frame on every surface, including the rule that stops the words being mirrored.
* Which words go on which surface, the row breaks, the reading order and the leftovers.
* Sizes in metres: word height, rows, block width, panel width, the centre hole.
* The projection: 90 degrees across, 58.7 degrees up and down, 1920 x 1080.
* The line colour and the room-light tone.
* The dark outline. There is no second copy behind the words.

## What is a stand-in

* The level. Brick, concrete, decking, a shop front, a billboard and a far block are drawn
  by the renderer from flat panels. The Liftoff levels are not flat like this.
* The letters. They are drawn with a wide black font (Archivo Black, in `tools/fonts/`) and
  stretched to the box the plugin measured. In the game the font is TextMeshPro with the
  game font or Arial Black.
* Light and haze are simple rules of thumb, not a rendering engine.
* The thin white numbers and captions in the corner are part of the picture, not of the mod.

## Regenerate them

```
dotnet run --project src/LiftoffLyrics.Preview
python tools/render-previews.py     # needs OpenCV (cv2), numpy and Pillow
```

The first command writes `layout-*.json` and `numbers.txt` (geometry and numbers only).
The second command paints the pictures from those files.
