using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace AsetekButtonLeds.Transport
{
    /// <summary>
    /// Owns the HID connection to the wheel, reconnects when needed, logs in dry-run mode.
    ///
    /// RaceHub repaints every wheel LED continuously while it runs, so the last writer wins.
    /// SetFrame() stores the plugin's current colours; a background thread repeats them at
    /// RepeatHz, so RaceHub's colours only show for a few milliseconds (invisible).
    /// </summary>
    public sealed class WheelLedSender : IDisposable
    {
        readonly Action<string> _log;
        readonly object _lock = new object();
        HidDevice _device;
        DateTime _nextConnectAttempt = DateTime.MinValue;

        Thread _repeater;
        volatile bool _stop;
        List<byte[]> _framePackets;      // guarded by _lock
        PluginSettings _settings;        // latest settings, for the repeater
        long _framesSent, _writeErrors;

        public bool Connected => _device != null;
        public string Status { get; private set; } = "Not connected";
        public long FramesSent => Interlocked.Read(ref _framesSent);

        public WheelLedSender(Action<string> log) { _log = log; }

        /// <summary>Replace the frame the repeater keeps sending. Null or empty stops repeating.</summary>
        public void SetFrame(PluginSettings s, IList<KeyValuePair<int, Rgb>> leds)
        {
            _settings = s;
            var packets = (leds == null || leds.Count == 0) ? null : AsetekProtocol.BuildSetLeds(leds);
            lock (_lock) _framePackets = packets;
            if (packets != null) EnsureRepeater();
        }

        public void ClearFrame()
        {
            lock (_lock) _framePackets = null;
        }

        /// <summary>Send once, right now (identify scan, colour test).</summary>
        public void SendLeds(PluginSettings s, IList<KeyValuePair<int, Rgb>> leds)
        {
            if (leds.Count == 0) return;
            var packets = AsetekProtocol.BuildSetLeds(leds);

            if (s.DryRun)
            {
                _log("[dry-run] " + string.Join(", ", leds.Select(l => $"{l.Key}={l.Value}")) +
                     " : " + string.Join(" | ", packets.Select(p => BitConverter.ToString(p, 0, 4 + Math.Min(leds.Count, 15)))));
                return;
            }
            Write(s, packets);
        }

        public void SendOverallState(PluginSettings s, byte state)
        {
            var p = AsetekProtocol.BuildSetOverallState(state);
            if (s.DryRun) { _log("[dry-run] overall state " + state); return; }
            Write(s, new List<byte[]> { p });
        }

        void EnsureRepeater()
        {
            if (_repeater != null) return;
            _stop = false;
            _repeater = new Thread(RepeatLoop) { IsBackground = true, Name = "AsetekButtonLeds repeater", Priority = ThreadPriority.AboveNormal };
            _repeater.Start();
        }

        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);

        void RepeatLoop()
        {
            bool timerSet = false;
            try { timerSet = timeBeginPeriod(1) == 0; } catch { }
            try { RepeatLoopInner(); }
            finally { if (timerSet) try { timeEndPeriod(1); } catch { } }
        }

        void RepeatLoopInner()
        {
            var lastStats = DateTime.UtcNow;
            long framesAtLastStats = 0;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            double writeMsTotal = 0; long writeCount = 0;
            while (!_stop)
            {
                double cycleStart = sw.Elapsed.TotalMilliseconds;
                var s = _settings;
                int hz = Math.Max(10, Math.Min(500, s?.RepeatHz ?? 120));
                List<byte[]> packets;
                lock (_lock) packets = _framePackets;

                if (s != null && packets != null)
                {
                    if (s.DryRun) { /* nothing to repeat in dry-run */ }
                    else
                    {
                        double t0 = sw.Elapsed.TotalMilliseconds;
                        if (Write(s, packets)) Interlocked.Increment(ref _framesSent);
                        else { Thread.Sleep(50); continue; }   // not connected: don't spin
                        writeMsTotal += sw.Elapsed.TotalMilliseconds - t0; writeCount++;
                    }
                }

                if ((DateTime.UtcNow - lastStats).TotalSeconds >= 30)
                {
                    long f = FramesSent;
                    if (f != framesAtLastStats)
                        _log($"Repeater: {(f - framesAtLastStats) / 30.0:F0} frames/s of {hz} target, " +
                             $"{(packets?.Count ?? 0)} packet(s)/frame, avg write {(writeCount > 0 ? writeMsTotal / writeCount : 0):F1} ms/frame, " +
                             $"write errors so far {Interlocked.Read(ref _writeErrors)}");
                    writeMsTotal = 0; writeCount = 0;
                    framesAtLastStats = f;
                    lastStats = DateTime.UtcNow;
                }
                // Sleep only what is left of this cycle; writes themselves take a few ms.
                double cycleMs = 1000.0 / hz;
                double left = cycleMs - (sw.Elapsed.TotalMilliseconds - cycleStart);
                if (left >= 1) Thread.Sleep((int)left);
            }
        }

        bool Write(PluginSettings s, List<byte[]> packets)
        {
            lock (_lock)
            {
                if (!EnsureConnected(s)) return false;
                try
                {
                    foreach (var p in packets) _device.WriteOutputReport(p);
                    return true;
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref _writeErrors);
                    _log("Send failed, will reconnect: " + ex.Message);
                    DisconnectLocked();
                    return false;
                }
            }
        }

        bool EnsureConnected(PluginSettings s)
        {
            if (_device != null) return true;
            if (DateTime.UtcNow < _nextConnectAttempt) return false;
            _nextConnectAttempt = DateTime.UtcNow.AddSeconds(5);

            if (string.IsNullOrEmpty(s.VendorIdHex) || string.IsNullOrEmpty(s.ProductIdHex))
            {
                Status = "VID/PID not set";
                return false;
            }

            var paths = HidDevice.Enumerate(s.VendorIdHex, s.ProductIdHex, s.InterfaceHint);
            if (paths.Count == 0) { Status = "Wheel HID interface not found"; return false; }

            // A wheel exposes several HID collections (gamepads + config). Use the one that takes
            // 64-byte output reports; that is RaceHub's command channel.
            foreach (var path in paths)
            {
                HidDevice dev = null;
                try
                {
                    dev = HidDevice.Open(path);
                    _log($"Candidate {path}: out={dev.OutputReportLength} feature={dev.FeatureReportLength}");
                    if (dev.OutputReportLength >= AsetekProtocol.PacketSize)
                    {
                        _device = dev;
                        Status = $"Connected ({dev.OutputReportLength} B out)";
                        _log(Status + " " + path);
                        if (s.TakeExternalControl)
                            _device.WriteOutputReport(AsetekProtocol.BuildSetOverallState(AsetekProtocol.StateExternalControl));
                        return true;
                    }
                    dev.Dispose();
                }
                catch (Exception ex)
                {
                    dev?.Dispose();
                    _log($"Open failed for {path}: {ex.Message}");
                }
            }
            Status = "No interface with 64-byte output reports";
            return false;
        }

        public void Disconnect()
        {
            lock (_lock) DisconnectLocked();
        }

        void DisconnectLocked()
        {
            _device?.Dispose();
            _device = null;
            Status = "Not connected";
        }

        public void Dispose()
        {
            _stop = true;
            _repeater?.Join(500);
            Disconnect();
        }
    }
}
