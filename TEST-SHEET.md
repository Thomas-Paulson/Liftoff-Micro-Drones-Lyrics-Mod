Quick install and test list: [READY_TO_TEST.md](READY_TO_TEST.md).

# Liftoff Lyrics 1.66.0 - 10 minute in-game checklist

Start a song with timed lyrics (`.lrc`) and fly one normal route. Do these in order.
Tick one box per line. Total about 10 minutes. Press **Numpad 1** if the words are off.

| Pass or fail | Check | Key to press |
| --- | --- | --- |
| [ ] PASS / [ ] FAIL | 1. Start the song: the first cue appears at its time, reads left to right, fades in over 0.25 s and stays fixed when you turn or fly past. | Numpad 1 |
| [ ] PASS / [ ] FAIL | 2. Cycle every style: Neon has round glass tubes, a bright gas core, a backing plate and a soft shadow; Channel, LED, Block and Off all work; return to Neon. | F6 |
| [ ] PASS / [ ] FAIL | 3. Open the song picker: 9 rows show, typing finds by title and artist, Tab sorts, Enter plays and Esc closes with no stall. Pick a few songs and restart: the last 10 sit at the top. | F8 |
| [ ] PASS / [ ] FAIL | 4. Run the self-test: all 11 cases say PASS and the Limits line is shown; save the log, then close the panel and clear its words. | F10, then Numpad Enter, then Esc |
| [ ] PASS / [ ] FAIL | 5. Use Large size on a narrow or curved wall: rows wrap left to right below, gaps and letter tilt look even, and no word appears in your face. | Numpad / |
| [ ] PASS / [ ] FAIL | 6. Nudge the words later, earlier and back to zero: the line follows the song and words do not move once placed. | Numpad 8, Numpad 7, Numpad 9 |
| [ ] PASS / [ ] FAIL | 7. Pause then resume, and restart the song now: a half-written word finishes, pause holds the line, and restart clears old words at once. | Numpad - , Numpad + |
| [ ] PASS / [ ] FAIL | 8. Watch the frame cost: the stage lines show avg, worst and p99, `Stage budget` says PASS, `Closed UI` says PASS, and the budget stays green on a busy line. | F9, Numpad = |
| [ ] PASS / [ ] FAIL | 9. Check the corner panel, fault report and demo proof: the panel shows version 1.66.0 and the source, `F7` writes the report and stage file, and the proof lines pass. | Numpad 5, F7, Numpad . |
| [ ] PASS / [ ] FAIL | 10. Change song or map mid-line, then exit: no old word shows in the new song or map, the cache and exit report are saved, and no error is logged twice. | F8 |
| [ ] PASS / [ ] FAIL | 11. Reading comfort: a line stays up until the next line is due and fades over 1.2 s; a long line breaks at a word and the second part appears on the next clear spot at the same size; the current word is a little brighter and moves with the timing; turn `Bright current word` off and the whole line is even; skip leaves no ghost or double fade. | Numpad 0 (section 3 - Timing) |
| [ ] PASS / [ ] FAIL | 12. Smooth spawn: a line appears once in one spot and fades in place over 0.25 s; it never flickers between two spots; no line appears behind you, in your face, cut by a wall edge, or more than 60 degrees off where you look; turn your head away and the line stays where it is and fades out without jumping. | Numpad 1 |
| [ ] PASS / [ ] FAIL | 13. Line takeover: a new line never lands on the old fading line; if the old line is in the way it fades faster over 0.35 s and the new line appears at the same size; turn your head fast and the line already up stays put, with only the next line using the new view; both wrap parts of a long line fade in together. | Numpad 1 |
| [ ] PASS / [ ] FAIL | 14. Calm arrival: each word fades in over a short 0.12 s at its own cue and words appear in place in order; two lines cued close together start at least 0.6 s apart, in order, and the second never drops or shrinks; `F10` then `Numpad Enter` writes `logs\selftest-<time>.txt` with spot changes, overlap frames, dropped lines, worst frame and longest queue wait. | Numpad 1, F10 |

| [ ] PASS / [ ] FAIL | 15. Catch up: with a dense lyric sheet, a line that is more than 1.5 s late drops and the next line shows in time; the line currently due is never dropped; change `Line catch up (s)` in section 3 and confirm the self-test file prints the limit. | Numpad 0 (section 3 - Timing), F10 |

| [ ] PASS / [ ] FAIL | 16. Frame smoothing: at 90, 72 and 60 fps and with a short hitch mid-fade, words fade in smoothly with no pop and the line never jumps position; after the hitch the line reads fully and fades out on time. | Numpad 1 |

| [ ] PASS / [ ] FAIL | 17. Folders (optional): with a custom `Song folder` and `Lyrics folder`, or both set to one folder, songs load and lyrics show; lyrics beside the song file are found. | F8 |

If a line fails, send `logs\selftest-<time>.txt` (from step 4), `logs\report-<song>-<time>.txt` (from step 9), `logs\stage-costs.txt` and `BepInEx\LogOutput.log`, with the line number and the song title.
