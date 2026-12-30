# ScreenTrim

Keep using a monitor with a damaged area by taking that area out of use.

A monitor with broken lines across its bottom fifth still has a perfectly good top 80%.
ScreenTrim tells Windows to stay out of the damaged part, so you can keep using it as a
second or third screen.

```
  +----------------------------+
  |                            |
  |       your windows         |   good area
  |                            |
  +----------------------------+
  | taskbar                    |   moved up, out of the damage
  +----------------------------+
  |////// reserved strip //////|   damaged area: black or a clock
  +----------------------------+
```

## Features

- **Per monitor, per edge.** Reserve a strip on the top, bottom, left or right of any connected screen.
- **Windows stay out.** Maximized and snapped windows stop at the strip.
- **Taskbar moves with it.** A taskbar on that edge is placed just before the strip.
- **Mouse stays out.** The pointer stops at the strip, and can still cross to neighbouring screens.
- **Widgets.** Switch them on and the strip arranges them to fit its size: clock and date in the middle,
  city clocks beside it, then timer, countdown, stopwatch, Pomodoro, battery, CPU, GPU, memory, disk
  space, network speed, now playing, volume and weather ([Open-Meteo](https://open-meteo.com), no API key).
  What does not fit takes turns.
- **Weather sky.** Sun, stars, clouds, rain, snow, fog, lightning and wind are animated behind the strip.
- **Quick timer.** Start one from the strip, the tray icon or the settings window.
- **For damaged panels.** A clear-text look, a line test that tries backgrounds on the real strip, and bad
  spots you mark so that no card lands on them.
- **Display map.** Monitors are drawn as Windows arranges them, with their wallpapers.
- **Light and dark.** The window follows the Windows app theme.
- **On and off, copy.** Turn a monitor's strip off without losing its values, or copy another monitor's settings.
- **Tray app.** Open settings, pause the strips or exit from the system tray.
- **Remembers your setup.** Settings are kept per monitor and applied again when screens change.

## Install

Download `ScreenTrim-win-Setup.exe` from the
[latest release](https://github.com/amoghkini/ScreenTrim/releases/latest) and run it. It installs
for your user only, needs no administrator rights and includes .NET. The installer is not
code-signed, so Windows may warn about an unknown publisher.

The app checks for a new version when it starts, and on **Settings > Check for updates**. Once it is
downloaded, click **Restart to update**. Turn on **Settings > Start with Windows** to run it at sign-in.

## Releasing

Every push to `main` runs [the workflow](.github/workflows/release.yml): test, build, package
with [Velopack](https://velopack.io) and publish a GitHub release numbered `0.1.<run number>`.
Pull requests are tested and packaged, but not released.

## Requirements

- Windows 10 or 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) to build:
  `winget install Microsoft.DotNet.SDK.8`

## Build from source

```powershell
git clone https://github.com/amoghkini/ScreenTrim.git
cd ScreenTrim
dotnet run --project src/ScreenTrim.App
```

To build a copy you can start without a terminal:

```powershell
dotnet publish src/ScreenTrim.App -c Release -o publish
.\publish\ScreenTrim.exe
```

The published copy needs the .NET 8 Desktop Runtime on the machine that runs it.

## Using it

1. Click the damaged display on the map.
2. Move the slider for the damaged edge, for example **Bottom** to 20.
3. Switch on what the strip should show, choose a colour, and decide whether to move the taskbar and
   keep the mouse out.
4. Click **Apply**.

Right-click a display, or use its **⋯** button, to copy settings from another one, turn its strip on
or off, or **Clear this display**. Unapplied changes are kept while you move between displays.
Closing the window leaves ScreenTrim running in the tray. Double-click the tray icon to reopen it, or
right-click for **Open ScreenTrim**, **Pause strips** and **Exit**. You can also pause with **Strips
active** in the window, and quit from **Settings**.

Two opposite edges can take at most 60% together, so a screen always stays usable.

## Command line and settings

| Option | Effect |
|---|---|
| `--background` | Start in the tray without opening the window |
| `--settings <file>` | Use a different settings file |

Settings are saved in `%APPDATA%\ScreenTrim\settings.json`. Margins are percentages of the
monitor's width or height. If the file cannot be read, it is copied to `settings.json.bad`
and ScreenTrim starts with no strips.

## How it works

| Part | Technique |
|---|---|
| Reserved strip | A borderless window registered as a Windows [AppBar](https://learn.microsoft.com/windows/win32/shell/application-desktop-toolbars), the mechanism the taskbar uses |
| Taskbar | The taskbar window is moved directly, and moved again if Windows puts it back |
| Mouse | A low-level mouse hook redirects moves that would enter a strip |
| Monitor names | The Windows DisplayConfig API |

## Limitations

- **Full-screen apps** (video, games) still cover the whole monitor, including the damaged part.
- **The taskbar move is unofficial.** Windows has no API for it, so an update could break it.
  An auto-hiding taskbar is left alone.
- **Force-closing** ScreenTrim can leave the taskbar raised. Start ScreenTrim again and use **Exit**.
- **Administrator windows:** while one has focus, the mouse is not held back.
- Pop-ups such as the Start menu are placed by Windows and have not been checked on every setup.

## Troubleshooting

| Problem | Try |
|---|---|
| The mouse misbehaves | Tray icon, then **Pause strips** |
| Starting the app does nothing | It may already be running: look in the tray |
| The build says a file is in use | **Exit** ScreenTrim from the tray, then build again |
| A change to the code has no effect | **Exit** the running copy before starting the new one |

## Project layout

```
src/ScreenTrim.Core    Geometry, cursor rules and settings, with no Windows UI code
src/ScreenTrim.App     WPF window, tray icon and Windows API calls
tests/                 Unit tests for the core
```

```powershell
dotnet test      # runs the core tests
dotnet build     # builds everything, including the app
```

The tests cover the core only. The Windows behaviour has to be checked by hand on real screens.

## Ideas for later

- More widgets, such as calendar, news and live scores
- Display settings in the app: resolution, orientation, arrangement and brightness
- Full-screen support through a virtual monitor mirrored onto the good area
