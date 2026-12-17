using System.Collections.Generic;

namespace AsetekButtonLeds
{
    /// <summary>
    /// LED map of the Asetek Forte Formula Pro (47 LEDs), measured with the IdentifyLeds scan (Dec 2026).
    /// The firmware numbers the right half first, then the rotaries, then the left half (mirrored).
    /// All LEDs start disabled; set Enabled = true on the ones the plugin should drive.
    /// </summary>
    public static class LedLayout
    {
        /// <summary>
        /// LED positions in the SimHub LED editor (position 1 = first entry): rev bar left to right, flags,
        /// arrows, buttons, rings. Fixed order, independent of the order in the settings file.
        /// </summary>
        public static (int Index, string Label)[] Positions => Map;

        public static string PositionsText() =>
            "1-15 rev lights (left to right) · 16-18 left flags (top to bottom) · 19-21 right flags (top to bottom) · " +
            "22-23 left arrows (outer, inner) · 24-25 right arrows (inner, outer) · 26 FLSH · 27 WIPR · 28 LC · " +
            "29 PIT · 30 VSR · 31 LGHT · 32 IGN · 33 STRT · 34 OK · 35 RAD · 36-39 TC ring · 40-43 TC2 ring · 44-47 ENGINE ring";

        static readonly (int Index, string Label)[] Map =
        {
            // Rev lights, left to right: 43-47 then 1-10
            (43, "Rev 1"), (44, "Rev 2"), (45, "Rev 3"), (46, "Rev 4"), (47, "Rev 5"),
            (1, "Rev 6"), (2, "Rev 7"), (3, "Rev 8"), (4, "Rev 9"), (5, "Rev 10"),
            (6, "Rev 11"), (7, "Rev 12"), (8, "Rev 13"), (9, "Rev 14"), (10, "Rev 15"),

            // Flags
            (37, "Flag left top"), (36, "Flag left middle"), (35, "Flag left bottom"),
            (16, "Flag right top"), (17, "Flag right middle"), (18, "Flag right bottom"),

            // Arrows next to the top buttons
            (41, "Arrow left outer"), (42, "Arrow left inner"),
            (11, "Arrow right inner"), (12, "Arrow right outer"),

            // Buttons
            (40, "FLSH"), (39, "WIPR"), (38, "LC"),
            (13, "PIT"), (14, "VSR"), (15, "LGHT"),
            (34, "IGN"), (33, "STRT"),
            (20, "OK"), (19, "RAD"),

            // Rotary rings, 4 LEDs each
            (29, "TC ring 1"), (30, "TC ring 2"), (31, "TC ring 3"), (32, "TC ring 4"),
            (21, "TC2 ring 1"), (22, "TC2 ring 2"), (23, "TC2 ring 3"), (24, "TC2 ring 4"),
            (25, "ENGINE ring 1"), (26, "ENGINE ring 2"), (27, "ENGINE ring 3"), (28, "ENGINE ring 4"),
        };

        public static List<LedConfig> CreateDefault()
        {
            var leds = new List<LedConfig>();
            foreach (var (index, label) in Map)
                leds.Add(new LedConfig { Index = index, Label = label, DefaultColor = "#00FFFF" });

            // Example rules (LEDs stay disabled until you switch them on).
            Find(leds, "PIT").Rules.Add(new LedRule { Name = "Pit limiter on", Property = "DataCorePlugin.GameData.PitLimiterOn", Comparison = Comparison.IsTrue, Color = "#0060FF", BlinkMs = 250 });
            foreach (var l in leds.FindAll(x => x.Label.StartsWith("TC ring")))
                l.Rules.Add(new LedRule { Name = "TC active", Property = "DataCorePlugin.GameData.TCActive", Comparison = Comparison.IsTrue, Color = "#FFD000" });
            var ok = Find(leds, "OK");
            ok.Rules.Add(new LedRule { Name = "Fuel critical", Property = "DataCorePlugin.Computed.Fuel_RemainingLaps", Comparison = Comparison.Less, Value = 2, Color = "#FF0000", BlinkMs = 400, IgnoreZero = true });
            ok.Rules.Add(new LedRule { Name = "Fuel low", Property = "DataCorePlugin.Computed.Fuel_RemainingLaps", Comparison = Comparison.Less, Value = 5, Color = "#FF6000", IgnoreZero = true });

            return leds;
        }

        /// <summary>Adds LEDs from the map that an older settings file doesn't have yet (disabled).</summary>
        public static void AddMissing(List<LedConfig> leds)
        {
            foreach (var (index, label) in Map)
                if (!leds.Exists(l => l.Index == index))
                    leds.Add(new LedConfig { Index = index, Label = label, DefaultColor = "#00FFFF" });
        }

        public static string LabelOf(int index)
        {
            foreach (var (i, label) in Map) if (i == index) return label;
            return "LED " + index;
        }

        static LedConfig Find(List<LedConfig> leds, string label) => leds.Find(l => l.Label == label);
    }
}
