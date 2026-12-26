# Check today's changes in the game

Version 1.161.64. This sheet is for a first look in the real game on Windows.
Nothing in this sheet was checked in the game from the build machine.
Do the steps in order. Each step says what to do, the one thing to look at, and what to tell me if it looks wrong.

1. **Install the new build and play once**
   - **Do this:** Close the game. Unzip `LiftoffLyrics-1.161.64.zip` into a new folder and run `INSTALL.bat`. Keep your saved files as the installer asks. Start the game and play one song.
   - **Look at this one thing:** Say whether the words still land in the same places as before.
   - **If it looks wrong, tell me:** the words moved to new places, the installer failed, or a saved setting or saved look changed.

2. **Words on a wall object**
   - **Do this:** In the game, fly close to a wall object and face it. Play a song so a line shows.
   - **Look at this one thing:** The words sit on the wall itself, not in the air in front of it.
   - **If it looks wrong, tell me:** the words float in the air before the wall, cut through the wall, or slide off its edge.

3. **Both colours on**
   - **Do this:** Open `LiftoffLyricsControl.exe` from `BepInEx\plugins\LiftoffLyrics\` and go to the Look tab. In the `Word look` group, click `Both colours on` once. Play a song with an emphasised word on screen.
   - **Look at this one thing:** The newest word (`Most recent word colour (default off)`) and an emphasised word (`Emphasis colour, gold (default on)`) both show the right colour, and one colour does not cover the other.
   - **If it looks wrong, tell me:** one colour hides the other, a word goes dark, or the click does not turn both colours on together.

4. **Chosen emphasis colour**
   - **Do this:** In the `Word look` group of the Look tab, find the two colour picker buttons: `Emphasis colour` (it shows `Emphasis colour: #FFD23A`) and `Most recent colour` beside it. Click `Emphasis colour` and pick a colour that is clearly not gold, such as blue. Play one line with an emphasised word. Then click `Emphasis colour` again, set it back to gold (`#FFD23A`), and watch the same word.
   - **Look at this one thing:** The emphasised word takes the new colour while it shows, and goes back to gold when you set it back. The `Most recent colour` picker works the same way for the newest word.
   - **If it looks wrong, tell me:** the emphasised word keeps the old colour, a different word changes colour, the picker shows one colour and the game uses another, or gold does not come back.

5. **Echo copies on an emphasised word**
   - **Do this:** In the Look tab, keep `Emphasis colour, gold (default on)` on. Play a song and watch an emphasised word. Pause and resume once while it shows.
   - **Look at this one thing:** The echo copies above and below the word stay with it, move and fade with it, and leave nothing behind. Ordinary words have no copies.
   - **If it looks wrong, tell me:** a copy stays stuck after pause or line end, copies drift away from the word, or ordinary words get copies too.

6. **Automatic AI emphasis and lyric refresh**
   - **Do this:** Put your Groq key in place (`%APPDATA%\LiftoffLyrics\groq.key`). In the `Word look` group of the Look tab, turn on `AI emphasis (uses Groq) (default off)`. In the `Groq API key (AI emphasis)` group below it, turn on `Add AI emphasis automatically (default off)`. Play one song that has no AI marks yet. While it plays, open that song's lyric file ending in `.lrc` in `lyrics`, change a word and save it.
   - **Look at this one thing:** The marks appear without pressing `Make AI marks`, and after you save the lyric file the words refresh by themselves.
   - **If it looks wrong, tell me:** no marks appear, the game stutters or waits, an error line shows, or the words do not refresh after the lyric edit.

7. **Real bloom**
   - **Do this:** In the Look tab check that `Real bloom (HDR emissive) (default on)` is on. Play a Neon line in a real level.
   - **Look at this one thing:** The glow looks lit by the level like a real light, and the old painted halo is gone.
   - **If it looks wrong, tell me:** the painted halo is still there, the glow looks flat or too dark, or the words dim too much.

8. **Game neon material**
   - **Do this:** In the game press F7 and open the newest report in `logs` (`report-<song>-<time>.txt`) or the first-run report in the game folder. Read the `Game neon material` line. If it says usable, turn on `Use game neon material (default off)` in the Look tab and look at one sign.
   - **Look at this one thing:** The report line says what material and shader it found, or says why it keeps our own material. If it says usable, the sign uses that material.
   - **If it looks wrong, tell me:** the line is missing or gives no clear answer, turning the switch on breaks the sign, or the sign changes to the wrong colour or shader.

9. **Steep walls in a tight area**
   - **Do this:** Walk into a hallway in the game. In the Look tab turn on `Steep wall words in tight areas (default off)`. Play a line there.
   - **Look at this one thing:** Words can sit on the side walls at a steep angle and still look upright and easy to read.
   - **If it looks wrong, tell me:** words lie flat, look squashed or hard to read, or appear on steep walls in a wide open room.

If a step looks wrong, send me the step number and the last lines of the log in `BepInEx\LogOutput.log`.
