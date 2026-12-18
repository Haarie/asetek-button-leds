using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace AsetekButtonLeds
{
    [JsonConverter(typeof(StringEnumConverter))]
    public enum Comparison
    {
        IsTrue,       // property is true / non-zero / non-empty
        IsFalse,
        Greater,
        GreaterOrEqual,
        Less,
        LessOrEqual,
        Equal,
        NotEqual
    }

    [JsonConverter(typeof(StringEnumConverter))]
    public enum LedSource
    {
        Rules,    // the plugin's own base colour + rules
        SimHub    // SimHub's LED effects (tab "SimHub LED effects")
    }

    /// <summary>One rule: when the property matches, show this colour. First matching rule wins.</summary>
    public class LedRule
    {
        public string Name { get; set; } = "";
        public string Property { get; set; } = "";      // any SimHub property, e.g. "DataCorePlugin.GameData.ABSActive"
        public Comparison Comparison { get; set; } = Comparison.IsTrue;
        public double Value { get; set; }
        public string Color { get; set; } = "#FF0000";  // #RRGGBB
        public int BlinkMs { get; set; }                // 0 = steady; otherwise on/off half-period
        public bool Enabled { get; set; } = true;

        /// <summary>Skip this rule while the property is 0 or missing (e.g. fuel laps before the first lap is timed).</summary>
        public bool IgnoreZero { get; set; }
    }

    public class LedConfig
    {
        /// <summary>Only enabled LEDs are sent; all others stay with RaceHub / SimHub.</summary>
        public bool Enabled { get; set; }

        /// <summary>Wheel LED index, 1-based, as the firmware numbers them. Find it with the IdentifyLeds action.</summary>
        public int Index { get; set; }

        public string Label { get; set; } = "";

        /// <summary>Where this LED's colour comes from.</summary>
        public LedSource Source { get; set; } = LedSource.Rules;

        public string DefaultColor { get; set; } = "#00FFFF";
        public List<LedRule> Rules { get; set; } = new List<LedRule>();
    }

    /// <summary>A flag that overrides the colour of every LED the plugin controls while it is out.</summary>
    public class FlagSetting
    {
        public string Name { get; set; } = "";
        public string Property { get; set; } = "";      // e.g. "DataCorePlugin.GameData.Flag_Yellow"
        public string Color { get; set; } = "#FFD000";
        public int BlinkMs { get; set; } = 300;         // 0 = steady
        public bool Enabled { get; set; } = true;

        public static List<FlagSetting> CreateDefault() => new List<FlagSetting>
        {
            // Highest priority first: when several flags are out, the first one wins.
            new FlagSetting { Name = "Black (shown red)", Property = "DataCorePlugin.GameData.Flag_Black", Color = "#FF0000", BlinkMs = 500 },
            new FlagSetting { Name = "Orange (meatball)", Property = "DataCorePlugin.GameData.Flag_Orange", Color = "#FF6000", BlinkMs = 500 },
            new FlagSetting { Name = "Blue", Property = "DataCorePlugin.GameData.Flag_Blue", Color = "#0040FF", BlinkMs = 150 },
            new FlagSetting { Name = "Yellow", Property = "DataCorePlugin.GameData.Flag_Yellow", Color = "#FFC000", BlinkMs = 300 },
            new FlagSetting { Name = "White", Property = "DataCorePlugin.GameData.Flag_White", Color = "#FFFFFF", BlinkMs = 300 },
            new FlagSetting { Name = "Chequered", Property = "DataCorePlugin.GameData.Flag_Checkered", Color = "#FFFFFF", BlinkMs = 500 },
            // Off by default: some games keep the green flag set during the whole race.
            new FlagSetting { Name = "Green", Property = "DataCorePlugin.GameData.Flag_Green", Color = "#00FF00", BlinkMs = 300, Enabled = false },
        };
    }

    public class PluginSettings
    {
        /// <summary>Master switch. When false the plugin sends nothing and RaceHub keeps control.</summary>
        public bool Enabled { get; set; } = false;

        /// <summary>Keep RaceHub's skip list (%APPDATA%\Asetek SimSports\RaceHub\SkipLeds.txt) equal to the enabled LEDs.</summary>
        public bool ManageRaceHubSkipList { get; set; } = true;

        /// <summary>Log the packets instead of sending them.</summary>
        public bool DryRun { get; set; } = true;

        /// <summary>Steering wheel HID device (its own USB connection), from tools\Find-AsetekHid.ps1.</summary>
        public string VendorIdHex { get; set; } = "";
        public string ProductIdHex { get; set; } = "";
        public string InterfaceHint { get; set; } = "";  // optional extra filter on the device path, e.g. "col02"

        /// <summary>Switch the wheel's LEDs to external control on connect (RaceHub does this when SimHub/game LEDs run).</summary>
        public bool TakeExternalControl { get; set; } = false;

        /// <summary>LED state to return to after Identify / ReleaseControl (2 = standalone: wheel shows RaceHub's stored colours).</summary>
        public int ReleaseState { get; set; } = 2;

        /// <summary>How often the colours are recalculated from game data.</summary>
        public int MinSendIntervalMs { get; set; } = 33;

        /// <summary>How often the current colours are repeated to the wheel, to stay on top of RaceHub (10-500).</summary>
        public int RepeatHz { get; set; } = 120;

        /// <summary>0-255, applied to every colour.</summary>
        public int Brightness { get; set; } = 160;

        public bool OnlyWhenGameRunning { get; set; } = true;

        /// <summary>IdentifyLeds lights index 1..this, one at a time.</summary>
        public int IdentifyMaxIndex { get; set; } = 60;
        public int IdentifyStepMs { get; set; } = 1500;

        /// <summary>While a flag is out, all LEDs the plugin controls show the flag colour.</summary>
        public bool FlagOverride { get; set; } = true;

        // Left null on purpose: Json.NET would append saved items to a pre-filled list.
        public List<FlagSetting> Flags { get; set; }
        public List<LedConfig> Leds { get; set; }
    }
}
