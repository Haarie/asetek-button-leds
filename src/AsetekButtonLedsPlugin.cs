using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GameReaderCommon;
using SimHub.Plugins;
using AsetekButtonLeds.Transport;

namespace AsetekButtonLeds
{
    [PluginDescription("Dynamic, game-driven colours for the Asetek Forte Formula Pro button, switch and rotary LEDs")]
    [PluginAuthor("Haarie / Sim-Spares")]
    [PluginName("Asetek Button LEDs")]
    public class AsetekButtonLedsPlugin : IPlugin, IDataPlugin, IWPFSettingsV2
    {
        public PluginManager PluginManager { get; set; }
        public PluginSettings Settings { get; private set; }

        /// <summary>Guards Settings.Leds (and their rules) between SimHub's data thread and the settings page.</summary>
        public readonly object SettingsLock = new object();

        WheelLedSender _sender;
        readonly Dictionary<int, Rgb> _lastSent = new Dictionary<int, Rgb>();
        readonly Dictionary<int, Rgb> _preview = new Dictionary<int, Rgb>();   // latest colour of every LED (for the wheel page)
        DateTime _lastSendTime = DateTime.MinValue;
        int _identifyIndex = -1;     // -1 = off, otherwise the wheel LED index currently lit
        DateTime _identifyNext;
        DateTime _identifyResend;
        string _logPath;
        SimHubLedsEngine _engine;        // SimHub's own LED editor + effects engine (null if unavailable)
        string _engineError;
        Dictionary<int, int> _positionOfIndex;  // wheel LED index -> 0-based position in the SimHub LED editor
        string _lastSkipListContent;
        bool _gameRunning;
        DateTime _nextDeviceCheck = DateTime.MinValue;
        bool _deviceIntegrationFailed;
        volatile string _activeFlag;     // name of the flag that currently overrides the LEDs (null = none)
        volatile string _currentGame = "";   // game selected in SimHub (picks the profile)
        volatile bool _idle;                 // idle animation running (no game)

        public string LeftMenuTitle => "Asetek LEDs";
        public ImageSource PictureIcon => null;

        public SimHubLedsEngine Engine => _engine;
        public string EngineError => _engineError;
        public string ConnectionStatus => _sender?.Status ?? "";
        public bool GameRunning => _gameRunning;
        public string ActiveFlag => _activeFlag;
        public string CurrentGame => _currentGame;
        public bool Idle => _idle;

        // ---------------------------------------------------------------- game profiles

        /// <summary>The profile of a game, or null (= default profile) when it has none.</summary>
        public GameProfile ProfileFor(string game)
        {
            if (string.IsNullOrEmpty(game)) return null;
            lock (SettingsLock) return Settings.GameProfiles.FirstOrDefault(p => string.Equals(p.Game, game, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Profile in use now (null = default).</summary>
        public GameProfile ActiveProfile => ProfileFor(_currentGame);

        public List<LedConfig> LedsOf(GameProfile profile) => profile?.Leds ?? Settings.Leds;
        public List<FlagSetting> FlagsOf(GameProfile profile) => profile?.Flags ?? Settings.Flags;
        public static string ProfileName(GameProfile profile) => profile == null ? "Default (all games)" : profile.Game;

        /// <summary>New profile for a game, as a copy of another profile (null = default).</summary>
        public GameProfile CreateProfile(string game, GameProfile copyFrom)
        {
            lock (SettingsLock)
            {
                var existing = ProfileFor(game);
                if (existing != null) return existing;
                var profile = new GameProfile
                {
                    Game = game,
                    Leds = DeepCopy(LedsOf(copyFrom)),
                    Flags = DeepCopy(FlagsOf(copyFrom)),
                };
                Settings.GameProfiles.Add(profile);
                Log($"Profile created for {game} (copy of {ProfileName(copyFrom)})");
                SaveSettings();
                return profile;
            }
        }

        public void DeleteProfile(GameProfile profile)
        {
            if (profile == null) return;
            lock (SettingsLock) Settings.GameProfiles.Remove(profile);
            Log("Profile deleted: " + profile.Game);
            SaveSettings();
        }

        static T DeepCopy<T>(T value) =>
            Newtonsoft.Json.JsonConvert.DeserializeObject<T>(Newtonsoft.Json.JsonConvert.SerializeObject(value));

        public void Init(PluginManager pluginManager)
        {
            _logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs", "AsetekButtonLeds.log");
            LoadSettings();
            _sender = new WheelLedSender(Log);
            _positionOfIndex = new Dictionary<int, int>();
            for (int i = 0; i < LedLayout.Positions.Length; i++) _positionOfIndex[LedLayout.Positions[i].Index] = i;

            try
            {
                string editorFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PluginsData", "Common", "AsetekButtonLeds.LedEffects.json");
                _engine = new SimHubLedsEngine(editorFile, LedLayout.Positions.Length, () => true, Log);
                Log("SimHub LED effects engine loaded: " + editorFile);
            }
            catch (Exception ex)
            {
                _engine = null;
                _engineError = ex.Message;
                Log("SimHub LED effects engine NOT available, LEDs set to 'SimHub effects' stay off: " + ex);
            }

            this.AttachDelegate("Enabled", () => Settings.Enabled);
            this.AttachDelegate("DryRun", () => Settings.DryRun);
            this.AttachDelegate("Status", () => _sender.Status);
            this.AttachDelegate("IdentifyIndex", () => _identifyIndex);
            this.AttachDelegate("FramesSent", () => _sender.FramesSent);

            this.AddAction("ToggleEnabled", (a, b) => { Settings.Enabled = !Settings.Enabled; _lastSent.Clear(); SaveSettings(); });
            this.AddAction("IdentifyLeds", (a, b) => StartIdentify());
            this.AddAction("ShowBands", (a, b) => StartBands());
            this.AddAction("ReleaseControl", (a, b) => { StopIdentify(); _bandsUntil = DateTime.MinValue; ReleaseControl(); });
            this.AddAction("IdentifyNext", (a, b) => { if (_identifyIndex >= 0) _identifyNext = DateTime.UtcNow; });
            this.AddAction("IdentifyStop", (a, b) => StopIdentify());
            this.AddAction("ReloadSettings", (a, b) => { LoadSettings(); _lastSent.Clear(); _sender.Disconnect(); });

            SyncRaceHubSkipList();
            Log($"Init. Enabled={Settings.Enabled} DryRun={Settings.DryRun} LEDs={Settings.Leds.Count} Profiles={Settings.GameProfiles.Count} Idle={Settings.Idle} " +
                $"SimHubEffects={(_engine != null ? "available" : "unavailable")}");
        }

        public void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            var now = DateTime.UtcNow;
            _gameRunning = data.GameRunning;

            // The game selected in SimHub picks the profile; switch the RaceHub skip list along with it.
            string game = data.GameName ?? "";
            if (game != _currentGame)
            {
                var before = ActiveProfile;
                _currentGame = game;
                var after = ActiveProfile;
                if (before != after)
                {
                    Log($"Game {game}: using profile {ProfileName(after)}");
                    _lastSent.Clear();
                    SyncRaceHubSkipList();
                }
            }

            // Add the "Button LEDs" tabs to SimHub's Asetek RaceHub device (again after SimHub reloads it).
            if (!_deviceIntegrationFailed && now >= _nextDeviceCheck)
            {
                _nextDeviceCheck = now.AddSeconds(5);
                try { UI.ButtonLedsDevicePart.AttachToAsetekDevices(this, pluginManager, Log); }
                catch (Exception ex) { _deviceIntegrationFailed = true; Log("Could not add tabs to SimHub's Asetek device (use the plugin page instead): " + ex); }
            }

            if (_identifyIndex >= 0) { _sender.ClearFrame(); RunIdentify(now); return; }
            if (_bandsUntil != DateTime.MinValue) { _sender.ClearFrame(); RunBands(now); return; }
            if ((now - _lastSendTime).TotalMilliseconds < Settings.MinSendIntervalMs) return;
            _lastSendTime = now;

            // Colours of all LEDs: sent for the enabled ones, shown on the wheel page for all of them.
            System.Drawing.Color[] effectColors = null;
            if (_engine != null)
            {
                try { effectColors = _engine.GetColors(); }
                catch (Exception ex) { _engineError = ex.Message; _engine = null; Log("SimHub LED effects engine failed: " + ex.Message); }
            }

            var frame = new List<KeyValuePair<int, Rgb>>();
            var localNow = DateTime.Now;
            bool idle = !data.GameRunning && Settings.Idle != IdleMode.Off;
            _idle = idle;
            lock (SettingsLock)
            {
                var profile = ActiveProfile;

                // A flag that is out overrides every LED the plugin controls.
                var flag = !idle && Settings.FlagOverride ? RuleEngine.ActiveFlag(FlagsOf(profile), name => pluginManager.GetPropertyValue(name)) : null;
                _activeFlag = flag?.Name;
                Rgb flagColor = flag != null ? RuleEngine.FlagColor(flag, localNow).Scale(Settings.Brightness) : Rgb.Off;

                foreach (var led in LedsOf(profile))
                {
                    if (led.Index < 1 || led.Index > 255) continue;
                    Rgb color = led.Enabled && idle ? IdleEffects.Color(Settings, led.Index, localNow)
                        : led.Enabled && flag != null ? flagColor
                        : led.Source == LedSource.SimHub
                        ? FromEffects(effectColors, led.Index)
                        : RuleEngine.Evaluate(led, name => pluginManager.GetPropertyValue(name), localNow).Scale(Settings.Brightness);
                    _preview[led.Index] = color;
                    if (led.Enabled) frame.Add(new KeyValuePair<int, Rgb>(led.Index, color));
                }
            }

            if (!Settings.Enabled || (!idle && Settings.OnlyWhenGameRunning && !data.GameRunning))
            {
                _sender.ClearFrame();   // stop sending: RaceHub's colours come back for LEDs it isn't skipping
                return;
            }
            if (Settings.DryRun && FrameChanged(frame)) _sender.SendLeds(Settings, frame); // log only
            _sender.SetFrame(Settings, frame);
        }

        /// <summary>Latest computed colour of a wheel LED (for the wheel page).</summary>
        public Rgb GetPreview(int wheelIndex)
        {
            lock (SettingsLock) return _preview.TryGetValue(wheelIndex, out var c) ? c : Rgb.Off;
        }

        /// <summary>Live value of a SimHub property for the editor ("" when unknown).</summary>
        public string GetLiveValue(string property)
        {
            if (string.IsNullOrWhiteSpace(property) || PluginManager == null) return "";
            try
            {
                var v = PluginManager.GetPropertyValue(property.Trim());
                return v == null ? "(no value)" : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
            }
            catch { return "(unknown property)"; }
        }

        /// <summary>Colour for a wheel LED from SimHub's LED effects (off when no effect lights it).</summary>
        Rgb FromEffects(System.Drawing.Color[] colors, int wheelIndex)
        {
            if (!_positionOfIndex.TryGetValue(wheelIndex, out int pos) || colors == null || pos >= colors.Length) return Rgb.Off;
            var c = colors[pos];
            if (c.A == 0) return Rgb.Off;
            return new Rgb((byte)(c.R * c.A / 255), (byte)(c.G * c.A / 255), (byte)(c.B * c.A / 255));
        }

        public Control GetWPFSettingsControl(PluginManager pluginManager)
        {
            var tabs = new TabControl();
            tabs.Items.Add(new TabItem { Header = "Wheel", Content = new UI.WheelPage(this) });
            Control effects = null;
            try { effects = CreateEffectsPage(); } catch (Exception ex) { Log("LED effects page failed: " + ex.Message); }
            if (effects != null) tabs.Items.Add(new TabItem { Header = "Button LED effects", Content = effects });
            var outer = new DockPanel { LastChildFill = true };
            var note = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(10, 4, 10, 2),
                FontSize = 11,
                Foreground = Brushes.Gray,
                Text = "Also available in Devices > Asetek RaceHub LEDs and display (tabs 'Button LEDs' and 'Button LED effects')."
            };
            DockPanel.SetDock(note, Dock.Top);
            outer.Children.Add(note);
            outer.Children.Add(tabs);
            return new UserControl { Content = outer };
        }

        /// <summary>SimHub's LED effects editor with the position list on top (null when unavailable).</summary>
        public Control CreateEffectsPage()
        {
            if (_engine == null) return null;
            var effects = new DockPanel { LastChildFill = true };
            var info = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(10, 8, 10, 8),
                Text = "SimHub's LED effects. They light the LEDs whose colour source is 'SimHub LED effects' on the Button LEDs page.\n\n"
                       + "LED positions: " + LedLayout.PositionsText()
            };
            DockPanel.SetDock(info, Dock.Top);
            effects.Children.Add(info);
            // SimHub hands out the same editor control every time; a WPF control can only have one parent,
            // so take it away from the page that showed it before (plugin page or device tab).
            var editor = _engine.SettingsControl;
            Detach(editor);
            effects.Children.Add(editor);
            return new UserControl { Content = effects };
        }

        static void Detach(FrameworkElement element)
        {
            switch (element?.Parent)
            {
                case Panel panel: panel.Children.Remove(element); break;
                case ContentControl content: content.Content = null; break;
                case Decorator decorator: decorator.Child = null; break;
            }
        }

        /// <summary>Saves the plugin settings (called by the wheel page after every change).</summary>
        public void SaveSettings()
        {
            lock (SettingsLock) this.SaveCommonSettings("Settings", Settings);
            _lastSent.Clear();
            SyncRaceHubSkipList();
        }

        /// <summary>
        /// Writes RaceHub's skip list (used by the RaceHub LED patch) so RaceHub leaves exactly the enabled LEDs alone.
        /// Only when the RaceHub settings folder exists and the option is on.
        /// </summary>
        public void SyncRaceHubSkipList()
        {
            if (!Settings.ManageRaceHubSkipList) return;
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Asetek SimSports", "RaceHub");
                if (!Directory.Exists(dir)) return;
                var sb = new StringBuilder();
                sb.AppendLine("# Written by the AsetekButtonLeds SimHub plugin: the LEDs it controls, so RaceHub leaves them alone.");
                sb.AppendLine("# Change them on the plugin's Wheel page ('Plugin controls this LED'), not here.");
                sb.AppendLine("# Profile: " + ProfileName(ActiveProfile));
                lock (SettingsLock)
                    foreach (var led in LedsOf(ActiveProfile).Where(l => l.Enabled && l.Index >= 1).OrderBy(l => l.Index))
                        sb.AppendLine($"{led.Index}  # {led.Label}");
                string content = sb.ToString();
                if (content == _lastSkipListContent) return;
                string path = Path.Combine(dir, "SkipLeds.txt");
                if (File.Exists(path) && File.ReadAllText(path) == content) { _lastSkipListContent = content; return; }
                File.WriteAllText(path, content);
                _lastSkipListContent = content;
                Log("RaceHub skip list updated: " + path);
            }
            catch (Exception ex)
            {
                Log("Could not update RaceHub skip list: " + ex.Message);
            }
        }

        bool FrameChanged(List<KeyValuePair<int, Rgb>> frame)
        {
            bool changed = false;
            foreach (var kv in frame)
                if (!_lastSent.TryGetValue(kv.Key, out var prev) || !prev.Equals(kv.Value)) { _lastSent[kv.Key] = kv.Value; changed = true; }
            return changed;
        }

        // Colour bands for the ShowBands test: (first index, last index, colour, name).
        static readonly (int From, int To, Rgb Color, string Name)[] Bands =
        {
            (1, 15,  new Rgb(255, 0, 0),     "red"),
            (16, 21, new Rgb(0, 0, 255),     "blue"),
            (22, 31, new Rgb(0, 255, 0),     "green"),
            (32, 35, new Rgb(255, 255, 0),   "yellow"),
            (36, 47, new Rgb(255, 0, 255),   "magenta"),
            (48, 60, new Rgb(255, 255, 255), "white"),
        };
        DateTime _bandsUntil = DateTime.MinValue;
        DateTime _bandsResend;

        void StartBands()
        {
            if (_identifyIndex >= 0) StopIdentify();
            _bandsUntil = DateTime.UtcNow.AddSeconds(15);
            _bandsResend = DateTime.MinValue;
            Log("ShowBands started (15 s): " + string.Join(", ", Array.ConvertAll(Bands, b => $"{b.From}-{b.To} {b.Name}")));
            _sender.SendOverallState(Settings, AsetekProtocol.StateExternalControl);
        }

        void RunBands(DateTime now)
        {
            if (now >= _bandsUntil)
            {
                _bandsUntil = DateTime.MinValue;
                _lastSent.Clear();
                Log("ShowBands finished");
                if (!Settings.TakeExternalControl) ReleaseControl();
                return;
            }
            if ((now - _bandsResend).TotalMilliseconds < 100) return;
            _bandsResend = now;
            var leds = new List<KeyValuePair<int, Rgb>>();
            foreach (var b in Bands)
                for (int i = b.From; i <= b.To; i++) leds.Add(new KeyValuePair<int, Rgb>(i, b.Color));
            _sender.SendLeds(Settings, leds);
        }

        void StartIdentify()
        {
            if (_identifyIndex >= 0) return; // already running: ignore repeated presses
            _identifyIndex = 0;
            _identifyNext = DateTime.UtcNow;
            _identifyResend = DateTime.MinValue;
            Log("Identify started: switching wheel LEDs to external control");
            _sender.SendOverallState(Settings, AsetekProtocol.StateExternalControl);
        }

        void RunIdentify(DateTime now)
        {
            var leds = new List<KeyValuePair<int, Rgb>>();
            if (now >= _identifyNext)
            {
                _identifyNext = now.AddMilliseconds(Settings.IdentifyStepMs);
                if (_identifyIndex >= 1) leds.Add(new KeyValuePair<int, Rgb>(_identifyIndex, Rgb.Off));
                _identifyIndex++;
                if (_identifyIndex > Settings.IdentifyMaxIndex) { _sender.SendLeds(Settings, leds); StopIdentify(); return; }
                Log($"Identify: LED index {_identifyIndex} is lit");
            }
            else if ((now - _identifyResend).TotalMilliseconds < 100) return;

            // Re-send the lit LED every 100 ms so RaceHub can't paint over it.
            _identifyResend = now;
            leds.Add(new KeyValuePair<int, Rgb>(_identifyIndex, new Rgb(255, 255, 255)));
            _sender.SendLeds(Settings, leds);
        }

        void StopIdentify()
        {
            if (_identifyIndex < 0) return;
            _identifyIndex = -1;
            _lastSent.Clear();
            Log("Identify finished");
            if (!Settings.TakeExternalControl) ReleaseControl();
        }

        void ReleaseControl()
        {
            Log($"Releasing wheel LEDs: overall state {Settings.ReleaseState}");
            _sender.SendOverallState(Settings, (byte)Settings.ReleaseState);
        }

        public void End(PluginManager pluginManager)
        {
            // Plugin settings are saved by the wheel page on every change. The LED effects keep their own file.
            try { _engine?.Save(); } catch (Exception ex) { Log("Saving LED effects failed: " + ex.Message); }
            try { _engine?.Dispose(); } catch { }
            _sender?.Dispose();
        }

        void LoadSettings()
        {
            var loaded = this.ReadCommonSettings("Settings", () => new PluginSettings());
            // Fill in the measured wheel map when there is none yet (or only the old unnumbered examples).
            if (loaded.Leds == null || loaded.Leds.Count == 0 || loaded.Leds.TrueForAll(l => l.Index < 1))
                loaded.Leds = LedLayout.CreateDefault();
            else
                LedLayout.AddMissing(loaded.Leds);   // older files: make sure all 47 LEDs exist
            if (loaded.Flags == null || loaded.Flags.Count == 0)
                loaded.Flags = FlagSetting.CreateDefault();
            if (loaded.IdleColors == null || loaded.IdleColors.Count == 0) loaded.IdleColors = PluginSettings.DefaultIdleColors();
            if (loaded.GameProfiles == null) loaded.GameProfiles = new List<GameProfile>();
            loaded.GameProfiles.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.Game));
            foreach (var p in loaded.GameProfiles)
            {
                if (p.Leds == null || p.Leds.Count == 0) p.Leds = DeepCopy(loaded.Leds); else LedLayout.AddMissing(p.Leds);
                if (p.Flags == null || p.Flags.Count == 0) p.Flags = DeepCopy(loaded.Flags);
            }
            lock (SettingsLock) Settings = loaded;
            this.SaveCommonSettings("Settings", Settings);
        }

        public void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_logPath));
                File.AppendAllText(_logPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}");
            }
            catch { /* logging must never break SimHub */ }
        }
    }
}
