# AnimeCries

Gen 1 to Gen 5 anime cries (649) for **MonMMO (Android)**: replaces the Pokémon cries with the anime
voices from **BlackVoices** (#001–#649), in one step.

> **This repository contains no audio and no ROMs.** Just like MonMMO itself, everything is generated on
> your PC from **your own** `BlackVoices.nds`. Only the code that reads it is published here.

## Requirements

- A PC with **Windows 10/11** (uses the built-in PowerShell).
- Your own **`BlackVoices.nds`**.
- An Android phone with **MonMMO installed and its first bake finished** (open the game once and let it complete).
- A USB cable.

## Install

1. Download this repository: green **Code → Download ZIP**, then unzip it.
2. Connect the phone by USB, unlock it, and in the USB notification choose **File transfer**.
3. Double-click **`Install.bat`** and pick your `BlackVoices.nds`.
4. When it says *Verified*, fully close MonMMO and open it again.

The installer:

- checks that the ROM is BlackVoices,
- extracts the 649 cries and converts them to the exact format of MonMMO's bake
  (`baked/ui/sound/cries/<dex>.wav`, mono, 8-bit PCM),
- **backs up the cries you had** to `Documents\MonMMO-cries-backup\<date>`,
- copies them to the phone and **verifies** every file.

From a terminal you can also pass the ROM directly:

```powershell
.\Install-AnimeCries.ps1 -Rom "D:\roms\BlackVoices.nds"
```

## Restore the original cries

```powershell
.\Install-AnimeCries.ps1 -Restore
```

This restores the most recent backup saved by the installer.

## Notes

- **If MonMMO bakes again** (for example after an update that changes its audio phase), the original
  cries come back: just run `Install.bat` again.
- This is a **client-side audio mod only**: it changes nothing on the server and nothing in gameplay.
- Known issue in the game itself (not caused by this mod): the **first time** a Pokémon appears in a
  session its cry may not play, because the game plays it before Android has finished loading it.
