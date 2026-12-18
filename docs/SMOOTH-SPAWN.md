# Smooth spawning in Liftoff Lyrics

This page explains how a line picks its place and how it arrives. It uses plain words.
The rules apply to every wall word in version 1.66.0.

## Picking a spot

One line gets one spot. The spot is picked once when the line becomes due. It does not
move and it is not picked again while the line is up.

The pick looks at the wall spots in front of you. A spot is rejected if any part of the
line would be:

- behind the eye;
- too close to the face;
- cut by a wall edge;
- more than 60 degrees off the way you look;
- on top of a line that is still fading out.

If more than one spot passes, the spot nearest the centre of your view wins.

A long line that does not fit the 4 m line area breaks at a word. It gets one spot for
the first part and a second spot for the wrap part. Both spots are picked once at the
same time. Both wrap parts fade in together, and the second part never starts later than
0.05 s after the first.

## When a line is rejected

The pick rejects a spot with one short reason:

- `behind`: part of the line is behind the eye.
- `in face`: part of the line is too close to the face.
- `cut by wall edge`: the line does not fit on the wall.
- `off view`: the line is more than 60 degrees off the view direction.
- `over fading line`: the line would share screen space with a line that is still fading out.

If no clean spot is free, the old line fades out faster, over 0.35 s. The new line waits
in order. It is never dropped because of a spot and it never shrinks.

Once a line is placed, it stays where it is. If you turn so the spot becomes invalid
(behind you, in your face, or off view), the line stays fixed and fades out. It never
teleports. Only the next line uses your new view.

## Fade times

- **Each word fades in over 0.25 s.** The fade starts when the word is sung. A word
  placed ahead waits for its cue. A word placed late starts its fade when it appears,
  so it never pops on at full brightness.
- Words appear in place, in the order of the line. They never jump.
- **A line fades out over 1.2 s** by default after its reading time ends. This is the
  `Fade out (s)` setting.
- **An old line fades out over 0.35 s** when no clean spot is free for the new line.
- **A line whose spot becomes invalid fades out in place** over the `Fade out (s)`
  setting (default 1.2 s) and does not move.
- The `Fade in (s)` setting (default 0.25 s) is used by wall words, HUD words and
  the midair overlay.

## Unsteady frames and hitches

Frame rate can change, and a Quest 3 game can drop frames for a moment. The arrival stays
smooth through both.

- Every time step is clamped to at most 0.5 s. A step over 0.1 s is marked as a hitch.
- One isolated hitch frame pauses the line fade and the word fade. They do not jump to
  their end. A sustained low frame rate does not freeze the fade: only the first hitch
  frame holds, and the fade continues at a smooth cap of 1/3 per frame (1.128.0).
- Fade and word timing use the real time since the cue. The shown fade progress moves
  by the configured fade step (Fade in for fade-in, the active fade-out span for
  fade-out), capped at 1/3 per frame at very low frame rates. This keeps a short
  Fade out setting from being stretched by a longer Fade in (1.128.0).
- A placed line never changes its spot, so a hitch causes no line movement or snap.
- In the 1.65.0 checks, a forced 0.4 s hitch in the middle of a word fade pauses the
  fade. The line still reads fully after the hitch and fades out on time.

## Queue limit and catch up

No more than one new line starts every 0.6 s. If the song cues lines faster, they wait
in the order they were cued.

The catch up rule keeps the queue usable. If the oldest waiting line is more than 1.5 s
behind its cue, it is dropped and the queue moves to the next waiting line. This repeats
until the oldest waiting line is within 1.5 s of its cue. The line that is currently due
is never dropped. Only stale lines are dropped.

The limit is a setting: `Line catch up (s)` in section `3 - Timing`. It goes from 0.5 to
3.0 s and the default is 1.5 s.

The word queue holds at most 256 words.

The F10 self-test file (`logs\selftest-<time>.txt`) lists the smoothness numbers: spot
changes, overlap frames, dropped lines, worst frame and longest queue wait. It also
prints the catch up limit (1.5 s by default).

## What the checks prove

- Every word fades in over 0.25 s at its sung time.
- The line gate starts at most one new line every 0.6 s, in order.
- A stale waiting line more than 1.5 s behind its cue is dropped, the next waiting line
  moves up, and the line currently due is never dropped.
- A full 4 minute song at 90 fps with a dense sheet (350 lines cued every 0.5 s) stays
  usable: 294 lines started, 56 stale lines dropped, longest queue wait 1.500 s, 0 spot
  changes, 0 overlap frames, 0 frames with more than one line fading in, and worst frame
  0.1076 ms (budget 0.5 ms).
- A new line never overlaps a fading one; 0 spot changes and 0 overlap frames in the
  30 s / 600 spawn soak.
- At 90, 72 and 60 fps, and with a forced 0.4 s hitch in the middle of a word fade, the
  fade reaches full over the configured fade time, the largest position change is 0 m,
  and the line reads fully after the hitch and fades out on time. At 20, 15, 10 and 5 fps
  the fade still completes with no step over 1/3 and no freeze (1.128.0).
- The F10 self-test file contains all five smoothness numbers and the catch up limit.
