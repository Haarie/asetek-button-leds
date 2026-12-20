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
            var (x, y) = UI.WheelLayout.Center(wheelIndex);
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

                case IdleMode.ScannerFlash:
                {
                    // Pneuma: one sweep in one colour, then a pause at the turn: dark, a white flash on all LEDs
                    // (fades in, holds briefly, fades out), dark again, and the next sweep in the next colour.
                    double sweep = 3.0 - 0.25 * speed;
                    double flashHalf = FlashHold + FlashFade;
                    double pause = 2 * (FlashGap + flashHalf);
                    double cycle = sweep + pause;
                    long n = (long)Math.Floor(t / cycle);
                    double tau = t - n * cycle;           // time within this sweep + pause
                    if (tau < sweep)
                    {
                        double p = tau / sweep;
                        if (n % 2 != 0) p = 1 - p;        // every other sweep runs right to left
                        double pos = -0.15 + 1.3 * p;     // starts and ends fully outside the LEDs, so the pause is dark
                        double k = Math.Max(0, 1 - Math.Abs(u - pos) / 0.14);
                        result = ListColor(s, n, color).Times(k * k);
                    }
                    else
                    {
                        double fromMid = Math.Abs(tau - sweep - pause / 2);
                        double e = Math.Max(0, Math.Min(1, (flashHalf - fromMid) / FlashFade));
                        // Brightest at the vertical centre of the wheel, dimmed towards the top and the bottom.
                        double v = Math.Min(1, Math.Abs(y - FlashCenterY) / FlashHalfHeight);   // 0 = centre, 1 = top / bottom row
                        double c = Math.Cos(Math.PI / 2 * v);
                        double height = FlashEdge + (1 - FlashEdge) * c * c;
                        result = Rgb.White.Times(e * e * (3 - 2 * e) * height);
                    }
                    break;
                }

                default:
                    result = Rgb.Off;
                    break;
            }
            return result.Scale(s.IdleBrightness);
        }

        // Pneuma timing (seconds)
        const double FlashGap = 0.35;    // dark before and after the flash
        const double FlashHold = 0.04;   // half the time the flash stays at full white
        const double FlashFade = 0.18;   // fade in / fade out of the flash
        // Flash brightness over the height of the wheel (drawing coordinates: LEDs run from y 75 to y 481)
        const double FlashCenterY = 278, FlashHalfHeight = 203;
        const double FlashEdge = 0.03;   // brightness at the top and bottom, as part of the centre

        /// <summary>Colour number <paramref name="cycle"/> from the list (the one colour if the list is empty).</summary>
        static Rgb ListColor(PluginSettings s, long cycle, Rgb single)
        {
            var list = s.IdleColors;
            if (list == null || list.Count == 0) return single;
            int i = (int)(((cycle % list.Count) + list.Count) % list.Count);
            return Rgb.Parse(list[i]);
        }

        /// <summary>With colour switching on: colour number <paramref name="cycle"/> from the list, otherwise the one colour.</summary>
        static Rgb SwitchColor(PluginSettings s, Rgb single, long cycle)
        {
            return s.IdleColorSwitch ? ListColor(s, cycle, single) : single;
        }
    }
}
