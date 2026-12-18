# Look parity: built-in text and the shader bundle

This page is measured, not drawn. This machine has no Unity and no game, so it
cannot render either path. `scripts/look-parity.sh` derives piece geometry from
the shared `PiecePlacement` and `PhrasePlan.WidthOf` code, evaluates the shader's
SDF halo mapping and stacks the real eight built-in layer alphas.

The target is memori's Lyrical 2.1.0. The piece is `the sky is open`, 0.35 m
letters, on a wall through (1, 2, 3) m facing the viewer. The parity measure is
fixed at 0.5 em per character and 0.25 em per space; the game's real TMP font
metrics will change the width.

## The paths

| Row | memori 2.1.0 (target) | Shader bundle | Built-in TextMeshPro | Difference |
| --- | --- | --- | --- | --- |
| Piece position (0.012 m wall lift) | (1.000, 2.000, 3.012) m | (1.000, 2.000, 3.012) m | (1.000, 2.000, 3.012) m | 0 |
| Piece size | 2.362 x 0.350 m | 2.362 x 0.350 m | 2.362 x 0.350 m | 0 |
| Glow layers | 8 (`main.lua:1774`) | 8 soft steps, 1 shader pass | 8 TMP layers | 0 soft steps |
| Draw calls for the glow | 1 | 1 | 8 | +7 |
| Reach | 1.40 letter heights (`glow_size 10 * 0.14`) | 1.40 | 1.40 | 0 |
| Exponent p | 4.45 (`1.3 + (10 - 1) * 0.35`) | 4.45 | 4.45 | 0 |
| Write-on | one character at a time | same base text | same base text | 0 |
| Fade window | min(linger, 4 s) down to 1.2 s | same | same | 0 |
| Occlusion split | clear share, then the rest | same | same | 0 |

The shader evaluates the full TMP SDF half-range (sd -0.5 to 0) as x 0 to 1
for the 1.40 letter-height reach, in one pass. The built-in path draws eight TMP
copies; the seven extra draws are the only geometry cost.

## The eight layers

A scaled letter copy covers everything inside its edge, so the eight copies are
stacked. `Layer alpha` is the incremental alpha for that copy; `Stacked at edge`
is 1 - product(1 - alpha) for every layer that still covers the edge. The edges
are spaced by equal steps of the light curve, so the steep part near the letter
gets the thin layers.

| Layer | Edge x | Edge (letter heights) | Layer alpha | Target light at edge | Stacked built-in at edge | Difference |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 0.0213 | 0.030 | 0.0461 | 0.2484 | 0.2662 | +0.0177 |
| 2 | 0.0466 | 0.065 | 0.0441 | 0.2129 | 0.2307 | +0.0177 |
| 3 | 0.0773 | 0.108 | 0.0422 | 0.1774 | 0.1952 | +0.0177 |
| 4 | 0.1159 | 0.162 | 0.0405 | 0.1420 | 0.1597 | +0.0177 |
| 5 | 0.1666 | 0.233 | 0.0389 | 0.1065 | 0.1242 | +0.0177 |
| 6 | 0.2370 | 0.332 | 0.0375 | 0.0710 | 0.0887 | +0.0177 |
| 7 | 0.3474 | 0.486 | 0.0361 | 0.0355 | 0.0532 | +0.0177 |
| 8 | 1.0000 | 1.400 | 0.0177 | 0.0000 | 0.0177 | +0.0177 |

## Halo samples on x

x is 0 at the letter edge and 1 at the outer reach. The target is the reference
curve. The shader column comes from `TextHaloPlan.ShaderSample`, which maps
TMP's sd range to the curve; the built-in column is the stacked eight-layer
alpha. `Difference` is built-in minus shader.

| x | memori 2.1.0 | Shader bundle | Built-in 8 layers | Difference |
| ---: | ---: | ---: | ---: | ---: |
| 0.0 | 0.2839 | 0.2839 | 0.2662 | -0.0177 |
| 0.1 | 0.1555 | 0.1555 | 0.1597 | +0.0042 |
| 0.2 | 0.0880 | 0.0880 | 0.0887 | +0.0007 |
| 0.3 | 0.0484 | 0.0484 | 0.0532 | +0.0049 |
| 0.4 | 0.0245 | 0.0245 | 0.0177 | -0.0067 |
| 0.5 | 0.0109 | 0.0109 | 0.0177 | +0.0068 |
| 0.6 | 0.0041 | 0.0041 | 0.0177 | +0.0137 |
| 0.7 | 0.0011 | 0.0011 | 0.0177 | +0.0166 |
| 0.8 | 0.0002 | 0.0002 | 0.0177 | +0.0176 |
| 0.9 | 0.0000 | 0.0000 | 0.0177 | +0.0177 |
| 1.0 | 0.0000 | 0.0000 | 0.0177 | +0.0177 |

## Limits of this model

The shader column is its SDF formula, not a GPU readback: TMP's atlas spread
is modeled as covering the 1.4 letter-height reach, and the shader maps sd
-0.5 to 0 -> x 0 to 1. A real font asset's spread must be checked in the game.
The built-in reach is a radial scale about each glyph quad: vertical extension
is 1.4 letter heights, while a narrow glyph's horizontal extension is smaller.
This page measures the radial halo model, not rendered glyph outlines.

## Worst difference

The largest halo difference on the sample rows is **0.0177 alpha** at x = 0.0, and it ties at x = 0.9 and 1.0.
That is half of one eighth of the curve, not a moved word, a wrong size or a
missing layer. At normal flight distance it reads as the same glow; a player who
stops and compares the two pictures side by side can see the eight bands. This
page cannot prove that last sentence in a real game; it proves the numbers above.

Both paths keep the same piece position, size, letter timing and occlusion split.
The bundle remains optional: when it is absent, the built-in path is the only
path and it needs no new asset.
