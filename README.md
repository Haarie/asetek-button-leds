# Asetek Button LEDs for SimHub

Game-driven colours for the **button, arrow and rotary-ring LEDs** of the Asetek Forte Formula Pro
steering wheel, from SimHub. RaceHub only hands the rev and flag LEDs to SimHub; this plugin drives the
rest of the wheel's LEDs directly over USB.

> Unofficial. Not affiliated with or supported by Asetek SimSports or SimHub. It uses an undocumented
> USB protocol and SimHub internals; a firmware, RaceHub or SimHub update can break it.

## What's in here

| Folder | What |
|---|---|
| `src/` | The SimHub plugin (C#, .NET Framework 4.8) |
| `racehub-patch/` | Optional patch so RaceHub stops painting over the LEDs the plugin controls (removes flicker) |
| `tools/Find-AsetekHid.ps1` | Lists the USB/HID ids of connected Asetek devices |
| `tools/Update-Plugin.ps1` | Updates the plugin from GitHub (used by the Update now button) |
| `docs/USER-GUIDE.md` | Install, first run, the settings page, rules, actions, troubleshooting |
| `docs/HOW-IT-WORKS.md` | Architecture, USB protocol, LED numbering, SimHub integration, RaceHub patch |
| `docs/CAPTURE-GUIDE.md` | How to verify the USB protocol with Wireshark/USBPcap |

**Start here: [User guide](docs/USER-GUIDE.md)** · [How it works](docs/HOW-IT-WORKS.md)

## Features

- **Button LEDs** and **Button LED effects** tabs inside SimHub's own *Asetek RaceHub LEDs and display*
  device (also available as the *Asetek LEDs* page under Additional plugins).
- A drawing of the wheel with every LED in its live colour. Click an LED (Ctrl+click for several) and set:
  - whether the plugin controls it (RaceHub's skip list is updated automatically),
  - its colour source: **own rules** (base colour + rules on any SimHub property, raw game data included:
    condition, colour, blink)
    or **SimHub LED effects** (SimHub's own LED effects editor: RPM, flags, formulas, profiles).
- **Flag override**: while a flag is out, all LEDs the plugin controls blink in the flag colour
  (black, orange, blue, yellow, white, chequered, green; colours, blink speed and on/off per flag).
- **Patch RaceHub / Restore original** buttons on the plugin page: no command line needed.
- **Game profiles**: a default setup for all games plus your own setup per game; switches automatically
  with the game selected in SimHub.
- **Idle animations** while no game runs: static colour, breathing, rainbow wave, scanner, or
  Pneuma (scanner with a fading white flash between colours) (breathing and scanner can switch through a list of colours).
- **Update now** button: updates the plugin from GitHub (git pull + build) and restarts SimHub.
- Sends only the LEDs you enable; the rev and flag LEDs stay with RaceHub/SimHub unless you take them over.
- Background sender with a configurable rate; actions for an LED identify scan and a colour test.

## Wheel and LED map (Forte Formula Pro)

The wheel has its own USB connection: VID `2433`, PID `F402`, interface `MI_01`, HID collection 2
(64-byte output reports, report ID 2). 47 LEDs, numbered by the firmware:

| LED number | Part |
|---|---|
| 1-10 | rev lights 6-15 (left to right) |
| 11, 12 | right arrows (inner, outer) |
| 13, 14, 15 | PIT, VSR, LGHT |
| 16, 17, 18 | right flags (top, middle, bottom) |
| 19, 20 | RAD, OK |
| 21-24 | TC2 ring |
| 25-28 | ENGINE ring |
| 29-32 | TC ring |
| 33, 34 | STRT, IGN |
| 35, 36, 37 | left flags (bottom, middle, top) |
| 38, 39, 40 | LC, WIPR, FLSH |
| 41, 42 | left arrows (outer, inner) |
| 43-47 | rev lights 1-5 (left to right) |

In the SimHub LED effects editor the positions are in a logical order instead: 1-15 rev lights left to
right, 16-21 flags, 22-25 arrows, 26-35 buttons (FLSH, WIPR, LC, PIT, VSR, LGHT, IGN, STRT, OK, RAD),
36-47 rings (TC, TC2, ENGINE).

## USB protocol (from RaceHub 4.5.2)

| Byte | Set LEDs by index |
|---|---|
| 0 | `0x02` report ID (steering wheel collection) |
| 1 | `0x52` USB_COMMAND_SET_LED |
| 2 | `0x12` USB_LED_SET_LEDS_EXTERNAL_BY_INDEX |
| 3 | refresh: 1 on the last packet of a frame |
| 4-18 | up to 15 LED numbers (1-based, 0 = unused slot) |
| 19-63 | 15 × R, G, B |

`02 52 00 <state>` sets the LED overall state (8 = external control, 2 = standalone).

## Build and install

Needs the .NET SDK and SimHub in `C:\Program Files (x86)\SimHub`
(otherwise add `-p:SimHubPath="D:\your\SimHub"`). Close SimHub, then in an administrator terminal:

```
cd src
dotnet build -c Release
```

The Release build copies `AsetekButtonLeds.dll` into the SimHub folder. Start SimHub and allow the plugin.
Settings are stored in `SimHub\PluginsData\Common\AsetekButtonLedsPlugin.Settings.json`, the LED effects in
`SimHub\PluginsData\Common\AsetekButtonLeds.LedEffects.json`, the log in `SimHub\Logs\AsetekButtonLeds.log`.

First run: set `VendorIdHex` `"2433"`, `ProductIdHex` `"F402"`, `Enabled` true and `DryRun` false in the
settings file (run `tools\Find-AsetekHid.ps1` for other Asetek wheels).

### Actions (SimHub → Controls and events)

`AsetekButtonLedsPlugin.IdentifyLeds` (lights LED 1..60 one at a time and logs the number),
`ShowBands` (15 s colour test), `ReleaseControl`, `ToggleEnabled`, `ReloadSettings`.

## RaceHub flicker

RaceHub constantly redraws all wheel LEDs. Without the patch the plugin wins by sending faster
(`RepeatHz`), which still flickers a little. With `racehub-patch/` installed, RaceHub skips the LEDs the
plugin controls: no flicker. See [racehub-patch/README.md](racehub-patch/README.md).

## Third-party

- Fonts built into the plugin: [Rajdhani](https://fonts.google.com/specimen/Rajdhani) (Indian Type Foundry) and
  [JetBrains Mono](https://www.jetbrains.com/lp/mono/), both under the SIL Open Font License 1.1
  (`src/UI/Fonts/OFL-*.txt`).
- Mono.Cecil 0.9.5 (MIT) for the RaceHub patcher, see `racehub-patch/lib/`.
