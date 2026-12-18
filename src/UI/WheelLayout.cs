namespace AsetekButtonLeds.UI
{
    /// <summary>
    /// Geometry of the Forte Formula Pro drawing on the Wheel tab (canvas 900 x 600), styled after RaceHub's
    /// wheel view. Plain data, no WPF types, so the same layout can also be rendered for previews.
    /// Path strings use the SVG/WPF path mini-language.
    /// </summary>
    public static class WheelLayout
    {
        public const double Width = 900, Height = 600;

        /// <summary>Wheel body with the two hand openings (even-odd fill).</summary>
        public const string BodyPath =
            "M 290,70 Q 290,40 325,40 L 575,40 Q 610,40 610,70 " +
            "C 640,80 690,84 740,94 C 800,106 836,150 846,210 L 860,330 C 870,420 850,500 800,520 " +
            "C 770,530 745,515 735,490 L 700,440 C 680,470 640,518 590,532 L 310,532 " +
            "C 260,518 220,470 200,440 L 165,490 C 155,515 130,530 100,520 C 50,500 30,420 40,330 " +
            "L 54,210 C 64,150 100,106 160,94 C 210,84 260,80 290,70 Z " +
            "M 105,345 A 45,75 0 1 0 195,345 A 45,75 0 1 0 105,345 Z " +
            "M 705,345 A 45,75 0 1 0 795,345 A 45,75 0 1 0 705,345 Z";

        /// <summary>Rubber grips (outer edges of the wheel, below the shoulders).</summary>
        public const string GripLeftPath =
            "M 50,250 L 40,330 C 30,420 50,500 100,520 C 130,530 156,512 165,490 L 150,452 " +
            "C 118,440 98,400 98,340 C 98,300 84,262 50,250 Z";
        public const string GripRightPath =
            "M 850,250 L 860,330 C 870,420 850,500 800,520 C 770,530 744,512 735,490 L 750,452 " +
            "C 782,440 802,400 802,340 C 802,300 816,262 850,250 Z";

        /// <summary>Display housing and screen (x, y, width, height).</summary>
        public static readonly (double X, double Y, double W, double H) Housing = (288, 56, 324, 190);
        public static readonly (double X, double Y, double W, double H) Screen = (324, 98, 252, 140);

        /// <summary>Rev lights left to right (wheel indexes 43-47, then 1-10) and the two flag columns.</summary>
        public static readonly (int Index, double X, double Y, double W, double H)[] Segments = Build();

        static (int, double, double, double, double)[] Build()
        {
            var list = new System.Collections.Generic.List<(int, double, double, double, double)>();
            int[] rev = { 43, 44, 45, 46, 47, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
            for (int i = 0; i < rev.Length; i++) list.Add((rev[i], 312 + i * 19.4, 70, 15, 9));
            int[] left = { 37, 36, 35 }, right = { 16, 17, 18 };
            for (int i = 0; i < 3; i++)
            {
                list.Add((left[i], 298, 104 + i * 20, 17, 10));
                list.Add((right[i], 585, 104 + i * 20, 17, 10));
            }
            return list.ToArray();
        }

        /// <summary>Arrow LEDs next to the top buttons: centre and rotation.</summary>
        public static readonly (int Index, double X, double Y, double Angle)[] Arrows =
        {
            (41, 178, 120, -30), (42, 222, 130, 30), (11, 678, 130, -30), (12, 722, 120, 30),
        };

        /// <summary>Push buttons: the LED lights the label badge above the button.</summary>
        public static readonly (int Index, string Label, double BtnX, double BtnY)[] Buttons =
        {
            (40, "FLSH", 205, 182), (39, "WIPR", 248, 232), (38, "LC", 232, 300),
            (13, "PIT", 695, 182), (14, "VSR", 652, 232), (15, "LGHT", 668, 300),
            (34, "IGN", 292, 458), (33, "STRT", 350, 436), (20, "OK", 550, 436), (19, "RAD", 608, 458),
        };
        public const double ButtonRadius = 15, BadgeW = 44, BadgeH = 18, BadgeGap = 8;

        /// <summary>Rotary knobs with a ring of 4 LEDs (clockwise from the top).</summary>
        public static readonly (string Label, double X, double Y, int[] Indexes)[] Rings =
        {
            ("TC", 395, 340, new[] { 29, 30, 31, 32 }),
            ("TC2", 505, 340, new[] { 21, 22, 23, 24 }),
            ("ENGINE", 450, 440, new[] { 25, 26, 27, 28 }),
        };
        public const double KnobRadius = 30, RingOuter = 45, RingInner = 36;

        /// <summary>Centre of every LED on the drawing (used by the idle animations).</summary>
        public static (double X, double Y) Center(int index) =>
            _centers.Value.TryGetValue(index, out var c) ? c : (450, 300);

        static readonly System.Lazy<System.Collections.Generic.Dictionary<int, (double, double)>> _centers =
            new System.Lazy<System.Collections.Generic.Dictionary<int, (double, double)>>(() =>
            {
                var d = new System.Collections.Generic.Dictionary<int, (double, double)>();
                foreach (var g in Segments) d[g.Index] = (g.X + g.W / 2, g.Y + g.H / 2);
                foreach (var a in Arrows) d[a.Index] = (a.X, a.Y);
                foreach (var b in Buttons) d[b.Index] = (b.BtnX, b.BtnY - ButtonRadius - BadgeGap - BadgeH / 2);
                foreach (var r in Rings)
                    for (int i = 0; i < r.Indexes.Length; i++)
                    {
                        double angle = -System.Math.PI / 2 + i * System.Math.PI / 2;   // clockwise from the top
                        d[r.Indexes[i]] = (r.X + System.Math.Cos(angle) * (RingOuter + RingInner) / 2, r.Y + System.Math.Sin(angle) * (RingOuter + RingInner) / 2);
                    }
                return d;
            });

        /// <summary>Decoration: orange encoders (BB, MAP), thumb encoders (hexagons), rocker switches.</summary>
        public static readonly (double X, double Y, double R)[] OrangeKnobs = { (300, 352, 14), (600, 352, 14) };
        public static readonly (double X, double Y, double R)[] Hexes = { (226, 396, 12), (674, 396, 12) };
        public static readonly (double X, double Y, double W, double H)[] Rockers =
        {
            (92, 196, 34, 50), (774, 196, 34, 50),      // ABS, TC
            (240, 330, 30, 46), (630, 330, 30, 46),     // left/right of BB, MAP
            (322, 474, 30, 38), (548, 474, 30, 38),     // DPY, DIF
        };

        /// <summary>Printed captions on the wheel.</summary>
        public static readonly (string Text, double X, double Y, double Size)[] Captions =
        {
            ("-ABS+", 82, 170, 12), ("-TC+", 780, 170, 12), ("BB", 292, 374, 11), ("MAP", 588, 374, 11),
            ("DPY", 326, 526, 10), ("DIF", 553, 526, 10), ("FORTE", 418, 250, 20),
        };
    }
}
