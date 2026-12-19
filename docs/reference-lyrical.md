# What we took from "Lyrical"

Lyrical is a lyric mod for *skate.*, built by memori on the ReSkate runtime, version 2.1.0
(published 2026-12-12). It ships as readable Lua with long comments, so its design can be read
rather than guessed. Only its design was read; no code from it is copied into this mod.

Looked at: `plugin/main.lua` (the file the request calls `lyrical-main.lua`), `wshader.lua`,
`screen.lua`, `lyrics.lua`, `sync.lua`, `font.lua`, `fonts/`, `shaders/lyrics.hlsl`.

## The one difference that matters

Lyrical paints a few words at a time and lets the phrase assemble on the wall. This mod painted
a whole lyric line at a time, held it for the line, then replaced it.

That is the whole difference in feel. A phrase that arrives in pieces reads like singing. A line
that appears at once reads like a subtitle.

## What we took

### 1. Cues of a few words (1.10.0)

| | Lyrical 2.1.0 | Liftoff Lyrics 1.10.0 |
| --- | --- | --- |
| words per painted piece | at most 3 (`CHUNK_WORDS`) | at most 3 (`CueRules.MaxWords`) |
| characters per piece | about 15 (`CHUNK_CHARS`) | at most 15, spaces counted (`CueRules.MaxChars`) |
| pieces up at once | 14, or 20 with roomy shader data | 8 surfaces (the existing `Max surfaces with words`), each holding its own phrase |
| piece taken down before its time | 1.2 s average, 162 of 169 pieces early at 0.9 s a line | never early: a cue stays until its phrase leaves |
| cue timing | whole-line clock, pieces in order | line start and line end, shared out by the characters before the cue |

The cue never crosses a line break, so a phrase belongs to one lyric line. Each cue lands in its
place: the words already up keep their left edge and their top row, and only the new words are
added. In the neon and LED styles that means the sign is rebuilt from the words that are up, so
the tube grows to the right instead of the whole phrase appearing.

Measured on the eight benchmark lines (`PERFORMANCE.md`): 2.5 cues per line, longest cue 14
characters, planning a line into cues and measuring every step 2.9 us, one cue step built as
glass 217.1 us against 353.5 us for the whole line.

Gates use the same cues: one cue per column row, the left column first, so a gate fills in as the
line is sung and the top row stays still.

### 2. The on-screen box test

Lyrical builds each piece's box in view tangents and refuses a place that overlaps a piece already
up; only when the surface is full does an older piece get pushed out.

This mod now projects the four corners of the piece that would be painted and compares that box
with the boxes of the pieces already up. A piece whose box overlaps one is skipped, and the line
tries the next surface. The test costs no rays: the corners are projected, not cast.

One difference is deliberate: we test the box of the words, not the box of the wall. Fitting a
line on a 2.8 m wall would otherwise refuse almost every surface, because the wall's own box is
wide.

### 3. A dwell that follows the pressure

| | Lyrical 2.1.0 | Liftoff Lyrics 1.10.0 |
| --- | --- | --- |
| shortest stay | 1.2 s under pressure | 1.2 s |
| longest stay | `min(linger, 4 s)` | 4.0 s |
| pressure measured how | pieces arriving against the room left | arrivals per second over the last 4 s, and the free share of the wall |
| early removal rule | surface full, piece up long enough, from another line | the same three rules |

The rule: `seconds = 4.0 + (1.2 - 4.0) * pressure`, where pressure is the arrival rate divided by
2 a second, raised to full when the wall has no room (half the wall free is no pressure). So a
quiet wall keeps a piece 4 s, two pieces a second shortens it to 1.2 s, and a full wall needs the
shortest stay before any piece may go. Only a piece from another line, up at least that long, may
be retired to make room.

### 4. Tap sync instead of listening (1.11.0)

Where Lyrical measures the music, this mod asks for one press. He presses a key on the beat of a
line, and the words move to match.

| | Lyrical 2.1.0 (listening) | Liftoff Lyrics 1.11.0 (tap sync) |
| --- | --- | --- |
| what it needs | a sample of the music | one key press |
| range it can correct | -6 s to +6 s, in 50 ms steps | the mean of the presses, each within 0.9 s of a cue |
| how it is triggered | automatic, whole-song pass plus a recent-10-lines pass | a press on the beat, or Ctrl with the key to forget it |
| when it is on | always | off until he turns it on |
| what it is measured against | the voice band of the music | the cue starts the painter uses, and the unshifted song position |
| where it is saved | per song, on top of the offset | per song, replacing the F5/F12 offset for that song |

Two details make it behave. The press is measured against the song position **with no shift**, so
each press is an independent measurement and several of them average instead of chasing each
other. And a tap shift replaces the manual offset rather than adding to it, so there is only ever
one shift in play; a manual nudge clears the tap shift instead.

### 5. A look per song (1.11.0)

Lyrical keeps a look per song. This mod now keeps the style and the line colour per song too: the
first time he changes them with a song playing they are written to `Songs.txt`, and the next time
that song plays they come back. Other songs stay on the normal look. It is one small text file,
tab separated and human readable, next to the timing file.

## What the 2.1.0 source itself says (read 2026-12-13)

The package was downloaded from Thunderstore (`memori/Lyrical` 2.1.0) and read. Three numbers
and rules were taken from it directly, and each is tested:

| | Lyrical 2.1.0 | Liftoff Lyrics 1.27.0 |
| --- | --- | --- |
| letter height | a fiftieth of the distance, 0.40 m to 1.80 m, times the size (`height_for`, main.lua) | `LetterHeight.At`: the same curve and the same scaling. The surface search, the fitter and the painter all use it, so far walls carry bigger letters |
| a cue comes in | written left to right at 0.12 s per character (`appear = "write"`, `animate`) | `PhrasePlan.ShownCharsAt`: one character every 0.12 s at Normal (0.20 s Low, 0.08 s High), not one whole phrase |
| sung words | each word lights as its own time passes (`highlight`) | `PhrasePlan.BrightCharsAt`: the bright layer follows the sung word letter by letter, at the same 0.12 s step. Neon adds a bright glass and halo layer, LED adds dense dots, painted words get fuller paint |
| which camera | ReSkate hands the plugin the camera of the view | `CameraChoice.Pick`: on, not an interface camera, sees layer 0, deepest wins |
| how it reads the song | the game gives the plugin the song position | `LyricClock.Follow`: the player's place is the truth, a small step back glides at 0.15 s a poll, a jump of 2 s or more is a seek |

## The 1.26.0 halo texture, shadow and depth

The outer halo is now a texture made at load, not eight copies. The texture is 128 by 128
(256 at High); its alpha is `HaloReference.Curve` evaluated at each texel's distance from
the middle, and its edge is the same `0.14 * 5` letter-height reach. The texture is empty
inside the letter's bounding circle, so an open counter stays clear; the ring starts at the
letter's edge. One quad per letter draws it before the glass, so the letter keeps its crisp
edge. `NeonShaders.HaloTexture` tries the built-in alpha shaders in order and logs the
one it picks; `HALO: texture 256, shader <name>` appears in `report.txt` and the panel. If no
shader is found, the 1.25.0 stack is used and the line says `copies <n>, no texture shader`.

The soft shadow is three dark copies of the glass at small offsets, in one mesh and one
draw. The depth copy is one more dark copy 1.4% of the cap height behind the glass. Both are
geometry: no shader is compiled. The bright overlay layer has no second shadow or depth.

## The 1.27.0 letter glow and colour effects

The painted letters can use the **TextMeshPro material glow**. At load the plugin reads the
font material's shader and checks `_GlowColor`, `_GlowOuter` and `_GlowPower`, and whether
`GLOW_ON` is on. If they exist, it turns the keyword on and writes the numbers from Lyrical's
Basic Paint screen preset (`screen.lua:66`): reach 1.4 letter heights (`glow_size 10`), power
4.45 (`glow_falloff 10`) and the reference gain at `glow_strength 3`. The shader's own
formulas are at `wshader.lua:516-518`. The result is one line in `report.txt`:
`Text glow: shader <name>, GLOW_ON set on after read, ...` or a plain statement that the
properties are missing. A material without them keeps the old look; the Neon mesh keeps its ring texture
because it has no text material.

Three optional colour effects use only vertex colours and material colour, with no shader
work. All three start **off**:

* a top-to-bottom gradient on each painted letter;
* a per-letter hue offset along the phrase, one step of 0.06 of the colour wheel per letter;
* a slow cycle, one turn in 12.5 s. The factor is the reference's flowing hue
  (`0.08` of a turn per second at speed 1, `lyrics.hlsl:162`).

The effects are applied to the dim base of painted words, gate columns and the on-screen
line. The bright highlight layer uses a separate material with the glow off and never
receives them, so a sung word cannot smear or double its colour. `TextFx` holds the maths
and the numbers are tested without Unity. They are reachable in the config file and the
settings menu. The cycle uses the reference's slow `0.08` factor; its presets can raise
`rgb_speed`, which this mod does not copy.

## The custom shader (optional; built-in is the default in 1.34.0)

The custom shader is the reference's stroke-level path, built by Unity on the user's PC and
loaded from `LiftoffLyricsShaders.bundle` beside the DLL. It is **off by default**; the
built-in path is TextMeshPro plus eight halo layers and needs no bundle. A missing bundle
leaves the built-in path untouched. The shader is in `unity-shader/`; the menu item writes
the bundle. It uses only the font atlas. `docs/look-parity.md` compares both paths without
Unity.

| part | reference source | shader |
| --- | --- | --- |
| four-stop gradient, scroll | `wshader.lua:509-512` clamps `grad_stops` to 1..4; `lyrics.hlsl:162` uses 0.08 as the RGB flow factor | `_GradColor0..3`; `_GradStops` 2..4; `frac(dot(local.xy, angle) * 0.04 + _Time.y * _GradScrollSpeed)`; defaults 4 stops, speed 0.08. Local text coordinates keep a turned wall or floor from flattening the gradient |
| outer glow | `lyrics.hlsl:1162-1163`, `wshader.lua:517-518`: `0.72*(1-x)^p + 0.28*(1-x)^(3p+2)`, `p = 1.3 + (falloff-1)*0.35`, `k = 0.55/14*strength/5`; `screen.lua:66` has size 10, strength 3, falloff 10 | `x = saturate((-sd / 0.5) * (1.4 / _GlowOuter))`, mapping the TMP SDF half-range to the 1.4 letter-height reach; power 4.45; `k = 0.55/14*3/5`; `glow = 1 - (1-k)^(14*light)` multiplied by the line alpha |
| inner glow | `lyrics.hlsl:1159-1163` puts the inner edge at the letter surface; the reference's inner width is 0 | `_GlowInner = 0`, no inner tint |
| bevel | `wshader.lua:265-268` names `depth`, a share of the letter height; `screen.lua:62` has Jade `depth = 10`, so 0.10 | distance-field offset of 1% of the atlas UV per 0.1 depth; normal from four samples; lit from the upper left |
| stroke and fill | reference paints fill and outline separately | TMP SDF face and outline, gradient applied to the face and outline colour; bright layer sets `_UseCustom = 0` |

The four default colours are Jade's line colour `55cfa6` and gradient colours `a9f66c`,
`72f6a4`, `ffd23a` (`screen.lua:62`). The shader's values and source lines are also
comments in the `.shader` file. The numbers are only used when **Custom TMP shader** is on.

## The 1.29.0 1:1 audit

The timing rules were read again against `plugin/main.lua` and `plugin/lyrics.lua` and compared
rule by rule in [audit-1to1.md](audit-1to1.md). The code-only differences fixed in 1.29.0 are:

* a piece's nominal life is 8 s, the reference's `linger`, not 4 s; a still camera makes it 65%;
* the early-removal window is still 1.2-4 s from arrivals and free wall room, but it no longer
  changes the nominal life;
* pauses freeze the normal fade and paint nothing new, because the painter ages on the song
  clock; a song-change/seek fade still runs on the game clock;
* an early removal keeps the visible piece's whole 1.2 s fade, instead of cutting it in one frame or in 0.3 s;
* a cue more than 1.2 s late is dropped, not painted in a burst after a seek or a lyric load;
* the last line of a song keeps fading instead of being frozen by an early return;
* two lyric lines with the same timestamp both stay in the queue, and each gets at least 0.3 s;
* words are spread over the song's measured pace, not over the gap to the next line;
* a piece behind the camera, turned away or off screen is hidden and comes back, not retired.

The page model is still different: one Liftoff surface object holds a page of a line, while the
reference makes one object per cue. The audit says why that is left, along with the shorter
search band and the fixed fallback for untimed `.txt` lyrics. Audio-mix auto-sync, particles and
album art remain out of scope for the reasons listed there.

## The five effects closed in 1.25.0

These are the effects the reference draws that this plugin did not, in the order they were
closed. Each one has a test in `src/LiftoffLyrics.Tests/Program.cs`.

| effect | reference source | what this plugin does now |
| --- | --- | --- |
| halo per letter | `main.lua:1774` says eight soft layers; `lyrics.hlsl:1162-1163` gives the curve; `wshader.lua:517-518` gives `p` and `k`; `main.lua:5721` gives the reach | `HaloTexturePlan`: one 128 or 256 texture, one quad per letter, with a ring from the letter's edge to the reference reach. `GlowStack` keeps the 2, 4 or 8 copies as the fallback. Each file names the reference line beside its constants |
| halo falloff and widths | `inner = 0.72`, `outer = 0.28`, `p = 1.3 + (falloff - 1) * 0.35`, `k = min(0.55 / 14 * strength / 5, 0.5)`, reach `glow_size * 0.14`; defaults `size 5`, `strength 5`, `falloff 6`. `lyrics.hlsl:1159-1163` puts the inner edge at the letter surface (x = 0); `screen.lua:62-66` only chooses settings (its presets use size 10) | `HaloReference.Curve` is `0.72 * (1 - x)^p + 0.28 * (1 - x)^(3p + 2)`; `Light` is `1 - (1 - k)^(14 * curve)`. `InnerWidth` is 0 and `OuterWidthAt(5)` is `0.14 * 5 = 0.7` letter heights (`OuterWidthAt(10)` is 1.4). No substitute curve |
| occlusion | `main.lua` wraps a line around a blocker instead of dropping it | `Occlusion`: a blocked piece uses its clear share, then `SurfacePainter.PlaceRest` puts the rest further along the same wall in a second piece. `MaxSplits = 2`; `Splits` in `report.txt` names the count of every piece up |
| letter-by-letter write and highlight | `appear = "write"`, 0.12 s per character, `highlight` inside the sung word | `PhrasePlan.ShownCharsAt` writes one character per step; `BrightCharsAt` lights the sung word one character at a time. The two-object design is unchanged: one dim base, one bright object |
| F6 still switches the style | the user's earlier request, not the reference | `Settings.StyleFallbackKey = KeyCode.F6` is read beside the saved style key, so F6 always cycles Neon, Channel, LED, Block, Metal, Off even when the saved key is Numpad 4. Shift with it still changes the line colour |

## What the reference draws that this plugin still does not

| effect | why it is not copied |
| --- | --- |
| per-pixel halo, stroke gradient and 3D bevel in one shader | the 1.28.0 optional custom shader does this from the font atlas, with a four-stop scrolling gradient, inner and outer glow and a bevel. It is compiled by Unity from `unity-shader/` and off by default; the game's TMP shader is still the fallback. **The shader has not been compiled or seen in a game here.** |
| drop shadow, soft shadow, side faces, depth, depth bounce and a shadow that follows 3D depth | a soft shadow and a thin depth copy are now geometry and are in. Side faces that follow the stroke and a depth bounce are not: both would need a shader stage or a second full letter volume that reads as double text on a Liftoff wall |
| appear modes other than `write`: `fade`, `slide`, `word` and `rise` | the writing path is the one copied from the reference. The other modes are a whole-piece fade, slide or pop; they would replace the letter order, not add to it |
| vanish modes: `dust`, `slide`, `spin`, `float`, `explode`, the fireball and the TNT blast | the reference animates every letter and adds particles. Here a piece fades as one mesh; per-letter motion and particles would need a new object and a new shader stage per effect |
| colour gradients, flowing RGB and scrolling colour | the 1.27.0 vertex-colour effects remain. The 1.28.0 optional custom shader adds a true four-stop scrolling gradient from the font atlas, with an angle fixed at 90 degrees; an arbitrary angle and the reference's other RGB modes are not built. The custom path is off by default |
| fire, smoke, sparks, flecks, spray paint, glitch, blast and dust | particle and shader effects, not text. They also need simulated timing and spawn points the game does not give us |
| sound bars, waveform, album cover, CD, video and toast | separate picture and audio-visual modules (`bars.lua`, `cover.lua`, `toast.lua`), outside the word renderer. They need art from the player and a beat signal the game does not expose |
| floors, open air, mixed-surface order and wrap-around | 1.38.0 places words on walls, floors and open air, ties the wrap gap and row pitch to the reference numbers, matches the reference 55 m default reach (still configurable shorter), caches scans, and adds stereo/near-plane checks, the 0.50-0.30 m comfort fade and 0.08 s scan smoothing (`docs/placement-parity.md`). Floors are always tried here while the reference defaults `place_floors=false`; the mod keeps its one-page-per-line model |
| font mix, font flip, lowercase/capitals choice and automatic letter gaps | the plugin uses the game font or one neon stroke table. A second font per letter is a new atlas and a new fitter; the neon table already has fixed spacing |
| filmer fisheye, hood, 4:3 bars and phone frame | effects of the Filmer camera mod, not of the lyric renderer. They belong to that camera, not to the words |
| trails, afterimages, motion, stagger, touch vanish, ad-lib sizes, chorus reactions and karaoke hold | these need a per-frame state machine around every piece and a beat or touch signal. The two-object design and the dwell rules here are deliberately simpler |
| skater-shaped letter cut-out | the reference draws an overlay and cuts letters around the skater by hand. Here the words are real 3D geometry, so the depth buffer already hides what is behind the skater; there is no overlay to cut |
| auto-sync by listening to the music, and karaoke hold | no access to the game's audio mix and no reliable voice-band input from another process. Tap sync is the working substitute |
| per-song profile beyond style and colour | the size preset moves the scan distance, so a per-song size would move where words land. Style and line colour are kept per song |
| eight independent screen-space halo steps around every glyph | a shader draws the 14-step halo in one pass; here one texture carries the curve between the letter and the outer reach. The 8-copy stack remains only as the fallback when no texture shader is found |

Its letters stand upright on the wall, turned so they read from the camera's side (`right =
cross(up, -n) * hand_of(cam)`), which is what `PiecePlacement.For` already did. Its letters are
solid, with a drop shadow and an optional outline (`main.lua` settings 78 to 86). Its shadow is
three dark copies of the glass at small offsets, in one mesh; the thin depth copy is separate.
The words still read as one line on a Liftoff wall, and the dark outline is kept.

## What we did not take

**Auto-sync by listening.** Lyrical lags the song from -6 s to +6 s in 50 ms steps, weighted to
the recent part of the song plus a recent-10-lines pass, and compares the voice band (about 300 Hz
to 3 kHz) just after a start against just before it. That needs a sample of the music. In Lyrical
the music plays inside the game, so the mod has one. In Liftoff it plays in a browser or a player
outside the game, and the game's audio path never holds it. `tools/check-game-audio.py` reads the
game's files and says why:

- `UnityPlayer.dll` carries Unity's own mixer (the FMOD-based built-in audio, `fmod` and
  `DirectSoundCreate` are in the file). The managed `UnityEngine.AudioModule.dll` is there with
  `AudioSource` and `AudioListener`.
- No capture API is in the game's audio path: no `IAudioClient`, no
  `AUDCLNT_STREAMFLAGS_LOOPBACK`, no `IAudioCaptureClient`, no `mmdevapi` in `UnityPlayer.dll`.

A mixer only holds the sounds it is given, and Windows does not route another program's output
into another program's mixer. So a listener inside the plugin could only ever hear Liftoff's own
sound, and auto-sync built on it would never work. It is not built.

It is possible to open a **separate** capture device from a plugin (WASAPI loopback on the
speakers, or the Stereo Mix device). That is not the game's audio path: it is a new audio client,
a new thread, a format and permission question on every machine, and it would need its own tests.
The version of the idea that works without any of that is tap sync, below.

**A full profile per song.** Lyrical stores a look per song; that idea is taken, but only the
style and the line colour (see 5 above). The size preset stays global: it changes how far ahead
the scan looks, so a song-by-song size would make the words land differently for no reason he
could see.

**The shader pipeline.** Lyrical uploads 9 `float4` per piece, 32 strips per piece, and 4096 or
12288 `float4` of shader data (64 KB or 192 KB). This mod cannot compile a shader at run time. It
builds meshes and uses the game's own shaders by default, and the optional 1.28.0 path ships a
prebuilt AssetBundle that Unity compiles on the user's PC. A piece is a mesh here, not a strip in
a buffer. The five effects closed in 1.25.0 are built from meshes and material alpha. The 1.26.0
halo adds one generated texture, and the soft shadow and depth copy are meshes. The 1.27.0 round
uses the TextMeshPro material glow and vertex colours; the 1.28.0 custom shader handles the
remaining stroke-level effects when the user builds and turns it on.

**Cut letters around a silhouette.** Their overlay draws over the finished picture, so depth
cannot hide a piece behind a skater, and letters are cut by hand around the skater. This mod's
words are real 3D geometry with depth, so occlusion already works. Nothing to take.

**Pieces standing in the air when no surface is found.** The mod adds the reference's open-air
fallback at 11 m ahead when no wall or floor is in reach (`docs/placement-parity.md`); the
separate midair gate mode still exists and is switched with F11. The surface painter keeps
its 55 m default surface reach (configurable shorter) and always tries floors (the reference defaults
`place_floors=false`).

## The timing we kept

Lyric lookup, the song clock, the per-song offset and the nudge keys are unchanged by this round.
Cues sit on top of the line times: a line with no end time gets the plain-text fallback, and a
line whose end is close to its start gets at least one cue at its start.

## What is still unknown

Nothing here was seen in Liftoff. The split, the times, the growing sign, the gate rows, the box
test, the dwell, the tap window, the average and the per-song file are unit tested on plain
numbers and measured in the bench. How a phrase arriving in pieces reads at speed, whether one
tap lines a song up, and whether a song returning with its own look feels right are for a frame
of play to say.
