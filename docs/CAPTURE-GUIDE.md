# Capturing the LED packets (only if the plugin doesn't work)

The packet format is already known from RaceHub's code (see README). Use this guide only to
check it after an Asetek update, or if your wheel turns out to talk through the wheelbase.

What we know (from RaceHub 4.5.2):

- Wheels with their own USB connection get 64-byte HID reports (report ID 2) directly.
  Wheels behind the **wheelbase** get the same LED commands wrapped for the base and
  forwarded over CAN ("HiCan" in RaceHub's code).
- The firmware has dedicated commands for push-button LEDs, switch LEDs, rotary LEDs,
  and an "external, set LEDs by index" command (the one used for SimHub's rev/flag colours).
- Your wheel has 10 push-button LEDs, 4 switch LEDs (2 left, 2 right), 3 rotaries x 4 LEDs,
  15 rev LEDs and 6 flag LEDs. Wheel firmware 1.22.135.

## 1. Find the wheelbase's HID interface

Run `tools\Find-AsetekHid.ps1` in PowerShell and keep the output (VID/PID in the InstanceId,
e.g. `HID\VID_xxxx&PID_yyyy&MI_02\...`). There may be several interfaces (gamepad, config).

## 2. Install the capture tools

1. Install **Wireshark** (wireshark.org) and tick **USBPcap** during setup.
2. Reboot (USBPcap needs it).

## 3. Record three short captures

Close SimHub for captures A and B so only RaceHub talks to the base.
Start each capture in Wireshark on the **USBPcap** interface the wheelbase is on
(if unsure, try each USBPcapN and look for traffic when you move the wheel).

**A. One button, one colour change**
1. Start capture. Wait 3 s.
2. In RaceHub > Steering Wheel > Button Configuration > *Unpressed*, select **one** button
   (e.g. the top-left one) and set it to pure red (255,0,0). Wait 3 s.
3. Set the same button to pure green (0,255,0). Wait 3 s. Then pure blue (0,0,255).
4. Stop capture, File > Save As `A_one_button.pcapng`.

**B. A different button**
Same as A but with a button on the other side of the wheel. Save as `B_other_button.pcapng`.
(Comparing A and B shows which byte is the button index.)

**C. SimHub driving the flag LEDs**
1. Start SimHub with the Asetek RaceHub device, flags set to SimHub in RaceHub.
2. Start capture, use SimHub's LED test/preview to flash the flag LEDs a few colours.
3. Stop, save as `C_simhub_flags.pcapng`.
(This shows the "external by index" command, which may also accept button LED indexes:
 the cleanest route if it works.)

Put the three `.pcapng` files plus the script output in a folder and share it with Claude
(add the folder in the Claude app). Captures only contain USB traffic for the selected bus.

## Safety notes

- We only replay the same kind of LED commands RaceHub already sends. No firmware or
  configuration writes.
- Keep RaceHub's firmware updater closed while experimenting.
- A later Asetek firmware update can change the packet format; the plugin will then need
  a new capture.
