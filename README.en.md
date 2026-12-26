# MouseNap

[Português](README.md) | **English**

A Windows tray app that turns on the competitive mode of the **LAMZU Maya X** mouse, and raises its polling rate, only while a game is open. Outside games it goes back to saving battery, so a charge lasts longer.

Hence the name: the mouse naps while you are not playing.

This is not an official LAMZU program.

## What it does

- Detects the open game and switches the mode by itself.
- Keeps a choice per game: performance or battery saver, Hz, DPI and 20K FPS.
- Shows how long the battery will last and what each game uses, and warns when it is running low.
- Changes the settings stored in the mouse: Motion Sync, Ripple Control, Angle Snap, LOD, sleep time, Debounce, Angle Tune and DPI levels.
- Speaks English and Portuguese. It starts in the language of Windows; change it under "Default for everything".

It never opens, reads or changes the game's process, and it does not use the internet.

## Install

1. Download [mousenap-setup.exe](https://github.com/riyukixx/MouseNap/releases/latest/download/mousenap-setup.exe).
2. Open it and follow the screen. Windows may say it does not know the program, because it is not digitally signed yet.
3. The app starts with Windows and stays in the tray, near the clock.

Your choices and history stay on your computer, in `%LOCALAPPDATA%\Programs\MouseNap\`. They are not in this repository. To keep a copy, save `config.ini` and `bateria.csv` from that folder.

## Support

MouseNap is free. If it made your battery last longer, you can [buy me a coffee on Ko-fi](https://ko-fi.com/riyukixx). ☕

## Build

Nothing to install: it uses the compiler that comes with Windows. In the project folder:

```powershell
powershell -ExecutionPolicy Bypass -File _tools/compilar.ps1
```

The script compiles, runs the self-test and builds the installer in `stages/02_app/output/`.

## Limits

- Tested only on the Maya X with the 8K receiver, firmware 0.0.0.19, on one Windows 11 computer.
- Firmware updates, pairing, factory reset, button remapping and macros still need LAMZU Aurora.
- The project notes, the log, the console tool and the names inside `config.ini` are in Portuguese.

## How the project is organised

The map is in [AGENTS.md](AGENTS.md), and the rules that always apply are in [_shared/regras.md](_shared/regras.md).

## Code signing policy

Every release is built by GitHub from this source code. Releases are not signed yet: the project is applying for free code signing by the [SignPath Foundation](https://signpath.org). The full policy is in [CODE_SIGNING.md](CODE_SIGNING.md).

## License

[MIT](LICENSE): use, copy and change it, as long as you keep the credit. LAMZU and Maya X are trademarks of LAMZU.
