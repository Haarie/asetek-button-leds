using System;
using System.Collections.Generic;

namespace AsetekButtonLeds.Transport
{
    /// <summary>
    /// Packet format for Asetek steering wheel LEDs, taken from RaceHub 4.5.2
    /// (SteeringWheelCommunicationService.SetAllLedColorsOnWheel / SetLedOverallState).
    ///
    /// All packets are 64-byte HID reports on the wheel's own USB interface, report ID 2
    /// ("DeviceCollection 2" = steering wheel collection in RaceHub).
    ///
    /// Set LEDs by index (what RaceHub uses to stream every wheel LED, SimHub rev/flag colours included):
    ///   [0]      0x02  report ID / UsbCollection
    ///   [1]      0x52  USB_COMMAND_SET_LED
    ///   [2]      0x12  USB_LED_SET_LEDS_EXTERNAL_BY_INDEX
    ///   [3]      RefreshLeds: 1 on the last packet of a frame, 0 before
    ///   [4..18]  15 LED indexes, 1-based (RaceHub: HIO_LED.Index + 1); 0 = unused slot
    ///   [19..63] 15 x (R, G, B)
    ///
    /// Set LED overall state (needed when the wheel is not already under external control):
    ///   [0] 0x02  [1] 0x52  [2] 0x00 USB_LED_SET_OVERALL_STATE  [3] state (8 = LED_EXTERNAL_CONTROL, 2 = standalone)
    ///
    /// Not implemented: wheels that hang behind the wheelbase over CAN ("HiCan", UsbConnectionType 2).
    /// Those use command 0x13 (by sequence) wrapped in a WheelbaseHiCanCommandPacket to the base.
    /// </summary>
    public static class AsetekProtocol
    {
        public const byte ReportId = 0x02;
        public const byte CmdSetLed = 0x52;
        public const byte LedSetOverallState = 0x00;
        public const byte LedSetExternalByIndex = 0x12;
        public const byte StateExternalControl = 8;
        public const byte StateStandalone = 2;
        public const int PacketSize = 64;
        public const int LedsPerPacket = 15;

        public static bool IsImplemented => true;

        /// <summary>Builds the packets for a set of (1-based wheel LED index, colour) pairs.</summary>
        public static List<byte[]> BuildSetLeds(IList<KeyValuePair<int, Rgb>> leds)
        {
            var packets = new List<byte[]>();
            for (int start = 0; start < leds.Count; start += LedsPerPacket)
            {
                var p = new byte[PacketSize];
                p[0] = ReportId;
                p[1] = CmdSetLed;
                p[2] = LedSetExternalByIndex;
                int n = Math.Min(LedsPerPacket, leds.Count - start);
                p[3] = (byte)(start + n >= leds.Count ? 1 : 0); // refresh on the last packet
                for (int i = 0; i < n; i++)
                {
                    var (index, c) = (leds[start + i].Key, leds[start + i].Value);
                    if (index < 1 || index > 255) throw new ArgumentOutOfRangeException(nameof(leds), "LED index must be 1-255");
                    p[4 + i] = (byte)index;
                    p[19 + i * 3] = c.R;
                    p[20 + i * 3] = c.G;
                    p[21 + i * 3] = c.B;
                }
                packets.Add(p);
            }
            return packets;
        }

        public static byte[] BuildSetOverallState(byte state)
        {
            var p = new byte[PacketSize];
            p[0] = ReportId;
            p[1] = CmdSetLed;
            p[2] = LedSetOverallState;
            p[3] = state;
            return p;
        }
    }
}
