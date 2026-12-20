using System;
using System.Globalization;

namespace AsetekButtonLeds
{
    public struct Rgb : IEquatable<Rgb>
    {
        public byte R, G, B;
        public Rgb(byte r, byte g, byte b) { R = r; G = g; B = b; }
        public static readonly Rgb Off = new Rgb(0, 0, 0);
        public static readonly Rgb White = new Rgb(255, 255, 255);

        public static Rgb Parse(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex)) return Off;
            hex = hex.Trim().TrimStart('#');
            if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return Off;
            return new Rgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        }

        public Rgb Scale(int brightness)
        {
            brightness = Math.Max(0, Math.Min(255, brightness));
            return new Rgb((byte)(R * brightness / 255), (byte)(G * brightness / 255), (byte)(B * brightness / 255));
        }

        public Rgb Times(double k)
        {
            k = Math.Max(0, Math.Min(1, k));
            return new Rgb((byte)(R * k), (byte)(G * k), (byte)(B * k));
        }

        /// <summary>Fully saturated colour for a hue of 0-1.</summary>
        public static Rgb FromHue(double hue)
        {
            hue = (hue % 1 + 1) % 1 * 6;
            int i = (int)hue;
            double f = hue - i;
            byte up = (byte)(255 * f), down = (byte)(255 * (1 - f));
            switch (i)
            {
                case 0: return new Rgb(255, up, 0);
                case 1: return new Rgb(down, 255, 0);
                case 2: return new Rgb(0, 255, up);
                case 3: return new Rgb(0, down, 255);
                case 4: return new Rgb(up, 0, 255);
                default: return new Rgb(255, 0, down);
            }
        }

        public bool Equals(Rgb o) => R == o.R && G == o.G && B == o.B;
        public override bool Equals(object obj) => obj is Rgb o && Equals(o);
        public override int GetHashCode() => (R << 16) | (G << 8) | B;
        public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
    }

    /// <summary>Turns rules + live SimHub property values into one colour per LED.</summary>
    public static class RuleEngine
    {
        public static Rgb Evaluate(LedConfig led, Func<string, object> getProperty, DateTime now)
        {
            foreach (var rule in led.Rules)
            {
                if (!rule.Enabled || string.IsNullOrWhiteSpace(rule.Property)) continue;
                object value;
                try { value = getProperty(rule.Property); }
                catch { continue; }

                if (rule.IgnoreZero && (!TryNumber(value, out var z) || Math.Abs(z) < 1e-9)) continue;
                if (!Matches(rule, value)) continue;

                return BlinkPhaseOff(rule.BlinkMs, now) ? Rgb.Off : Rgb.Parse(rule.Color);
            }
            return Rgb.Parse(led.DefaultColor);
        }

        /// <summary>
        /// The first enabled flag that is out, or null when no flag is out. Its colour already includes blinking.
        /// </summary>
        public static FlagSetting ActiveFlag(System.Collections.Generic.IEnumerable<FlagSetting> flags, Func<string, object> getProperty)
        {
            if (flags == null) return null;
            foreach (var flag in flags)
            {
                if (flag == null || !flag.Enabled || string.IsNullOrWhiteSpace(flag.Property)) continue;
                object value;
                try { value = getProperty(flag.Property); }
                catch { continue; }
                if (Truthy(value)) return flag;
            }
            return null;
        }

        public static Rgb FlagColor(FlagSetting flag, DateTime now) =>
            BlinkPhaseOff(flag.BlinkMs, now) ? Rgb.Off : Rgb.Parse(flag.Color);

        /// <summary>True during the "off" half of a blink (all LEDs share one clock, so they blink together).</summary>
        static bool BlinkPhaseOff(int blinkMs, DateTime now)
        {
            if (blinkMs <= 0) return false;
            long phase = (long)(now.TimeOfDay.TotalMilliseconds / blinkMs);
            return phase % 2 == 1;
        }

        static bool Matches(LedRule rule, object value)
        {
            switch (rule.Comparison)
            {
                case Comparison.IsTrue: return Truthy(value);
                case Comparison.IsFalse: return !Truthy(value);
            }
            if (!TryNumber(value, out var n)) return false;
            switch (rule.Comparison)
            {
                case Comparison.Greater: return n > rule.Value;
                case Comparison.GreaterOrEqual: return n >= rule.Value;
                case Comparison.Less: return n < rule.Value;
                case Comparison.LessOrEqual: return n <= rule.Value;
                case Comparison.Equal: return Math.Abs(n - rule.Value) < 1e-9;
                case Comparison.NotEqual: return Math.Abs(n - rule.Value) >= 1e-9;
            }
            return false;
        }

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is string s) return s.Length > 0 && s != "0" && !s.Equals("false", StringComparison.OrdinalIgnoreCase);
            return TryNumber(v, out var n) && Math.Abs(n) > 1e-9;
        }

        static bool TryNumber(object v, out double n)
        {
            n = 0;
            if (v == null) return false;
            if (v is bool b) { n = b ? 1 : 0; return true; }
            try { n = Convert.ToDouble(v, CultureInfo.InvariantCulture); return true; }
            catch { return false; }
        }
    }
}
