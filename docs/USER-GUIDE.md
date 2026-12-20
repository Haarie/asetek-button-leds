# User guide

This guide takes you from a fresh install to a wheel whose button LEDs react to the game.
For how it works inside, see [HOW-IT-WORKS.md](HOW-IT-WORKS.md).

Tested with: Asetek Forte Formula Pro, RaceHub 4.5.2, Windows 11.

---

## 1. What you need

- **SimHub**, installed in `C:\Program Files (x86)\SimHub` (another folder works, see step 2).
- **RaceHub**, with the wheel working normally.
- **The .NET SDK** (8 or newer), to build the plugin: `winget install Microsoft.DotNet.SDK.8`.
- **Git** (optional), to download and update the source: `winget install --id Git.Git -e`.

## 2. Build and install the plugin

1. Close SimHub completely (also from the tray).
2. Open PowerShell **as administrator** (the build copies a file into Program Files).
3. Run:
   ```
   git clone https://github.com/Haarie/asetek-button-leds.git
   cd asetek-button-leds\src
   dotnet build -c Release
   ```
   If SimHub is somewhere else: `dotnet build -c Release -p:SimHubPath="D:\Games\SimHub"`.
4. Start SimHub. It asks whether to enable the new plugin **Asetek Button LEDs**: allow it.

The build copies `AsetekButtonLeds.dll` into the SimHub folder. To update later, use the **Update now**
button on the plugin page (see [Updating](#updating)), or by hand: close SimHub, run `git pull` and build again.

## 3. First run: connect to the wheel

The plugin starts switched off and in dry-run mode, so nothing happens until you set it up.

1. Close SimHub.
2. Open `C:\Program Files (x86)\SimHub\PluginsData\Common\AsetekButtonLedsPlugin.Settings.json`
   in a text editor and set:
   ```json
   "Enabled": true,
   "DryRun": false,
   "VendorIdHex": "2433",
   "ProductIdHex": "F402",
   ```
3. Start SimHub.

`2433` / `F402` are the Forte Formula Pro wheel. For another Asetek wheel, run
`powershell -ExecutionPolicy Bypass -File tools\Find-AsetekHid.ps1` with the wheel connected and use
the wheel's ids (not the wheelbase's, which shows up as a separate device).

## 4. Install the RaceHub patch (recommended)

RaceHub keeps repainting every LED on the wheel. Without the patch the plugin wins by repeating its
colours very often, but you will still see a little flicker. The patch makes RaceHub skip the LEDs the
plugin controls.

The easy way: on the plugin page, tab **System**, click **Patch RaceHub** (see
[RaceHub patch buttons](#racehub-patch-buttons)). Doing it by hand is described in
[racehub-patch/README.md](../racehub-patch/README.md).

Apply the patch again after every RaceHub update.

## 5. Where to find the settings

You get the same page in two places:

- **Devices → Asetek RaceHub LEDs and display**: two extra tabs, **Button LEDs** and
  **Button LED effects**, next to SimHub's own LCD / LEDs / Controls tabs.
- **Additional plugins → Asetek LEDs** in the left menu, if the device tabs aren't available.

### The Button LEDs tab

The page has three parts: a bar at the top (switches, status and profile), the wheel on the left and four
tabs on the right: **LED**, **Flags**, **Idle** and **System**.

At the top:

| Control | What it does |
|---|---|
| Plugin sends to the wheel | Master switch. Off = the plugin sends nothing and RaceHub keeps every LED. |
| Only while a game runs | On = the plugin only sends while SimHub sees a running game. |
| Brightness (own rules) | Scales every colour that comes from your own rules and the flag colours (0-255). |
| Status (right) | A dot (green = sending, orange = waiting for a game, red = wheel not connected, grey = switched off), then sending or not, the game / idle state and the wheel connection (e.g. `Connected (64 B out)`, `Wheel HID interface not found`). |

Below that is a drawing of the wheel. LEDs the plugin controls glow in their live colour; LEDs RaceHub
still controls only show a faint outline.

- **Click** an LED to edit it in the **LED** tab (it opens by itself). **Ctrl+click** to select several and
  edit them together.
- **Deselect all** clears the selection.

Changes save automatically after a short pause.

### Editing an LED

1. Tick **Plugin controls this LED**. From now on RaceHub leaves it alone (when the patch is installed,
   the skip list is updated for you).
2. Choose the **Colour source**:
   - **Own rules**: a base colour plus your own rules (below).
   - **SimHub LED effects**: the colour comes from SimHub's normal LED effects editor, in the
     **Button LED effects** tab. Use this for RPM bars, flags, formulas or shared LED profiles.
3. Set the **Base colour**: shown when no rule matches. Black means off.

### Rules

Rules are checked from top to bottom; the **first rule that matches wins**. If none matches, the LED
shows its base colour.

| Field | Meaning |
|---|---|
| Name | Your label, only for you. |
| SimHub property | Any SimHub property, including the game's raw data. Type to search (see below). The live value is shown underneath. |
| Condition | Is true, Is false, >, ≥, <, ≤, =, ≠. The last six compare against the value you enter. |
| Colour | Colour while the rule matches. |
| Blink | 0 = steady. Otherwise on/off time in milliseconds (250 = fast, 500 = slow). |
| Ignore while the value is 0 | Skips the rule while the property is 0 or missing. Useful for values that only become valid after a lap, such as fuel laps. |
| Rule active | Switch a rule off without deleting it. |

**Searching for a property:** click the field and type. A list shows every SimHub property that
contains all the words you typed, for example `tyre temp` or `abs`. The word `raw` stands for the game's
raw data (`DataCorePlugin.GameRawData.…`), so `raw brake bias` finds the game's own brake-bias value.
Use ↓ and Enter, or click, to choose. With an empty field the list shows the most common properties.
Raw game data only appears while a game is running (the line under the field shows how many raw data
properties SimHub has right now); what is available differs per game.

**Add / Remove / Up / Down** manage the list. **Copy rules to selection** copies the rules of the LED
you are editing to every selected LED (handy for the four LEDs of a ring).

### Examples (included in the default settings)

| LED | Rule |
|---|---|
| PIT | `DataCorePlugin.GameData.PitLimiterOn` is true → blue, blink 250 ms |
| TC ring | `DataCorePlugin.GameData.TCActive` is true → yellow |
| OK | `DataCorePlugin.Computed.Fuel_RemainingLaps` < 2 → red, blink 400 ms (ignore 0) |
| OK | `DataCorePlugin.Computed.Fuel_RemainingLaps` < 5 → orange (ignore 0) |

The example LEDs start switched off; tick **Plugin controls this LED** to use them.

Other useful properties: `DataCorePlugin.GameData.ABSActive`, `DataCorePlugin.GameData.Flag_Yellow`,
`DataCorePlugin.GameData.Flag_Blue`, `DataCorePlugin.GameData.SpeedKmh`,
`DataCorePlugin.GameData.Gear`, `DataCorePlugin.GameData.Rpms`.

### Game profiles

The bar above the wheel picks the **profile** you are editing:

- **Default (all games)** is used by every game that has no profile of its own. Your first setup is the
  default profile.
- **New profile for <game>** gives the game currently selected in SimHub its own profile, as a copy of
  the profile shown at that moment. Change it to taste; the default stays as it was.
- The plugin switches automatically: the game selected in SimHub decides which profile is in use
  (*in use* in the list, and in the line next to the buttons). RaceHub's skip list switches with it.
- **Delete profile** removes a game's profile; that game then uses the default again.

A profile holds which LEDs the plugin controls, their colour source, base colour and rules, and the flag
settings. Shared by all profiles: brightness, flag override on/off, the idle mode and the SimHub LED
effects. To make a profile, select the game in SimHub (or start it), then click **New profile for …**.

When you edit a profile that is not in use, the wheel drawing still shows the live colours of the profile
in use; the line next to the buttons says so.

### Flags

Tab **Flags** shows the flag settings of the profile you are editing. While a flag is out, **every LED the
plugin controls** shows the flag colour instead of its own colour; LEDs RaceHub controls are not changed.
When the flag is gone, the LEDs go back to their own rules or effects.

- **Flags override all LEDs the plugin controls**: the master switch.
- One row per flag: on/off, colour (click the swatch for the palette or type `#RRGGBB`) and blink time
  in ms (0 = steady). The dot on the right lights while that flag is out, and the line above the list
  says which flag is out now.
- When several flags are out at once, the **first one in the list wins**.

| Flag | Default colour | Blink | SimHub property |
|---|---|---|---|
| Black (shown red) | red | 500 ms | `DataCorePlugin.GameData.Flag_Black` |
| Orange (meatball) | orange | 500 ms | `DataCorePlugin.GameData.Flag_Orange` |
| Blue | blue | 150 ms | `DataCorePlugin.GameData.Flag_Blue` |
| Yellow | yellow | 300 ms | `DataCorePlugin.GameData.Flag_Yellow` |
| White | white | 300 ms | `DataCorePlugin.GameData.Flag_White` |
| Chequered | white | 500 ms | `DataCorePlugin.GameData.Flag_Checkered` |
| Green | green, **off by default** | 300 ms | `DataCorePlugin.GameData.Flag_Green` |

Green is off by default because some games keep the green flag set during the whole race. Black is shown
in red, as an LED can't show black. The brightness slider also applies to flag colours. The order of the
flags can be changed in the settings file (`Flags` list).

### Idle (no game running)

Tab **Idle**. While no game runs, the LEDs the plugin controls (in the profile of the game
selected in SimHub) can show an animation instead of going dark:

| Mode | Look | Settings |
|---|---|---|
| Off | dark (RaceHub keeps the other LEDs) | |
| Static colour | one colour | colour |
| Breathing | one colour fading in and out | colour (or a list to switch through), speed |
| Rainbow wave | colours flowing across the wheel from left to right | speed |
| Scanner | a light sweeping left and right | colour (or a list to switch through), speed |
| Pneuma | the scanner, with a white flash on all LEDs at every turn (fading in and out), then the next colour of the list | list of colours, speed |

**Switch colour** (Breathing and Scanner): instead of one colour, the LEDs go through a list of colours,
the next one at every breath (at the darkest moment) or at every turn of the scanner. Click a colour in the
list to remove it, click one under *Add a colour* to add it at the end. The order of the list is the order
on the wheel.

**Pneuma** (scanner + white flash) always goes through the colour list (there is no single-colour option):
after every sweep the LEDs stay dark for a moment, then all LEDs fade in to white, hold briefly and fade
out again (about 0.45 s; brightest at the vertical centre of the wheel, dimmed to about 20% at the top
and the bottom), stay dark for another moment, and the next sweep starts in the next colour, in
the other direction. The pause at each turn is about 1.15 s; the speed slider only changes the sweep. With only one colour in the list it flashes at every turn in that same colour.

**Idle brightness** applies to all modes. The status line says *no game: idle animation* while it runs.
As soon as a game runs, the LEDs go back to their rules (and flags).

### RaceHub patch buttons

Tab **System**:

- **Patch RaceHub** applies the patch. Use it once after installing, and again after every RaceHub update.
- **Restore original** puts RaceHub's original file back.

What happens when you click:
1. Windows asks for administrator permission (RaceHub is in Program Files). Say yes.
2. The RaceHub app is closed, if it was running (its background service keeps running).
3. The patcher runs; its result appears under the buttons (green = done, red = problem).
4. RaceHub is started again, if it was running.

Clicking Patch on an already patched RaceHub is harmless: it says so and changes nothing. If RaceHub
has changed so much that the patch no longer fits, the patcher refuses and leaves RaceHub alone.

The buttons use the patcher that the plugin build copies to `SimHub\AsetekButtonLeds\RaceHubPatch\`.

### Updating

Tab **System**, under **Plugin version**:

- The version you are running: the git commit and its date (`+ local changes` when you built with
  uncommitted changes), and the result of the last update.
- When the page opens it checks GitHub once and says *Up to date* or *Update available* (with the
  latest change). **Check for updates** checks again.
- **Update now**: after you confirm, SimHub closes and an update window opens (Windows asks for
  administrator permission). It waits for SimHub to close, runs `git pull` and `dotnet build -c Release`
  in the folder you built the plugin from, checks that the new DLL is in SimHub's folder, and starts
  SimHub again. If something fails, the window stays open with the reason and SimHub starts with the
  previous version.

Requirements: the plugin must have been built from a git clone (as in step 2), and Git and the .NET SDK
must be installed. The log of the last update is `%TEMP%\AsetekButtonLeds-update.log`. The same update can
be run by hand with `tools\Update-Plugin.ps1`.

### The Button LED effects tab

SimHub's own LED effects editor, sized for all 47 wheel LEDs. It only affects LEDs whose colour source
is **SimHub LED effects**. The positions in this editor are:

| Position | LED |
|---|---|
| 1-15 | rev lights, left to right |
| 16-18 | left flags, top to bottom |
| 19-21 | right flags, top to bottom |
| 22, 23 | left arrows (outer, inner) |
| 24, 25 | right arrows (inner, outer) |
| 26-35 | FLSH, WIPR, LC, PIT, VSR, LGHT, IGN, STRT, OK, RAD |
| 36-39 | TC ring |
| 40-43 | TC2 ring |
| 44-47 | ENGINE ring |

## 6. Actions (Controls and events)

The plugin adds these actions, which you can put on a wheel button or a Stream Deck key:

| Action | What it does |
|---|---|
| `AsetekButtonLedsPlugin.ToggleEnabled` | Switch the plugin on/off. |
| `AsetekButtonLedsPlugin.IdentifyLeds` | Lights LED 1, 2, 3 … one at a time and logs each number. For mapping a new wheel. |
| `AsetekButtonLedsPlugin.IdentifyNext` / `IdentifyStop` | Step or stop the identify scan. |
| `AsetekButtonLedsPlugin.ShowBands` | 15-second colour test in fixed bands. |
| `AsetekButtonLedsPlugin.ReleaseControl` | Hands all LEDs back to the wheel (RaceHub's stored colours). |
| `AsetekButtonLedsPlugin.ReloadSettings` | Re-reads the settings file without restarting SimHub. |

Properties for dashboards: `AsetekButtonLedsPlugin.Enabled`, `.DryRun`, `.Status`, `.FramesSent`,
`.IdentifyIndex`.

## 7. Settings file reference

`SimHub\PluginsData\Common\AsetekButtonLedsPlugin.Settings.json`. Close SimHub before editing it by hand
(or use the ReloadSettings action).

| Setting | Default | Meaning |
|---|---|---|
| Enabled | false | Master switch. |
| DryRun | true | Log packets instead of sending them. |
| VendorIdHex / ProductIdHex | "" | Wheel USB ids (`2433` / `F402`). |
| InterfaceHint | "" | Optional extra filter on the HID device path, e.g. `col02`. |
| ManageRaceHubSkipList | true | Keep RaceHub's `SkipLeds.txt` equal to the LEDs the plugin controls. |
| TakeExternalControl | false | Switch the wheel's LEDs to external control on connect. |
| ReleaseState | 2 | LED state to return to after Identify / ReleaseControl (2 = standalone). |
| MinSendIntervalMs | 33 | How often colours are recalculated from game data (33 ms ≈ 30×/s). |
| RepeatHz | 120 | How often colours are repeated to the wheel (10-500). Lower it once the RaceHub patch is installed. |
| Brightness | 160 | 0-255, for colours from your own rules and flag colours. |
| FlagOverride | true | Flags override all LEDs the plugin controls. |
| Idle / IdleColor / IdleSpeed / IdleBrightness | Off / #00A0FF / 5 / 120 | Idle animation while no game runs (Off, Static, Breathing, Rainbow, Scanner, ScannerFlash = Pneuma). |
| IdleColorSwitch / IdleColors | false / 5 colours | Breathing and Scanner: switch to the next colour of the list at every breath / turn. ScannerFlash (Pneuma) always uses the list. |
| Flags | (7 flags) | Default profile: per-flag name, SimHub property, colour, blink and on/off, in priority order. |
| OnlyWhenGameRunning | true | Only send while a game is running. |
| IdentifyMaxIndex / IdentifyStepMs | 60 / 1500 | Range and speed of the identify scan. |
| Leds | (47 LEDs) | Default profile: per-LED configuration, normally edited on the page. |
| GameProfiles | [] | Game profiles: `Game` (SimHub's game name) with its own `Leds` and `Flags`. |

The SimHub LED effects are stored separately in `PluginsData\Common\AsetekButtonLeds.LedEffects.json`.

## 8. Troubleshooting

The log is in `C:\Program Files (x86)\SimHub\Logs\AsetekButtonLeds.log`. Check it first.

| Problem | What to check |
|---|---|
| Nothing lights up | `Enabled` true, `DryRun` false, the correct ids; at least one LED with **Plugin controls this LED** ticked; **Only while a game runs** with no game running. Try the ShowBands action. |
| LEDs flicker between my colour and RaceHub's | Click **Patch RaceHub**. After a RaceHub update, click it again. |
| Patch: "Patcher not found" | Build the plugin again; the build copies the patcher next to SimHub. |
| Patch: "cancelled" | The Windows permission prompt was declined. Click again and choose Yes. |
| LEDs keep blinking in a flag colour | That flag is still set in the game (the line above the flag list shows which). Switch that flag off in the list. |
| A fuel/OK LED is red at the start of a session | Tick **Ignore while the value is 0** on that rule. |
| The Button LEDs tabs are missing on the device page | Use **Additional plugins → Asetek LEDs**; the log says why the tabs couldn't be added. |
| The device page is empty | Update to the latest version (fixed) and send the log if it happens again. |
| After a SimHub update the plugin is gone | Build again: the build copies the DLL into the (new) SimHub folder. Your settings stay. |
| Update: "git pull failed" | You changed files in the source folder. Commit or undo them (`git status` shows which), then update again. |
| Update: "Version unknown" / source folder not found | The installed plugin was built without git or from another folder. Build it once by hand from the git clone; after that the button works. |
| Undo everything | Click **Restore original**, untick **Plugin sends to the wheel**, then delete `AsetekButtonLeds.dll` and the `AsetekButtonLeds` folder from the SimHub folder. |
