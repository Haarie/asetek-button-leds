# RaceHub LED patch

Makes RaceHub skip the wheel LEDs listed in `SkipLeds.txt`, so the AsetekButtonLeds SimHub plugin can drive
them without flicker. Unofficial and not supported by Asetek; use at your own risk.

## What it changes

One added call in `SteeringWheelCommunicationService.SetAllLedColorsOnWheel` inside RaceHub's
`Assembly-CSharp.dll`: after RaceHub reads an LED's number it asks `AsetekLedFilter.dll` whether to send it.
Listed LEDs get slot number 0 ("unused") and the wheel ignores them. Nothing else in RaceHub changes
(checked on 4.5.2: all other methods and type layouts identical; the old Mono.Cecil drops 17 compiler-only
`NullableAttribute` entries that nothing reads at runtime). The patcher refuses to patch if RaceHub's code
doesn't look as expected.

## Easiest: from SimHub

The plugin page has **Patch RaceHub** and **Restore original** buttons (with no LED selected). They do
the steps below for you. The rest of this page is for doing it by hand.

## Build

```
cd patcher
dotnet build -c Release
```

Output in `patcher\bin\Release\net48\`: `RaceHubLedPatcher.exe`, `AsetekLedFilter.dll`, `Mono.Cecil.dll`.

## Install

1. Close RaceHub completely (also the tray icon).
2. Copy `SkipLeds.txt` to `%APPDATA%\Asetek SimSports\RaceHub\` (the plugin keeps it up to date afterwards).
3. Run `RaceHubLedPatcher.exe` as administrator. It backs up `Assembly-CSharp.dll` as
   `Assembly-CSharp.dll.orig` and copies `AsetekLedFilter.dll` into RaceHub's Managed folder.
4. Start RaceHub.

Run the patcher again after every RaceHub update.

## Undo

- Temporarily: empty `SkipLeds.txt` (RaceHub picks it up within a second).
- Fully: `RaceHubLedPatcher.exe --restore` (as administrator), or reinstall RaceHub.

## Third-party

`lib/Mono.Cecil.dll` is Mono.Cecil 0.9.5 by Jb Evain, MIT licence: see `lib/MONO.CECIL-LICENSE.txt`.
