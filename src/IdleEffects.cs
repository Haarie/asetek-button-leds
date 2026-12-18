using System;

namespace AsetekButtonLeds
{
    /// <summary>Idle animations for the LEDs the plugin controls while no game runs.</summary>
    public static class IdleEffects
    {
        public static Rgb Color(PluginSettings s, int wheelIndex, DateTime now)
        {
            double t = now.TimeOfDay.TotalSeconds;
            double speed = Math.Max(1, Math.Min(10, s.IdleSpeed));
            var (x, _) = UI.WheelLayout.Center(wheelIndex);
            double u = (x - 170) / 560.0;            // 0 = left edge of the LEDs, 1 = right edge
            Rgb color = Rgb.Parse(s.IdleColor);
            Rgb result;

            switch (s.Idle)
            {
                case IdleMode.Static:
                    result = color;
                    break;

                case IdleMode.Breathing:
                {
                    double period = 6.5 - 0.55 * speed;   // 6 s (slow) .. 1 s (fast)
                    double k = 0.08 + 0.92 * (0.5 - 0.5 * Math.Cos(2 * Math.PI * t / period));
                    // A new breath starts at the darkest point: switch colour there.
                    result = SwitchColor(s, color, (long)Math.Floor(t / period)).Times(k);
                    break;
                }

                case IdleMode.Rainbow:
                {
                    double period = 20.0 / speed;         // seconds for one colour cycle
                    result = Rgb.FromHue(t / period - u * 0.8);
                    break;
                }

                case IdleMode.Scanner:
                {
                    double sweep = 3.0 - 0.25 * speed;    // seconds for one sweep (left to right)
                    double phase = (t / sweep) % 2;
                    double pos = -0.1 + 1.2 * (phase <= 1 ? phase : 2 - phase);
                    double k = Math.Max(0, 1 - Math.Abs(u - pos) / 0.14);
                    // The light turns just outside the LEDs: switch colour there.
                    result = SwitchColor(s, color, (long)Math.Floor(t / sweep)).Times(k * k);
                    break;
                }

                default:
                    result = Rgb.Off;
                    break;
            }
            return result.Scale(s.IdleBrightness);
        }

        /// <summary>With colour switching on: colour number <paramref name="cycle"/> from the list, otherwise the one colour.</summary>
        static Rgb SwitchColor(PluginSettings s, Rgb single, long cycle)
        {
            var list = s.IdleColors;
            if (!s.IdleColorSwitch || list == null || list.Count == 0) return single;
            int i = (int)(((cycle % list.Count) + list.Count) % list.Count);
            return Rgb.Parse(list[i]);
        }
    }
}
