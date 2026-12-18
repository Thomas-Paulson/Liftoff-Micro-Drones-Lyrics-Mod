# Liftoff Lyrics 1.66.0 - ready to test

## Install

1. Close Liftoff.
2. Unzip `dist\LiftoffLyrics-1.66.0.zip` into a folder.
3. Copy the folder `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
   Copy only the zip files. Keep your existing `Music` and `lyrics` folders. The install does not overwrite your songs or lyric files.
4. Check these files are in `<game folder>\BepInEx\plugins\LiftoffLyrics\`:
   `LiftoffLyrics.dll`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`.
5. Start the game. Press `Numpad 1` if the words are off.

`INSTALL.bat` also keeps `Music` and `lyrics` and prints how many files it kept.

## Your own folders (optional)

Open `BepInEx\config\com.freebuff.liftofflyrics.cfg` and edit section `7 - Lyrics`:
- `Song folder` (default `Music`).
- `Lyrics folder` (default `lyrics`).

Both take a folder name under the plugin folder or a full path, like `D:\LiftoffLyrics\songs`.
To keep songs and lyrics in one folder, set both to the same folder, like `D:\LiftoffLyrics\music`.
Lyrics beside the songs are found too. Restart the game after a change.

## Check in the headset

1. **Lines appear once and stay on their spot:** each lyric line shows one time and stays fixed when you turn or fly.
2. **Lines fade in smoothly:** words brighten gently with no snap or pop.
3. **The next line does not overlap the old one:** the new line waits or takes a clear spot, and the old line fades out without stacking.
4. **Words appear with the sung word:** the current word lights at its cue, in the order of the line.
5. **Dense fast songs stay on time:** lines start at least 0.6 s apart in order; a line more than 1.5 s late drops so the next line shows in time, and the line currently due never drops.
6. **Nothing jumps on a dropped frame:** at 90, 72 or 60 fps, or with a short hitch, there is no pop or position jump; the line still reads fully and fades out on time.
7. **Your songs and folders stay:** after an install over an old version, existing songs and lyrics still play; if you set a custom folder or one shared folder, songs load and lyrics show.
