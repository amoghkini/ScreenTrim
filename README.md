# ScreenTrim

Keep using a monitor with a damaged area by taking that area out of use.

## What works now

Reserve a strip on any edge of any monitor. Maximized and snapped windows stay out of it.
The strip can be plain black or show a clock. A tray icon opens the settings, pauses the strips or exits.

Limits: full-screen apps still cover the whole monitor, the mouse can still enter the strip,
and a taskbar on that edge stays where Windows puts it.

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
