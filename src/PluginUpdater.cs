using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace AsetekButtonLeds
{
    /// <summary>
    /// Version info and self-update from GitHub. The build stores the git commit and the source folder in the DLL;
    /// "Update now" runs tools\Update-Plugin.ps1 (git pull + dotnet build) as administrator after SimHub closes.
    /// </summary>
    public static class PluginUpdater
    {
        public const string Repo = "Haarie/asetek-button-leds";
        public static string RepoUrl => "https://github.com/" + Repo;

        /// <summary>Full git commit this DLL was built from ("" when built without git).</summary>
        public static string Commit => Metadata("GitCommit");
        public static string ShortCommit => Commit.Length >= 7 ? Commit.Substring(0, 7) : Commit;
        public static string CommitDate => Metadata("GitCommitDate");
        public static bool LocalChanges => Metadata("GitDirty") == "true";

        /// <summary>The git clone the plugin was built from (folder with .git), or null.</summary>
        public static string RepoDir
        {
            get
            {
                string src = Metadata("SourceDir");
                if (string.IsNullOrEmpty(src)) return null;
                string repo = Path.GetFullPath(Path.Combine(src, ".."));
                return Directory.Exists(Path.Combine(repo, ".git")) ? repo : null;
            }
        }

        public static string LastUpdateLog => Path.Combine(Path.GetTempPath(), "AsetekButtonLeds-update.log");

        public static string VersionText =>
            Commit.Length == 0 ? "unknown version (built without git)"
            : ShortCommit + (CommitDate.Length > 0 ? " (" + CommitDate + ")" : "") + (LocalChanges ? " + local changes" : "");

        /// <summary>Result of the last update run ("" when none), e.g. "RESULT: OK 1a2b3c4".</summary>
        public static string LastUpdateResult()
        {
            try
            {
                if (!File.Exists(LastUpdateLog)) return "";
                var line = File.ReadAllLines(LastUpdateLog).LastOrDefault(l => l.StartsWith("RESULT:"));
                if (line == null) return "";
                return line.Substring(7).Trim() + " · " + File.GetLastWriteTime(LastUpdateLog).ToString("dd MMM HH:mm");
            }
            catch { return ""; }
        }

        public class CheckResult
        {
            public bool UpdateAvailable;
            public string Message;
        }

        /// <summary>Compares this build with the main branch on GitHub.</summary>
        public static async Task<CheckResult> CheckAsync()
        {
            if (Commit.Length == 0) return new CheckResult { Message = "Version unknown: the plugin was built without git." };
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("AsetekButtonLeds-SimHub-plugin");
                http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                var response = await http.GetAsync($"https://api.github.com/repos/{Repo}/compare/{Commit}...main").ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NotFound)
                    return new CheckResult { Message = "This build has commits that are not on GitHub (not pushed yet)." };
                if (!response.IsSuccessStatusCode)
                    return new CheckResult { Message = "Could not check GitHub (" + (int)response.StatusCode + " " + response.ReasonPhrase + ")." };

                var json = JObject.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                string status = (string)json["status"];
                int ahead = (int?)json["ahead_by"] ?? 0;
                int behind = (int?)json["behind_by"] ?? 0;
                if (status == "identical")
                    return new CheckResult { Message = "Up to date." };
                if (status == "ahead")
                {
                    var commits = json["commits"] as JArray;
                    string latest = commits != null && commits.Count > 0 ? FirstLine((string)commits.Last["commit"]?["message"]) : "";
                    return new CheckResult
                    {
                        UpdateAvailable = true,
                        Message = $"Update available: {ahead} new change{(ahead == 1 ? "" : "s")}" + (latest.Length > 0 ? " · latest: " + latest : "")
                    };
                }
                if (status == "behind")
                    return new CheckResult { Message = $"This build is newer than GitHub ({behind} commit{(behind == 1 ? "" : "s")} not pushed yet)." };
                return new CheckResult { UpdateAvailable = true, Message = "GitHub and this build have both changed (diverged). Updating may need a manual merge." };
            }
        }

        /// <summary>
        /// Starts the update script as administrator (it waits for SimHub to close). Returns null when started,
        /// otherwise a message. The caller then closes SimHub.
        /// </summary>
        public static string StartUpdate(Action<string> log)
        {
            string repo = RepoDir;
            if (repo == null) return "The source folder (git clone) this plugin was built from was not found. Update by hand: git pull, then dotnet build -c Release.";
            string script = Path.Combine(repo, "tools", "Update-Plugin.ps1");
            if (!File.Exists(script)) return "Update script not found: " + script;

            // Run a copy: git pull may change the script while it runs.
            string copy = Path.Combine(Path.GetTempPath(), "AsetekButtonLeds-Update-Plugin.ps1");
            File.Copy(script, copy, true);

            var self = Process.GetCurrentProcess();
            string simHubExe = self.MainModule.FileName;
            string args = $"-NoProfile -ExecutionPolicy Bypass -File \"{copy}\" -RepoDir \"{repo}\" -SimHubExe \"{simHubExe}\" -SimHubPid {self.Id} -LogFile \"{LastUpdateLog}\"";
            try
            {
                Process.Start(new ProcessStartInfo("powershell.exe", args) { UseShellExecute = true, Verb = "runas" });
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                return "Update cancelled: Windows permission was not given.";
            }
            log("Update started: " + repo + " (current version " + VersionText + ")");
            return null;
        }

        static string FirstLine(string text) => (text ?? "").Split('\n')[0].Trim();

        static string Metadata(string key) =>
            typeof(PluginUpdater).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value ?? "";
    }
}
