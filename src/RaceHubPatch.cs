using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace AsetekButtonLeds
{
    /// <summary>
    /// Runs the RaceHub LED patcher from the plugin page: closes RaceHub, runs the patcher as administrator
    /// (Windows asks for permission), then starts RaceHub again if it was running.
    /// The patcher is copied next to SimHub by the plugin build: SimHub\AsetekButtonLeds\RaceHubPatch\.
    /// </summary>
    public static class RaceHubPatch
    {
        public static string PatcherDir => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AsetekButtonLeds", "RaceHubPatch");
        public static string PatcherExe => Path.Combine(PatcherDir, "RaceHubLedPatcher.exe");

        /// <summary>Patch (restore = false) or put the original back (restore = true). Returns a message for the page.</summary>
        public static Task<string> RunAsync(bool restore, Action<string> log) => Task.Run(() => Run(restore, log));

        static string Run(bool restore, Action<string> log)
        {
            string what = restore ? "Restore" : "Patch";
            if (!File.Exists(PatcherExe))
                return "Patcher not found in " + PatcherDir + ". Build the plugin again (dotnet build -c Release) so it is copied there.";

            // Remember whether the RaceHub app was running, so it can be started again afterwards.
            // It is the Unity program: an exe with a "<name>_Data" folder next to it (not RaceHub's background service).
            string raceHubExe = null;
            foreach (var path in RaceHubProcessPaths())
                if (IsUnityApp(path)) { raceHubExe = path; break; }

            string logFile = Path.Combine(Path.GetTempPath(), "AsetekRaceHubPatch.log");
            try { File.Delete(logFile); } catch { }

            var args = new StringBuilder();
            if (restore) args.Append("--restore ");
            args.Append("--close-racehub --log \"").Append(logFile).Append('"');

            log($"RaceHub patch: {what} started (RaceHub {(raceHubExe != null ? "running: " + raceHubExe : "not running")})");
            int exitCode;
            try
            {
                var psi = new ProcessStartInfo(PatcherExe, args.ToString())
                {
                    UseShellExecute = true,
                    Verb = "runas",                 // administrator: RaceHub lives in Program Files
                    WindowStyle = ProcessWindowStyle.Hidden,
                    WorkingDirectory = PatcherDir,
                };
                using (var p = Process.Start(psi))
                {
                    if (!p.WaitForExit(120000)) return what + ": the patcher did not finish within 2 minutes.";
                    exitCode = p.ExitCode;
                }
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                return what + " cancelled: Windows permission was not given.";
            }

            string output = "";
            try { output = File.ReadAllText(logFile).Trim(); } catch { }
            log($"RaceHub patch: {what} finished, exit code {exitCode}: {output.Replace(Environment.NewLine, " | ")}");

            // Start RaceHub again (as the normal user, not as administrator).
            string restart = "";
            if (raceHubExe != null && File.Exists(raceHubExe))
            {
                try
                {
                    System.Threading.Thread.Sleep(1000);
                    Process.Start(new ProcessStartInfo(raceHubExe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(raceHubExe) });
                    restart = " RaceHub started again.";
                    log("RaceHub patch: started " + raceHubExe);
                }
                catch (Exception ex) { restart = " Start RaceHub yourself (" + ex.Message + ")."; log("RaceHub patch: could not start RaceHub: " + ex.Message); }
            }
            else restart = " Start RaceHub to use it.";

            if (output.Length == 0) output = exitCode == 0 ? "Done." : "Failed (exit code " + exitCode + ").";
            return output + (exitCode == 0 ? restart : "");
        }

        static bool IsUnityApp(string exePath)
        {
            string dir = Path.GetDirectoryName(exePath);
            return dir != null && Directory.Exists(Path.Combine(dir, Path.GetFileNameWithoutExtension(exePath) + "_Data"));
        }

        /// <summary>Full paths of running programs from RaceHub's install folder.</summary>
        static List<string> RaceHubProcessPaths()
        {
            var result = new List<string>();
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    string path = ImagePath(p.Id);
                    if (path != null && path.IndexOf(@"\Asetek SimSports\RaceHub", StringComparison.OrdinalIgnoreCase) >= 0)
                        result.Add(path);
                }
                catch { }
                finally { p.Dispose(); }
            }
            return result;
        }

        // QueryFullProcessImageName works for 32- and 64-bit processes and needs only limited rights.
        const int PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(int access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);

        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);

        static string ImagePath(int pid)
        {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref size) ? sb.ToString() : null;
            }
            finally { CloseHandle(h); }
        }
    }
}
