// AsetekLedFilter: tiny helper loaded by a patched RaceHub (Assembly-CSharp.dll).
// RaceHub calls Map() for every wheel LED it is about to send. LEDs listed in SkipLeds.txt
// get index -1, which RaceHub turns into slot number 0 = "unused", so the wheel ignores them
// and the AsetekButtonLeds SimHub plugin owns those LEDs without flicker.
//
// SkipLeds.txt lives in %APPDATA%\Asetek SimSports\RaceHub\SkipLeds.txt and holds the
// plugin's 1-based LED numbers: one per line or comma-separated, ranges like 21-32 allowed,
// '#' starts a comment. Changes are picked up within about a second, no restart needed.
// No file, or an empty file, means RaceHub behaves exactly as unpatched.

using System;
using System.Collections.Generic;
using System.IO;

namespace AsetekLedFilter
{
    public static class LedFilter
    {
        static readonly object Sync = new object();
        static bool[] _skip = new bool[256];          // by 1-based LED number
        static DateTime _lastCheck = DateTime.MinValue;
        static DateTime _fileTime = DateTime.MinValue;
        static string _path;

        /// <summary>Called by RaceHub with the 0-based LED index; returns -1 for LEDs it must not send.</summary>
        public static int Map(int zeroBasedIndex)
        {
            try
            {
                Refresh();
                int n = zeroBasedIndex + 1;
                if (n >= 1 && n < 256 && _skip[n]) return -1;
            }
            catch
            {
                // Never break RaceHub: on any problem behave as unpatched.
            }
            return zeroBasedIndex;
        }

        static void Refresh()
        {
            var now = DateTime.UtcNow;
            if ((now - _lastCheck).TotalMilliseconds < 1000) return;
            lock (Sync)
            {
                if ((now - _lastCheck).TotalMilliseconds < 1000) return;
                _lastCheck = now;

                if (_path == null)
                    _path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                         "Asetek SimSports", "RaceHub", "SkipLeds.txt");

                if (!File.Exists(_path))
                {
                    if (_fileTime != DateTime.MinValue) { _skip = new bool[256]; _fileTime = DateTime.MinValue; }
                    return;
                }
                var t = File.GetLastWriteTimeUtc(_path);
                if (t == _fileTime) return;
                _fileTime = t;
                _skip = Parse(File.ReadAllText(_path));
            }
        }

        public static bool[] Parse(string text)
        {
            var skip = new bool[256];
            foreach (var rawLine in text.Split('\n'))
            {
                var line = rawLine;
                int hash = line.IndexOf('#');
                if (hash >= 0) line = line.Substring(0, hash);
                foreach (var part in line.Split(new[] { ',', ';', ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int dash = part.IndexOf('-');
                    int from, to;
                    if (dash > 0)
                    {
                        if (!int.TryParse(part.Substring(0, dash), out from) || !int.TryParse(part.Substring(dash + 1), out to)) continue;
                    }
                    else
                    {
                        if (!int.TryParse(part, out from)) continue;
                        to = from;
                    }
                    if (from > to) { int x = from; from = to; to = x; }
                    for (int i = Math.Max(1, from); i <= Math.Min(255, to); i++) skip[i] = true;
                }
            }
            return skip;
        }
    }
}
