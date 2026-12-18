# How it works

Technical notes for anyone who wants to change the plugin, support another wheel, or understand why
it is built this way. For installation and use, see [USER-GUIDE.md](USER-GUIDE.md).

## Overview

```
 game ──► SimHub ──► AsetekButtonLeds plugin ──► USB HID ──► wheel (button / ring / arrow LEDs)
                         ▲            │
                         │            └──► SkipLeds.txt ──► patched RaceHub skips those LEDs
              SimHub LED effects
              (RGBLedsDriver)
```

RaceHub owns the wheel. When SimHub is running it hands SimHub only the rev and flag LEDs. The plugin
therefore talks to the wheel itself, over the same USB HID interface RaceHub uses, and only for the LEDs
you enabled.

## Source layout

| File | Role |
|---|---|
| `src/AsetekButtonLedsPlugin.cs` | SimHub plugin entry point: settings, the per-frame loop, actions, properties, the log, skip-list sync. |
| `src/Settings.cs` | Settings model (`PluginSettings`, `LedConfig`, `LedRule`), saved as JSON by SimHub. |
| `src/LedLayout.cs` | Map of the 47 LEDs: firmware number ↔ label ↔ effects-editor position; default example rules. |
| `src/IdleEffects.cs` | The idle animations (static, breathing, rainbow, scanner). |
| `src/RuleEngine.cs` | Evaluates an LED's rules against SimHub properties: first match wins, blinking, ignore-zero, brightness. |
| `src/RaceHubPatch.cs` | Runs the patcher for the Patch / Restore buttons (as administrator) and restarts RaceHub. |
| `src/PluginUpdater.cs` | Version info, the GitHub check and starting the update for the Update now button. |
| `src/SimHubLedsEngine.cs` | Wraps SimHub's own LED effects engine (`RGBLedsDriver`) so LEDs can take their colour from it. |
| `src/Transport/AsetekProtocol.cs` | Builds the USB packets. |
| `src/Transport/HidDevice.cs` | Minimal Windows HID access (SetupAPI / hid.dll P/Invoke), opened shared with RaceHub. |
| `src/Transport/WheelLedSender.cs` | Background thread that finds the wheel, sends frames and repeats them. |
| `src/UI/WheelLayout.cs` | Geometry of the wheel drawing (900 × 600 units). |
| `src/UI/WheelPage.cs` | The WPF settings page, built in code. |
| `src/UI/ButtonLedsDevicePart.cs` | Adds the two tabs to SimHub's Asetek device page. |
| `racehub-patch/` | RaceHub patcher and filter, see below. |
| `tools/Update-Plugin.ps1` | The update script used by the Update now button. |

## The per-frame loop

SimHub calls `DataUpdate` about 60 times per second. At most every `MinSendIntervalMs`:

0. Pick the profile: the `GameProfiles` entry whose `Game` equals SimHub's current game (`GameData.GameName`),
   otherwise the default (`Leds` / `Flags`). When the profile changes, the RaceHub skip list is rewritten.
1. No game running and an idle mode set: every LED the plugin controls gets its idle colour
   (`IdleEffects.cs`, using the LED positions of the wheel drawing for the rainbow and scanner); steps 2-3
   are skipped. No game, no idle mode and `OnlyWhenGameRunning` set: send nothing.
2. Check the flags (when `FlagOverride` is on): the first enabled flag in `Flags` whose property is true
   is the active flag. While a flag is out, every LED the plugin controls gets the flag colour (blinking
   on the shared clock, scaled by `Brightness`) and step 3 is skipped for those LEDs.
3. For every other LED with **Plugin controls this LED** ticked, work out its colour:
   - **Own rules**: `RuleEngine.Evaluate` walks the rules top to bottom. The first enabled rule whose
     condition matches gives the colour; if it has `BlinkMs`, the colour alternates with off on a
     shared clock. With `IgnoreZero`, a rule is skipped while its property is 0 or missing. No match:
     the base colour. The result is scaled by `Brightness`.
   - **SimHub LED effects**: the colour at that LED's position in SimHub's effects result.
4. Hand the frame (LED number → colour) to `WheelLedSender`.

`WheelLedSender` runs on its own thread. It opens the wheel, sends each new frame, and repeats the
current frame `RepeatHz` times per second (with a 1 ms Windows timer for accurate timing), so the
plugin's colours keep winning if RaceHub writes the same LEDs. It logs the achieved frames per second
every 30 seconds.

Every 5 seconds the plugin also tries to add its tabs to SimHub's Asetek device (see below).

## USB protocol

The Forte Formula Pro wheel has its own USB connection, separate from the wheelbase
(wheel: VID `2433`, PID `F402`, interface `MI_01`; base: PID `F301`, not used). Its HID interface has
several collections; the command channel is the one with **64-byte output reports, report ID 2**
(collection 2 / `col02`). The plugin picks the first matching interface with 64-byte output reports.

The commands come from RaceHub 4.5.2.

**Set LEDs by index**: up to 15 LEDs per packet.

| Byte | Value |
|---|---|
| 0 | `0x02` report ID |
| 1 | `0x52` USB_COMMAND_SET_LED |
| 2 | `0x12` USB_LED_SET_LEDS_EXTERNAL_BY_INDEX |
| 3 | refresh flag: 1 on the last packet of a frame |
| 4-18 | 15 LED numbers, 1-based; 0 = unused slot |
| 19-63 | 15 × R, G, B |

A full frame of 47 LEDs takes 4 packets.

**Set LED overall state**: `02 52 00 <state>`. 8 = external control (the wheel shows colours from
USB), 2 = standalone (the wheel shows the colours stored by RaceHub). The wheel ignores LED packets
until it is in external control. RaceHub normally switches it; Identify does it itself and switches back
to `ReleaseState` afterwards.

## LED numbering

The firmware numbers the LEDs in the order they are wired. That order differs from the order in SimHub's
effects editor, which is grouped logically. `LedLayout` holds both.

| Firmware number | LED | Effects position |
|---|---|---|
| 43-47 | rev lights 1-5 | 1-5 |
| 1-10 | rev lights 6-15 | 6-15 |
| 37, 36, 35 | left flags top, middle, bottom | 16-18 |
| 16, 17, 18 | right flags top, middle, bottom | 19-21 |
| 41, 42 | left arrows outer, inner | 22, 23 |
| 11, 12 | right arrows inner, outer | 24, 25 |
| 40, 39, 38 | FLSH, WIPR, LC | 26-28 |
| 13, 14, 15 | PIT, VSR, LGHT | 29-31 |
| 34, 33 | IGN, STRT | 32, 33 |
| 20, 19 | OK, RAD | 34, 35 |
| 29-32 | TC ring | 36-39 |
| 21-24 | TC2 ring | 40-43 |
| 25-28 | ENGINE ring | 44-47 |

The numbers were found with the IdentifyLeds action and checked against video of the wheel. For another
Asetek wheel, run IdentifyLeds and adapt `LedLayout.Map` and `UI/WheelLayout.cs`.

## SimHub integration

- **Plugin page**: `IWPFSettingsV2`, left menu "Asetek LEDs".
- **Device tabs**: SimHub's Asetek device (`AsetekCompositeDeviceInstance`) is a composite device with a
  public list of parts. The plugin adds its own `CompositableDeviceInstance` (`ButtonLedsDevicePart`)
  to that list; SimHub then shows its `GetSettingsControls` as extra tabs ("Button LEDs" and
  "Button LED effects"). The part stores nothing in SimHub's device file. If this fails (for example
  after a SimHub change), the plugin logs it and you still have the plugin page.
- **LED effects**: a private `RGBLedsDriver` (SimHub's LED effects engine) with its own file
  `AsetekButtonLeds.LedEffects.json` and a forced LED count of 47 (set by reflection, as the setter
  is internal). Its editor control is shared between the plugin page and the device tab, so it is
  detached from its old parent before it is shown (a WPF element can only have one parent).
- **Settings**: `ReadCommonSettings` / `SaveCommonSettings`, i.e.
  `PluginsData\Common\AsetekButtonLedsPlugin.Settings.json`. The page saves 600 ms after the last change.

Why not a normal SimHub LED device? SimHub's custom-device support only accepts a fixed list of known
protocols, and none of them is Asetek's.

## Version info and updates

The build (`EmbedGitInfo` in the csproj) runs git and stores four values in the DLL as
`AssemblyMetadata`: `GitCommit`, `GitCommitDate`, `GitDirty` (uncommitted changes) and `SourceDir`
(the `src` folder it was built from). Without git the build still works; the version is then unknown.

**Check for updates** calls GitHub's compare API (`/repos/Haarie/asetek-button-leds/compare/<commit>...main`):
`identical` = up to date, `ahead` = update available (number of commits and the latest message),
`behind` = this build is newer, 404 = this build's commit is not on GitHub.

**Update now**:
1. copies `tools\Update-Plugin.ps1` from the source folder to `%TEMP%` (git pull may change the original);
2. starts it with PowerShell as administrator, with the repository folder, SimHub's exe and process id;
3. closes SimHub (`Application.Shutdown`), as the loaded plugin DLL can't be replaced;
4. the script waits for SimHub to exit (and stops it after 60 s), runs `git pull --ff-only` and
   `dotnet build -c Release -p:SimHubPath=<SimHub folder>`, checks the DLL hash in SimHub's folder,
   writes `RESULT: OK <commit>` or `RESULT: FAILED <reason>` to `%TEMP%\AsetekButtonLeds-update.log`,
   and starts SimHub again through Explorer, so SimHub does not run as administrator.

## The RaceHub patch

RaceHub (a Unity app) sends every LED of the wheel many times per second from
`SteeringWheelCommunicationService.SetAllLedColorsOnWheel`. Even with the plugin's fast repeats, you
see the colour switch between RaceHub's and the plugin's: flicker.

The patcher uses Mono.Cecil to insert a single call into that method in RaceHub's
`Assembly-CSharp.dll`:

```
callvirt HumanInterfaceVisual::get_Index      // existing: LED number
call     AsetekLedFilter.LedFilter::Map(int)  // added: returns 0 for LEDs to skip
```

`AsetekLedFilter.Map` returns 0 for LED numbers listed in
`%APPDATA%\Asetek SimSports\RaceHub\SkipLeds.txt` (checked about once a second, no restart needed) and the number itself
otherwise. Slot 0 means "unused", so the wheel ignores those slots, and the plugin is the only one
writing those LEDs. The plugin rewrites `SkipLeds.txt` whenever you change which LEDs it controls
(`ManageRaceHubSkipList`).

### Patch / Restore buttons

The plugin build also builds the patcher and copies it to `SimHub\AsetekButtonLeds\RaceHubPatch\`.
The buttons (`RaceHubPatch.cs`):

1. note whether the RaceHub app is running: the Unity program `Build\RaceHub™.exe` (an exe with a
   `<name>_Data` folder next to it), not RaceHub's background service `Common Data\RaceHub_Service.exe`;
2. start `RaceHubLedPatcher.exe [--restore] --close-racehub --log <temp file>` with the `runas` verb,
   so Windows asks for administrator rights (declining shows "cancelled");
3. the patcher closes the programs in RaceHub's `Build` folder (the app and its crash handler, which lock
   its DLLs while running; the background service keeps running),
   patches or restores, and writes its messages to the log file;
4. the plugin shows those messages on the page and in its log, and starts `RaceHub™.exe` again as the
   normal user if it was running before.

Patcher command line:

```
RaceHubLedPatcher.exe [path to Assembly-CSharp.dll] [--restore] [--close-racehub] [--log <file>]
```

Safety measures in the patcher:
- it checks that the method looks exactly as expected and refuses otherwise;
- it backs up the original as `Assembly-CSharp.dll.orig`, only after the patched file was written;
- `--restore` puts the original back.

Verified on RaceHub 4.5.2: only the target method changes (IL 440 → 445 bytes); all type layouts are
identical. The old Mono.Cecil 0.9.5 drops 17 compiler-only `NullableAttribute` entries, which nothing
reads at runtime. The filter targets .NET Framework with no dependencies, so it loads in RaceHub's Mono
runtime.

## Building without SimHub

The plugin compiles against SimHub's own DLLs (`SimHub.Plugins`, `GameReaderCommon`, `WoteverCommon`),
which are not in this repository. Point `SimHubPath` at a SimHub installation. The RaceHub patch
projects build on their own.

## Supporting another wheel

1. Find the wheel's ids with `tools\Find-AsetekHid.ps1` and put them in the settings.
2. Run IdentifyLeds and write down which LED lights at each number.
3. Update `LedLayout.Map` (numbers and labels) and the drawing in `UI/WheelLayout.cs`.
4. Check whether the wheel uses the same packets. [CAPTURE-GUIDE.md](CAPTURE-GUIDE.md) explains how to
   record RaceHub's USB traffic with Wireshark/USBPcap.
