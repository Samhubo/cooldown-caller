# Cooldown Caller

A small Windows app that reads your Roblox cooldown list off the screen, shows clean timers where you want them, and says out loud when a move is ready.

![Cooldown Caller](docs/screenshot.png)

## Download

Get **CooldownCaller.zip** from the [latest release](https://github.com/Samhubo/cooldown-caller/releases/latest), extract it and open `CooldownCaller.exe`. It needs Windows 10 or 11 and nothing else. The app isn't signed, so Windows may show a warning the first time.

To update later, open **Settings** in the app and click **Check for updates**.

## What it does

- Cooldown timers on screen that you can move, resize, recolor and fade
- Voice callouts when a move is ready, with an optional early warning
- M1 / M2 / CPS display with color presets that also color the app itself
- Opens from Windows search, once you switch it on under **Settings**
- Profiles for different characters or games, each with its own moves, area, style and settings
- Optional auto clicker, off by default (check your game's rules before using it)

| Key | Action |
| --- | --- |
| Right Shift | Open / hide the window |
| F6 | Auto clicker on / off |
| F7 | Start / stop watching |
| F8 | Move / lock the overlays |
| Shift+F7 | Switch to the next profile |

## Privacy

The app reads pixels from the screen and never touches the game's memory or files. Nothing about you is collected. It goes online only to check this page for a new version, and to download one when you click Update.

## Building

Run `build.bat`. It uses the C# compiler that comes with Windows.

To publish a new version (needs the [GitHub CLI](https://cli.github.com)):

```powershell
powershell -ExecutionPolicy Bypass -File release.ps1 1.1.0 "What changed"
```
