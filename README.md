# ScreenTrim

Keep using a monitor with a damaged area by taking that area out of use.

## What works now

Reserve a strip on any edge of any monitor. Maximized and snapped windows stay out of it.
A taskbar on that edge is moved to sit just above the strip.
The mouse can be kept out of the strip.
The strip can be plain black or show a clock. A tray icon opens the settings, pauses the strips or exits.

Limits: full-screen apps still cover the whole monitor.
The mouse is not held back while an administrator window has focus.
Windows has no API for moving the taskbar, so a Windows update could break that part.

## Planned

A virtual monitor the size of the good area, mirrored onto the damaged one, so full screen works too.

## Build and run

Needs Windows and the .NET 8 SDK.

```
dotnet test
dotnet run --project src/ScreenTrim.App
```

Settings are saved in `%APPDATA%\ScreenTrim\settings.json`.
Options: `--background` starts without the window, `--settings <file>` uses another settings file.
