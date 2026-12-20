using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AsetekButtonLeds.UI
{
    /// <summary>
    /// Plugin settings page: a drawing of the Forte Formula Pro with every LED in its live colour.
    /// Click an LED (Ctrl+click for several) to set whether the plugin controls it, where its colour
    /// comes from (own rules or SimHub LED effects), its base colour and its rules. Changes save at once.
    /// </summary>
    public class WheelPage : UserControl
    {
        readonly AsetekButtonLedsPlugin _plugin;
        readonly Dictionary<int, Shape> _shapes = new Dictionary<int, Shape>();   // wheel LED index -> shape
        readonly List<int> _selected = new List<int>();
        readonly DispatcherTimer _timer;
        readonly DispatcherTimer _saveTimer;
        bool _loading;   // true while the editor fills its fields (ignore change events)

        // Editor controls
        TextBlock _title, _status, _hint, _liveValue;
        CheckBox _enabledBox, _pluginEnabledBox, _onlyInGameBox;
        RadioButton _srcRules, _srcSimHub;
        TextBox _defaultColorBox;
        Border _defaultSwatch;
        StackPanel _rulesSection, _ruleEditor, _editorPanel, _ledPanel, _flagsPanel, _idlePanel, _systemPanel;
        TabControl _sideTabs;
        TabItem _ledTab, _flagsTab, _idleTab, _systemTab;
        System.Windows.Shapes.Ellipse _statusDot;
        TextBlock _flagsProfileText;
        TextBlock _deselect, _flagState, _patchStatus, _profileInfo;
        GameProfile _editProfile;            // profile being edited (null = default)
        ComboBox _profileBox, _idleMode;
        Button _newProfileButton, _deleteProfileButton;
        Border _flagGridHost;
        StackPanel _idleColorPanel, _idleSpeedPanel, _idleSwitchPanel, _idleColorsPanel;
        CheckBox _idleSwitchBox;
        WrapPanel _idleChips;
        string _shownGame;
        CheckBox _flagOverrideBox;
        Button _patchButton, _restoreButton, _checkButton, _updateButton;
        TextBlock _updateStatus;
        static PluginUpdater.CheckResult _lastCheck;   // shared by all pages during this SimHub run
        readonly List<(FlagSetting Flag, TextBlock State)> _flagRows = new List<(FlagSetting, TextBlock)>();
        ListBox _rulesList;
        TextBox _ruleName, _ruleValue, _ruleColor, _ruleBlink;
        ComboBox _ruleComparison;
        TextBox _ruleProperty;
        Popup _propPopup;
        ListBox _propList;
        TextBlock _propHint;
        List<string> _allProps;
        DateTime _propsLoadedAt = DateTime.MinValue;
        CheckBox _ruleEnabled, _ruleIgnoreZero;
        Border _ruleSwatch;
        Slider _brightness;

        static readonly SolidColorBrush PanelBrush = Hex("#161916");
        static readonly SolidColorBrush Body = Hex("#101310");
        static readonly SolidColorBrush Rim = Hex("#3A433A");
        static readonly SolidColorBrush TextLight = Brand.Text;
        static readonly SolidColorBrush TextDim = Brand.TextDim;
        static readonly SolidColorBrush SelectBrush = Brand.Green;     // Sim-Spares green
        static readonly SolidColorBrush LedOff = Hex("#232323");
        static readonly SolidColorBrush LedOffStroke = Hex("#4A4A4A");
        readonly Dictionary<int, TextBlock> _badgeText = new Dictionary<int, TextBlock>();
        readonly Dictionary<int, (Color Color, bool Controlled, bool Selected)> _drawn = new Dictionary<int, (Color, bool, bool)>();

        static readonly string[] Palette = { "#FF0000", "#FF6000", "#FFA000", "#FFD000", "#00FF00", "#00FFFF", "#0060FF", "#8000FF", "#FF00FF", "#FFFFFF", "#202020", "#000000" };

        static readonly string[] CommonProperties =
        {
            "DataCorePlugin.GameData.PitLimiterOn",
            "DataCorePlugin.GameData.IsInPitLane",
            "DataCorePlugin.GameData.ABSActive",
            "DataCorePlugin.GameData.TCActive",
            "DataCorePlugin.GameData.DRSAvailable",
            "DataCorePlugin.GameData.DRSEnabled",
            "DataCorePlugin.GameData.Flag_Yellow",
            "DataCorePlugin.GameData.Flag_Blue",
            "DataCorePlugin.GameData.Flag_Green",
            "DataCorePlugin.GameData.Flag_White",
            "DataCorePlugin.GameData.Flag_Black",
            "DataCorePlugin.GameData.Flag_Checkered",
            "DataCorePlugin.GameData.Gear",
            "DataCorePlugin.GameData.SpeedKmh",
            "DataCorePlugin.GameData.Rpms",
            "DataCorePlugin.Computed.Fuel_RemainingLaps",
            "DataCorePlugin.Computed.Fuel_Percent",
            "DataCorePlugin.GameRunning",
        };

        public WheelPage(AsetekButtonLedsPlugin plugin)
        {
            _plugin = plugin;
            // Sim-Spares look: carbon background, brand colours and fonts, styled buttons / tabs / check boxes / fields.
            Background = Brand.CarbonBackground();
            FontFamily = Brand.Body;
            Foreground = Brand.Text;
            try { Resources.MergedDictionaries.Add(Brand.Styles()); }
            catch (Exception ex) { plugin.Log("Brand styles failed (page uses SimHub's style): " + ex.Message); }

            // Timers first: building the page fills in fields, and their change handlers schedule a save.
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _timer.Tick += (s, e) => Refresh();
            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            _saveTimer.Tick += (s, e) => { _saveTimer.Stop(); _plugin.SaveSettings(); };

            _editProfile = plugin.ActiveProfile;
            // Layout: a card on top (switches, status, profile), the wheel on the left, tabs on the right.
            var root = new DockPanel { LastChildFill = true };
            var controls = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            controls.Children.Add(BuildHeader());
            controls.Children.Add(new Border { Height = 1, Background = Brand.Divider, Margin = new Thickness(0, 8, 0, 8) });
            controls.Children.Add(BuildProfileBar());
            controls.Children.Add(BuildStatusRow());
            var top = new DockPanel();
            var brand = BuildBrandBlock();
            DockPanel.SetDock(brand, Dock.Left);
            top.Children.Add(brand);
            top.Children.Add(controls);
            var topCard = Card(top, new Thickness(10, 8, 10, 6));
            DockPanel.SetDock(topCard, Dock.Top);
            root.Children.Add(topCard);

            var side = BuildSideTabs();
            DockPanel.SetDock(side, Dock.Right);
            root.Children.Add(side);

            var wheelArea = new DockPanel { Margin = new Thickness(10, 0, 6, 10) };
            var legend = new TextBlock
            {
                Text = "Glowing: the plugin controls the LED (live colour)  ·  faint: RaceHub controls it  ·  click an LED to edit it, Ctrl+click for several",
                Foreground = TextDim, FontSize = 11, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0)
            };
            DockPanel.SetDock(legend, Dock.Bottom);
            wheelArea.Children.Add(legend);
            wheelArea.Children.Add(new Viewbox { Stretch = Stretch.Uniform, Child = BuildWheel() });
            root.Children.Add(wheelArea);
            Content = root;

            Loaded += (s, e) => _timer.Start();
            Unloaded += (s, e) => { _timer.Stop(); if (_saveTimer.IsEnabled) { _saveTimer.Stop(); _plugin.SaveSettings(); } };

            UpdateProfileControls();
            ShowSelection();
        }

        // ---------------------------------------------------------------- header

        UIElement BuildHeader()
        {
            // Each group stays together when the row wraps (the Devices dialog is narrower than the plugin page).
            var bar = new WrapPanel();
            _pluginEnabledBox = new CheckBox { Content = "Plugin sends to the wheel", IsChecked = _plugin.Settings.Enabled, Margin = new Thickness(0, 3, 22, 3), VerticalAlignment = VerticalAlignment.Center };
            _pluginEnabledBox.Click += (s, e) => { _plugin.Settings.Enabled = _pluginEnabledBox.IsChecked == true; ScheduleSave(); };
            _onlyInGameBox = new CheckBox { Content = "Only while a game runs", IsChecked = _plugin.Settings.OnlyWhenGameRunning, Margin = new Thickness(0, 3, 22, 3), VerticalAlignment = VerticalAlignment.Center };
            _onlyInGameBox.Click += (s, e) => { _plugin.Settings.OnlyWhenGameRunning = _onlyInGameBox.IsChecked == true; ScheduleSave(); };

            var brightness = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 3, 0, 3), ToolTip = "Brightness of the colours from your own rules and of the flag colours" };
            brightness.Children.Add(new TextBlock { Text = "BRIGHTNESS", Foreground = Brand.Green, FontFamily = Brand.Heading, FontWeight = FontWeights.Bold, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
            _brightness = new Slider { Minimum = 10, Maximum = 255, Width = 150, Value = _plugin.Settings.Brightness, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true };
            var brightnessValue = new TextBlock { Text = _plugin.Settings.Brightness.ToString(CultureInfo.InvariantCulture), Foreground = TextLight, FontFamily = Brand.Mono, FontSize = 12.5, Width = 32, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _brightness.ValueChanged += (s, e) =>
            {
                _plugin.Settings.Brightness = (int)_brightness.Value;
                brightnessValue.Text = ((int)_brightness.Value).ToString(CultureInfo.InvariantCulture);
                ScheduleSave();
            };
            brightness.Children.Add(_brightness);
            brightness.Children.Add(brightnessValue);

            bar.Children.Add(_pluginEnabledBox);
            bar.Children.Add(_onlyInGameBox);
            bar.Children.Add(brightness);
            return bar;
        }

        /// <summary>Bottom line of the top card: which profile is in use (left) and the live status (right).</summary>
        UIElement BuildStatusRow()
        {
            _status = new TextBlock { Foreground = TextDim, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
            _statusDot = new System.Windows.Shapes.Ellipse { Width = 9, Height = 9, Fill = LedOffStroke, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            var status = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
            status.Children.Add(_statusDot);
            status.Children.Add(_status);
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            DockPanel.SetDock(status, Dock.Right);
            row.Children.Add(status);
            _profileInfo.FontSize = 11.5;
            _profileInfo.Margin = new Thickness(0);
            _profileInfo.TextWrapping = TextWrapping.Wrap;
            row.Children.Add(_profileInfo);
            return row;
        }

        // ---------------------------------------------------------------- game profiles

        UIElement BuildProfileBar()
        {
            var bar = new WrapPanel();
            bar.Children.Add(new TextBlock { Text = "PROFILE", Foreground = Brand.Green, FontFamily = Brand.Heading, FontWeight = FontWeights.Bold, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
            _profileBox = new ComboBox { Width = 240, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _profileBox.SelectionChanged += (s, e) =>
            {
                if (_loading || !(_profileBox.SelectedItem is ComboBoxItem item)) return;
                SwitchEditProfile(item.Tag as GameProfile);
            };
            _newProfileButton = SmallButton("New profile for this game", CreateProfileForCurrentGame);
            _newProfileButton.VerticalAlignment = VerticalAlignment.Center;
            _deleteProfileButton = SmallButton("Delete profile", DeleteEditedProfile);
            _deleteProfileButton.VerticalAlignment = VerticalAlignment.Center;
            _profileInfo = new TextBlock { Foreground = TextDim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
            bar.Children.Add(_profileBox);
            bar.Children.Add(_newProfileButton);
            bar.Children.Add(_deleteProfileButton);
            FillProfileBox();
            return bar;
        }

        void FillProfileBox()
        {
            _loading = true;
            try
            {
                var active = _plugin.ActiveProfile;
                _profileBox.Items.Clear();
                var profiles = new List<GameProfile> { null };
                lock (_plugin.SettingsLock) profiles.AddRange(_plugin.Settings.GameProfiles.OrderBy(p => p.Game, StringComparer.OrdinalIgnoreCase));
                foreach (var p in profiles)
                {
                    var item = new ComboBoxItem { Content = AsetekButtonLedsPlugin.ProfileName(p) + (p == active ? "  (in use)" : ""), Tag = p };
                    _profileBox.Items.Add(item);
                    if (p == _editProfile) _profileBox.SelectedItem = item;
                }
            }
            finally { _loading = false; }
            UpdateProfileControls();
        }

        void SwitchEditProfile(GameProfile profile)
        {
            if (_saveTimer.IsEnabled) { _saveTimer.Stop(); _plugin.SaveSettings(); }
            _editProfile = profile;
            _selected.Clear();
            RebuildFlagGrid();
            ShowSelection();
            _drawn.Clear();    // redraw every LED: which ones the plugin controls may differ
            Refresh();
            UpdateProfileControls();
        }

        void UpdateProfileControls()
        {
            string game = _plugin.CurrentGame;
            _shownGame = game;
            bool hasOwn = _plugin.ProfileFor(game) != null;
            _newProfileButton.Content = (string.IsNullOrEmpty(game) ? "New profile for this game" : "New profile for " + game).ToUpperInvariant();
            _newProfileButton.IsEnabled = !string.IsNullOrEmpty(game) && !hasOwn;
            _newProfileButton.ToolTip = string.IsNullOrEmpty(game) ? "Select a game in SimHub first."
                : hasOwn ? game + " already has its own profile."
                : "Copies the profile shown now (" + AsetekButtonLedsPlugin.ProfileName(_editProfile) + ") as a starting point.";
            _deleteProfileButton.IsEnabled = _editProfile != null;

            if (_flagsProfileText != null) _flagsProfileText.Text = "Profile: " + AsetekButtonLedsPlugin.ProfileName(_editProfile);
            var active = _plugin.ActiveProfile;
            _profileInfo.Text = "SimHub game: " + (string.IsNullOrEmpty(game) ? "none" : game) + " → in use: " + AsetekButtonLedsPlugin.ProfileName(active)
                + (active != _editProfile ? ". The wheel shows the live colours of the profile in use." : "");
        }

        void CreateProfileForCurrentGame()
        {
            string game = _plugin.CurrentGame;
            if (string.IsNullOrEmpty(game)) return;
            var profile = _plugin.CreateProfile(game, _editProfile);
            _editProfile = profile;
            FillProfileBox();
            SwitchEditProfile(profile);
        }

        void DeleteEditedProfile()
        {
            var profile = _editProfile;
            if (profile == null) return;
            if (MessageBox.Show($"Delete the profile for {profile.Game}? That game then uses the default profile again.", "Delete profile",
                    MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
            _plugin.DeleteProfile(profile);
            _editProfile = null;
            FillProfileBox();
            SwitchEditProfile(null);
        }

        // ---------------------------------------------------------------- wheel drawing

        // Drawing of the Forte Formula Pro in RaceHub's style; geometry comes from WheelLayout (900 x 600).
        Canvas BuildWheel()
        {
            var c = new Canvas { Width = WheelLayout.Width, Height = WheelLayout.Height, Background = Brushes.Transparent };

            // Body (carbon) with hand openings, rubber grips.
            var body = Geometry.Parse("F0 " + WheelLayout.BodyPath);
            c.Children.Add(new Path { Data = body, Fill = Vertical("#3A3A3A", "#1D1D1D"), Stroke = Hex("#555555"), StrokeThickness = 1.5, IsHitTestVisible = false });
            c.Children.Add(new Path { Data = body, Fill = CarbonBrush(), IsHitTestVisible = false });
            c.Children.Add(new Path { Data = Geometry.Parse(WheelLayout.GripLeftPath), Fill = Hex("#151515"), Stroke = Hex("#2C2C2C"), IsHitTestVisible = false });
            c.Children.Add(new Path { Data = Geometry.Parse(WheelLayout.GripRightPath), Fill = Hex("#151515"), Stroke = Hex("#2C2C2C"), IsHitTestVisible = false });

            // Display housing and screen.
            var h = WheelLayout.Housing;
            c.Children.Add(Place(new Rectangle { Width = h.W, Height = h.H, RadiusX = 14, RadiusY = 14, Fill = Hex("#0D0D0D"), Stroke = Hex("#3C3C3C"), IsHitTestVisible = false }, h.X, h.Y));
            var sc = WheelLayout.Screen;
            var screenFill = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            screenFill.GradientStops.Add(new GradientStop(Color.FromRgb(0x1B, 0x1B, 0x1B), 0));
            screenFill.GradientStops.Add(new GradientStop(Color.FromRgb(0x14, 0x14, 0x14), 0.5));
            screenFill.GradientStops.Add(new GradientStop(Color.FromRgb(0x0C, 0x0C, 0x0C), 0.5));
            screenFill.GradientStops.Add(new GradientStop(Color.FromRgb(0x08, 0x08, 0x08), 1));
            c.Children.Add(Place(new Rectangle { Width = sc.W, Height = sc.H, RadiusX = 4, RadiusY = 4, Fill = screenFill, Stroke = Hex("#2A2A2A"), IsHitTestVisible = false }, sc.X, sc.Y));
            c.Children.Add(Place(new TextBlock { Text = "Click an LED to edit it\nCtrl+click to select several", Foreground = TextDim, FontSize = 13, Width = sc.W, TextAlignment = TextAlignment.Center, IsHitTestVisible = false }, sc.X, sc.Y + 52));

            // Decoration: rocker switches, orange encoders, thumb encoders, captions.
            foreach (var r in WheelLayout.Rockers)
            {
                c.Children.Add(Place(new Rectangle { Width = r.W, Height = r.H, RadiusX = 5, RadiusY = 5, Fill = Hex("#2B2B2B"), Stroke = Hex("#4A4A4A"), IsHitTestVisible = false }, r.X, r.Y));
                for (int i = 1; i < 5; i++)
                    c.Children.Add(new Line { X1 = r.X + 5, X2 = r.X + r.W - 5, Y1 = r.Y + i * r.H / 5, Y2 = r.Y + i * r.H / 5, Stroke = Hex("#555555"), StrokeThickness = 2, IsHitTestVisible = false });
            }
            foreach (var o in WheelLayout.OrangeKnobs)
                c.Children.Add(Place(new Ellipse { Width = o.R * 2, Height = o.R * 2, Fill = Radial("#D9783A", "#8A3E14"), Stroke = Hex("#2A1206"), IsHitTestVisible = false }, o.X - o.R, o.Y - o.R));
            foreach (var x in WheelLayout.Hexes)
            {
                var pts = new PointCollection();
                for (int i = 0; i < 6; i++) pts.Add(new Point(x.X + x.R * Math.Cos(Math.PI / 3 * i), x.Y + x.R * Math.Sin(Math.PI / 3 * i)));
                c.Children.Add(new Polygon { Points = pts, Fill = Hex("#1B1B1B"), Stroke = Hex("#888888"), StrokeThickness = 1.5, IsHitTestVisible = false });
            }
            foreach (var cap in WheelLayout.Captions)
            {
                bool logo = cap.Text == "FORTE";
                var t = new TextBlock { Text = cap.Text, FontSize = cap.Size, Foreground = logo ? Hex("#BBBBBB") : TextDim, FontWeight = logo ? FontWeights.Bold : FontWeights.Normal, IsHitTestVisible = false };
                c.Children.Add(Place(t, cap.X, cap.Y - cap.Size));   // captions are given by baseline
            }

            // LEDs: rev lights and flags.
            foreach (var g in WheelLayout.Segments)
                AddLed(c, g.Index, new Rectangle { Width = g.W, Height = g.H, RadiusX = 2, RadiusY = 2 }, g.X, g.Y);

            // Arrows.
            foreach (var a in WheelLayout.Arrows)
            {
                var tri = new Polygon { Points = new PointCollection { new Point(0, 14), new Point(7, 0), new Point(14, 14) }, RenderTransform = new RotateTransform(a.Angle, 7, 7) };
                AddLed(c, a.Index, tri, a.X - 7, a.Y - 7);
            }

            // Push buttons with their label badge (the LED).
            foreach (var b in WheelLayout.Buttons)
            {
                double r = WheelLayout.ButtonRadius;
                int idx = b.Index;
                var bezel = new Ellipse { Width = (r + 4) * 2, Height = (r + 4) * 2, Fill = Hex("#111111"), Stroke = Hex("#3A3A3A"), Cursor = Cursors.Hand };
                var cap = new Ellipse { Width = r * 2, Height = r * 2, Fill = ButtonFill(), IsHitTestVisible = false };
                bezel.MouseLeftButtonDown += (s, e) => { Select(idx, (Keyboard.Modifiers & ModifierKeys.Control) != 0); e.Handled = true; };
                c.Children.Add(Place(bezel, b.BtnX - r - 4, b.BtnY - r - 4));
                c.Children.Add(Place(cap, b.BtnX - r, b.BtnY - r));

                double bx = b.BtnX - WheelLayout.BadgeW / 2, by = b.BtnY - r - WheelLayout.BadgeGap - WheelLayout.BadgeH;
                AddLed(c, idx, new Rectangle { Width = WheelLayout.BadgeW, Height = WheelLayout.BadgeH, RadiusX = 4, RadiusY = 4 }, bx, by);
                var label = new TextBlock { Text = b.Label, FontSize = 11, FontWeight = FontWeights.Bold, Width = WheelLayout.BadgeW, TextAlignment = TextAlignment.Center, Foreground = Hex("#9A9A9A"), IsHitTestVisible = false };
                _badgeText[idx] = label;
                c.Children.Add(Place(label, bx, by + 2));
            }

            // Rotary knobs with their LED rings.
            foreach (var ring in WheelLayout.Rings)
            {
                for (int i = 0; i < 4; i++)
                    AddLed(c, ring.Indexes[i], new Path { Data = Arc(ring.X, ring.Y, WheelLayout.RingOuter, WheelLayout.RingInner, -45 + i * 90 + 4, 45 + i * 90 - 4) }, 0, 0);
                double k = WheelLayout.KnobRadius;
                c.Children.Add(Place(new Ellipse { Width = k * 2, Height = k * 2, Fill = Radial("#262626", "#111111", "#777777"), Stroke = Hex("#555555"), IsHitTestVisible = false }, ring.X - k, ring.Y - k));
                for (int i = 0; i < 16; i++)
                {
                    double an = i * Math.PI / 8;
                    c.Children.Add(new Line { X1 = ring.X + (k - 7) * Math.Cos(an), Y1 = ring.Y + (k - 7) * Math.Sin(an), X2 = ring.X + (k - 1) * Math.Cos(an), Y2 = ring.Y + (k - 1) * Math.Sin(an), Stroke = Hex("#3C3C3C"), StrokeThickness = 2, IsHitTestVisible = false });
                }
                c.Children.Add(Place(new TextBlock { Text = ring.Label, FontSize = 11, Foreground = TextDim, Width = 80, TextAlignment = TextAlignment.Center, IsHitTestVisible = false }, ring.X - 40, ring.Y + WheelLayout.RingOuter + 2));
            }
            return c;
        }

        void AddLed(Canvas c, int index, Shape shape, double x, double y)
        {
            shape.Fill = LedOff;
            shape.Stroke = LedOffStroke;
            shape.StrokeThickness = 1;
            shape.Cursor = Cursors.Hand;
            shape.ToolTip = $"{LedLayout.LabelOf(index)}  (LED {index}, effects position {PositionOf(index)})";
            shape.MouseLeftButtonDown += (s, e) => { Select(index, (Keyboard.Modifiers & ModifierKeys.Control) != 0); e.Handled = true; };
            _shapes[index] = shape;
            c.Children.Add(Place(shape, x, y));
        }

        static Brush Vertical(string top, string bottom) =>
            new LinearGradientBrush((Color)ColorConverter.ConvertFromString(top), (Color)ColorConverter.ConvertFromString(bottom), 90);

        static Brush Radial(string centre, string edge, string rim = null)
        {
            var b = new RadialGradientBrush();
            b.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(centre), 0));
            if (rim == null) b.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(edge), 1));
            else
            {
                b.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(edge), 0.8));
                b.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(rim), 1));
            }
            return b;
        }

        static Brush ButtonFill() => Radial("#1A1A1A", "#0B0B0B", "#6A6A6A");

        /// <summary>Subtle diagonal weave, like RaceHub's carbon texture.</summary>
        static Brush CarbonBrush()
        {
            var drawing = new GeometryDrawing(new SolidColorBrush(Color.FromArgb(9, 255, 255, 255)), null, new RectangleGeometry(new Rect(0, 0, 3, 6)));
            return new DrawingBrush(drawing)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 6, 6),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, 6, 6),
                ViewboxUnits = BrushMappingMode.Absolute,
                Transform = new RotateTransform(45),
            };
        }

        static int PositionOf(int index)
        {
            var p = LedLayout.Positions;
            for (int i = 0; i < p.Length; i++) if (p[i].Index == index) return i + 1;
            return 0;
        }

        static Path Triangle(double x1, double y1, double x2, double y2, double x3, double y3, double angle)
        {
            var g = new PathGeometry();
            var f = new PathFigure { StartPoint = new Point(x1, y1), IsClosed = true };
            f.Segments.Add(new LineSegment(new Point(x2, y2), true));
            f.Segments.Add(new LineSegment(new Point(x3, y3), true));
            g.Figures.Add(f);
            return new Path { Data = g, RenderTransform = new RotateTransform(angle, 7, 7) };
        }

        static Geometry Arc(double cx, double cy, double rOuter, double rInner, double startDeg, double endDeg)
        {
            Point P(double r, double deg) { double a = (deg - 90) * Math.PI / 180; return new Point(cx + r * Math.Cos(a), cy + r * Math.Sin(a)); }
            var f = new PathFigure { StartPoint = P(rOuter, startDeg), IsClosed = true };
            f.Segments.Add(new ArcSegment(P(rOuter, endDeg), new Size(rOuter, rOuter), 0, false, SweepDirection.Clockwise, true));
            f.Segments.Add(new LineSegment(P(rInner, endDeg), true));
            f.Segments.Add(new ArcSegment(P(rInner, startDeg), new Size(rInner, rInner), 0, false, SweepDirection.Counterclockwise, true));
            var g = new PathGeometry();
            g.Figures.Add(f);
            return g;
        }

        static UIElement Place(UIElement e, double x, double y)
        {
            Canvas.SetLeft(e, x);
            Canvas.SetTop(e, y);
            return e;
        }

        // ---------------------------------------------------------------- editor panel

        /// <summary>Right-hand side: LED editor, flags, idle and system settings as tabs.</summary>
        UIElement BuildSideTabs()
        {
            BuildEditor();
            BuildSidePanels();
            _sideTabs = new TabControl { Width = 450, Margin = new Thickness(0, 0, 10, 10), Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
            TabItem Tab(string header, UIElement content) => new TabItem
            {
                Header = header,
                Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = Card(content, new Thickness(0, 6, 4, 4)) }
            };
            _ledTab = Tab("LED", _editorPanel);
            _flagsTab = Tab("FLAGS", _flagsPanel);
            _idleTab = Tab("IDLE", _idlePanel);
            _systemTab = Tab("SYSTEM", _systemPanel);
            foreach (var t in new[] { _ledTab, _flagsTab, _idleTab, _systemTab }) _sideTabs.Items.Add(t);
            _sideTabs.SelectedItem = _ledTab;
            return _sideTabs;
        }

        static Border Card(UIElement child, Thickness margin) => new Border
        {
            Background = Brand.Card, BorderBrush = Brand.CardBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 12, 16, 14), Margin = margin, Child = child
        };

        /// <summary>Steering-wheel mark (green rim, white spokes, orange paddles) with the page title.</summary>
        UIElement BuildBrandBlock()
        {
            var mark = new Canvas { Width = 40, Height = 40, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            mark.Children.Add(Place(new Rectangle { Width = 5, Height = 16, RadiusX = 2, RadiusY = 2, Fill = Brand.Orange }, 1, 12));
            mark.Children.Add(Place(new Rectangle { Width = 5, Height = 16, RadiusX = 2, RadiusY = 2, Fill = Brand.Orange }, 34, 12));
            mark.Children.Add(Place(new Ellipse { Width = 30, Height = 30, Stroke = Brand.Green, StrokeThickness = 3.5 }, 5, 5));
            foreach (var (x2, y2) in new[] { (7.5, 20.0), (32.5, 20.0), (20.0, 32.5) })
                mark.Children.Add(new Line { X1 = 20, Y1 = 20, X2 = x2, Y2 = y2, Stroke = Brand.Text, StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round });
            mark.Children.Add(Place(new Ellipse { Width = 9, Height = 9, Fill = Brand.Text }, 15.5, 15.5));

            var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            title.Children.Add(new TextBlock { Text = "SIM-SPARES", FontFamily = Brand.Heading, FontWeight = FontWeights.Bold, FontSize = 22, Foreground = Brand.Text, Margin = new Thickness(0, -4, 0, -4) });
            title.Children.Add(new TextBlock { Text = "ASETEK BUTTON LEDS", FontFamily = Brand.Heading, FontWeight = FontWeights.SemiBold, FontSize = 13, Foreground = Brand.Green });

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(mark);
            row.Children.Add(title);
            var block = new Border { BorderBrush = Brand.Divider, BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(0, 0, 18, 0), Margin = new Thickness(0, 0, 18, 0), Child = row };
            return block;
        }

        void BuildEditor()
        {
            _editorPanel = new StackPanel();
            _title = new TextBlock { FontSize = 22, FontFamily = Brand.Heading, FontWeight = FontWeights.Bold, Foreground = TextLight, TextWrapping = TextWrapping.Wrap };
            _hint = new TextBlock { Foreground = TextDim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 10) };
            _editorPanel.Children.Add(_title);
            _editorPanel.Children.Add(new Border { Height = 2, Width = 40, HorizontalAlignment = HorizontalAlignment.Left, Background = Brand.Green, Margin = new Thickness(0, 4, 0, 0) });
            _editorPanel.Children.Add(_hint);
            _deselect = new TextBlock { Text = "Deselect all", Foreground = TextDim, TextDecorations = TextDecorations.Underline, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 0, 8) };
            _deselect.MouseLeftButtonDown += (s2, e2) => { _selected.Clear(); ShowSelection(); Refresh(); };
            _editorPanel.Children.Add(_deselect);

            _ledPanel = new StackPanel();
            _editorPanel.Children.Add(_ledPanel);

            _enabledBox = new CheckBox { Content = "Plugin controls this LED (RaceHub leaves it alone)", Foreground = TextLight, Margin = new Thickness(0, 4, 0, 8) };
            _enabledBox.Click += (s, e) => ForSelected(l => l.Enabled = _enabledBox.IsChecked == true);
            _ledPanel.Children.Add(_enabledBox);

            _ledPanel.Children.Add(Caption("Colour source"));
            _srcRules = new RadioButton { Content = "Own rules (below)", GroupName = "src", Foreground = TextLight };
            _srcSimHub = new RadioButton { Content = "SimHub LED effects (tab 'Button LED effects')", GroupName = "src", Foreground = TextLight, Margin = new Thickness(0, 2, 0, 8) };
            _srcRules.Checked += (s, e) => { ForSelected(l => l.Source = LedSource.Rules); UpdateRulesVisibility(); };
            _srcSimHub.Checked += (s, e) => { ForSelected(l => l.Source = LedSource.SimHub); UpdateRulesVisibility(); };
            _ledPanel.Children.Add(_srcRules);
            _ledPanel.Children.Add(_srcSimHub);

            _rulesSection = new StackPanel();
            _rulesSection.Children.Add(Caption("Base colour (when no rule matches)"));
            _rulesSection.Children.Add(ColorRow(out _defaultColorBox, out _defaultSwatch, hex => ForSelected(l => l.DefaultColor = hex)));

            _rulesSection.Children.Add(Caption("Rules (first match wins)"));
            _rulesList = new ListBox { Height = 140, Background = Body, Foreground = TextLight, BorderBrush = Rim };
            _rulesList.SelectionChanged += (s, e) => ShowRule();
            _rulesSection.Children.Add(_rulesList);

            var ruleButtons = new WrapPanel { Margin = new Thickness(0, 4, 0, 6) };
            ruleButtons.Children.Add(SmallButton("Add", AddRule));
            ruleButtons.Children.Add(SmallButton("Remove", RemoveRule));
            ruleButtons.Children.Add(SmallButton("Up", () => MoveRule(-1)));
            ruleButtons.Children.Add(SmallButton("Down", () => MoveRule(1)));
            ruleButtons.Children.Add(SmallButton("Copy rules to selection", CopyRulesToSelection));
            _rulesSection.Children.Add(ruleButtons);

            _ruleEditor = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            _ruleEditor.Children.Add(Caption("Name"));
            _ruleName = Input(t => EditRule(r => r.Name = t));
            _ruleEditor.Children.Add(_ruleName);

            _ruleEditor.Children.Add(Caption("SimHub property (type to search, raw game data included)"));
            _ruleEditor.Children.Add(BuildPropertyPicker());
            _liveValue = new TextBlock { Foreground = Brand.Green, FontFamily = Brand.Mono, FontSize = 12, Margin = new Thickness(0, 3, 0, 4) };
            _ruleEditor.Children.Add(_liveValue);

            _ruleEditor.Children.Add(Caption("Condition"));
            var condRow = new DockPanel();
            _ruleComparison = new ComboBox { Width = 150, ItemsSource = Enum.GetValues(typeof(Comparison)) };
            _ruleComparison.SelectionChanged += (s, e) => { if (_ruleComparison.SelectedItem is Comparison c) EditRule(r => r.Comparison = c); };
            DockPanel.SetDock(_ruleComparison, Dock.Left);
            condRow.Children.Add(_ruleComparison);
            _ruleValue = Input(t => { if (double.TryParse(t.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) EditRule(r => r.Value = v); });
            _ruleValue.Margin = new Thickness(6, 0, 0, 0);
            condRow.Children.Add(_ruleValue);
            _ruleEditor.Children.Add(condRow);

            _ruleEditor.Children.Add(Caption("Colour"));
            _ruleEditor.Children.Add(ColorRow(out _ruleColor, out _ruleSwatch, hex => EditRule(r => r.Color = hex)));

            _ruleEditor.Children.Add(Caption("Blink (ms on/off, 0 = steady)"));
            _ruleBlink = Input(t => { if (int.TryParse(t, out var v) && v >= 0) EditRule(r => r.BlinkMs = v); });
            _ruleEditor.Children.Add(_ruleBlink);

            _ruleIgnoreZero = new CheckBox { Content = "Ignore while the value is 0 (e.g. fuel laps before the first lap)", Foreground = TextLight, Margin = new Thickness(0, 6, 0, 0) };
            _ruleIgnoreZero.Click += (s, e) => EditRule(r => r.IgnoreZero = _ruleIgnoreZero.IsChecked == true);
            _ruleEditor.Children.Add(_ruleIgnoreZero);
            _ruleEnabled = new CheckBox { Content = "Rule active", Foreground = TextLight, Margin = new Thickness(0, 4, 0, 0) };
            _ruleEnabled.Click += (s, e) => EditRule(r => r.Enabled = _ruleEnabled.IsChecked == true);
            _ruleEditor.Children.Add(_ruleEnabled);

            _rulesSection.Children.Add(_ruleEditor);
            _ledPanel.Children.Add(_rulesSection);
        }

        // ---------------------------------------------------------------- property picker

        // A text box with a search list: every SimHub property, including the game's raw data
        // (DataCorePlugin.GameRawData.*, which SimHub registers while a game runs).
        UIElement BuildPropertyPicker()
        {
            var panel = new StackPanel();
            _ruleProperty = new TextBox();
            _propList = new ListBox { MaxHeight = 280, Background = Body, Foreground = TextLight, BorderBrush = Rim, FontSize = 12 };
            VirtualizingPanel.SetIsVirtualizing(_propList, true);
            _propPopup = new Popup { PlacementTarget = _ruleProperty, Placement = PlacementMode.Bottom, StaysOpen = false, Child = _propList };
            _propHint = new TextBlock { Foreground = TextDim, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };

            _ruleProperty.TextChanged += (s, e) =>
            {
                EditRule(r => r.Property = _ruleProperty.Text.Trim());
                if (!_loading && _ruleProperty.IsKeyboardFocused) ShowPropertyMatches();
            };
            _ruleProperty.GotKeyboardFocus += (s, e) => { if (!_loading) ShowPropertyMatches(); };
            _ruleProperty.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Down && _propPopup.IsOpen && _propList.Items.Count > 0)
                {
                    _propList.SelectedIndex = 0;
                    (_propList.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape) _propPopup.IsOpen = false;
            };
            _propList.PreviewMouseLeftButtonUp += (s, e) => PickProperty();
            _propList.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { PickProperty(); e.Handled = true; }
                else if (e.Key == Key.Escape) { _propPopup.IsOpen = false; _ruleProperty.Focus(); e.Handled = true; }
            };

            panel.Children.Add(_ruleProperty);
            panel.Children.Add(_propHint);
            panel.Children.Add(_propPopup);
            return panel;
        }

        void PickProperty()
        {
            if (!(_propList.SelectedItem is string name) || name.StartsWith("…")) return;
            _propPopup.IsOpen = false;
            _ruleProperty.Text = name;
            _ruleProperty.Focus();
            _ruleProperty.CaretIndex = name.Length;
            _propPopup.IsOpen = false;
        }

        /// <summary>All SimHub property names (refreshed every few seconds: raw game data appears once a game runs).</summary>
        List<string> AllProperties()
        {
            if (_allProps != null && (DateTime.Now - _propsLoadedAt).TotalSeconds < 5) return _allProps;
            var names = new HashSet<string>(CommonProperties, StringComparer.OrdinalIgnoreCase);
            try
            {
                var live = _plugin.PluginManager?.GetAllPropertiesNames();
                // SimHub also registers short aliases (e.g. "GameRawData.X" next to "DataCorePlugin.GameRawData.X",
                // or "SpeedKmh"); list only the full names.
                if (live != null)
                    foreach (var n in live)
                        if (!string.IsNullOrEmpty(n) && n.Contains('.') && !n.StartsWith("GameRawData.") && !n.StartsWith("GameData."))
                            names.Add(n);
            }
            catch (Exception ex) { _plugin.Log("Reading SimHub's property list failed: " + ex.Message); }
            _allProps = names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            _propsLoadedAt = DateTime.Now;
            return _allProps;
        }

        void ShowPropertyMatches()
        {
            var all = AllProperties();
            int raw = all.Count(n => n.StartsWith("DataCorePlugin.GameRawData.", StringComparison.OrdinalIgnoreCase));
            _propHint.Text = $"{all.Count} properties, {raw} of them raw game data"
                           + (raw == 0 ? " (raw game data appears once a game is running)" : "")
                           + ". Several words: all must match, e.g. \"raw tyre temp\".";

            string text = _ruleProperty.Text.Trim();
            List<string> matches;
            const int max = 300;
            if (text.Length == 0)
                matches = CommonProperties.ToList();
            else
            {
                // Short words for the common parts of a name: "raw" -> GameRawData.
                var words = text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                                .Select(w => w.Equals("raw", StringComparison.OrdinalIgnoreCase) ? "GameRawData." : w).ToArray();
                var found = all.Where(n => words.All(w => n.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0));
                // Common properties first, then normal game data, then the rest (raw data, other plugins).
                var ordered = found.OrderBy(n => CommonProperties.Contains(n) ? 0 : n.StartsWith("DataCorePlugin.GameData.") ? 1 : n.StartsWith("DataCorePlugin.GameRawData.") ? 2 : 3)
                                   .ThenBy(n => n, StringComparer.OrdinalIgnoreCase).Take(max + 1).ToList();
                matches = ordered.Take(max).ToList();
                if (ordered.Count > max) matches.Add("… more: type more letters to narrow down");
                if (matches.Count == 1 && matches[0].Equals(text, StringComparison.OrdinalIgnoreCase)) matches.Clear();
            }
            _propList.ItemsSource = matches;
            _propList.Width = Math.Max(_ruleProperty.ActualWidth, 340);
            _propPopup.IsOpen = matches.Count > 0;
        }

        // ---------------------------------------------------------------- wheel settings (nothing selected)

        void BuildSidePanels()
        {
            var panel = _flagsPanel = new StackPanel();
            var settings = _plugin.Settings;

            panel.Children.Add(Heading("Flags", top: 0));
            _flagsProfileText = new TextBlock { Foreground = TextDim, Margin = new Thickness(0, 0, 0, 6) };
            panel.Children.Add(_flagsProfileText);
            _flagOverrideBox = new CheckBox { Content = "Flags override all LEDs the plugin controls", Foreground = TextLight, IsChecked = settings.FlagOverride, Margin = new Thickness(0, 2, 0, 4) };
            _flagOverrideBox.Click += (s, e) => { settings.FlagOverride = _flagOverrideBox.IsChecked == true; ScheduleSave(); };
            panel.Children.Add(_flagOverrideBox);
            panel.Children.Add(new TextBlock { Text = "While a flag is out, those LEDs show its colour. The first flag in the list wins. Blink: on/off time in ms, 0 = steady.", Foreground = TextDim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
            _flagState = new TextBlock { Foreground = TextLight, Margin = new Thickness(0, 0, 0, 6) };
            panel.Children.Add(_flagState);

            _flagGridHost = new Border();
            panel.Children.Add(_flagGridHost);
            RebuildFlagGrid();

            panel = _idlePanel = new StackPanel();
            panel.Children.Add(Heading("Idle animation", top: 0));
            panel.Children.Add(new TextBlock { Text = "What the LEDs the plugin controls show while no game runs (the profile of the game selected in SimHub).", Foreground = TextDim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 4) });
            _idleMode = new ComboBox { Width = 180, HorizontalAlignment = HorizontalAlignment.Left };
            foreach (var (mode, label) in new[] { (IdleMode.Off, "Off"), (IdleMode.Static, "Static colour"), (IdleMode.Breathing, "Breathing"), (IdleMode.Rainbow, "Rainbow wave"), (IdleMode.Scanner, "Scanner"), (IdleMode.ScannerFlash, "Pneuma (scanner + white flash)") })
            {
                var item = new ComboBoxItem { Content = label, Tag = mode };
                _idleMode.Items.Add(item);
                if (settings.Idle == mode) _idleMode.SelectedItem = item;
            }
            _idleMode.SelectionChanged += (s, e) =>
            {
                if (_idleMode.SelectedItem is ComboBoxItem item && item.Tag is IdleMode mode) { settings.Idle = mode; ScheduleSave(); }
                UpdateIdleControls();
            };
            panel.Children.Add(_idleMode);

            _idleColorPanel = new StackPanel();
            _idleColorPanel.Children.Add(Caption("Colour"));
            _idleColorPanel.Children.Add(ColorRow(out var idleColorBox, out var idleSwatch, hex => { settings.IdleColor = hex; ScheduleSave(); }));
            idleColorBox.Text = settings.IdleColor;
            panel.Children.Add(_idleColorPanel);

            // Colour switching (Breathing / Scanner): a list of colours, the next one at every breath / turn.
            _idleSwitchPanel = new StackPanel();
            _idleSwitchBox = new CheckBox { Content = "Switch colour (every breath / every scanner turn)", Foreground = TextLight, IsChecked = settings.IdleColorSwitch, Margin = new Thickness(0, 8, 0, 2) };
            _idleSwitchBox.Click += (s, e) => { settings.IdleColorSwitch = _idleSwitchBox.IsChecked == true; ScheduleSave(); UpdateIdleControls(); };
            _idleSwitchPanel.Children.Add(_idleSwitchBox);
            _idleColorsPanel = new StackPanel { Margin = new Thickness(0, 2, 0, 0) };
            _idleColorsPanel.Children.Add(new TextBlock { Text = "Colours in order (click one to remove it):", Foreground = TextDim });
            _idleChips = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
            _idleColorsPanel.Children.Add(_idleChips);
            _idleColorsPanel.Children.Add(new TextBlock { Text = "Add a colour:", Foreground = TextDim });
            var addPalette = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            foreach (var hex in Palette)
            {
                if (hex == "#000000" || hex == "#202020") continue;   // black/near-black would just be a pause
                var b = new Border { Width = 20, Height = 20, Margin = new Thickness(0, 0, 4, 4), Background = Hex(hex), BorderBrush = Rim, BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = "Add " + hex };
                b.MouseLeftButtonDown += (s, e) => { lock (_plugin.SettingsLock) settings.IdleColors.Add(hex); ScheduleSave(); RebuildIdleChips(); };
                addPalette.Children.Add(b);
            }
            _idleColorsPanel.Children.Add(addPalette);
            _idleSwitchPanel.Children.Add(_idleColorsPanel);
            panel.Children.Add(_idleSwitchPanel);
            RebuildIdleChips();

            _idleSpeedPanel = new StackPanel();
            _idleSpeedPanel.Children.Add(Caption("Speed"));
            var speed = new Slider { Minimum = 1, Maximum = 10, IsSnapToTickEnabled = true, TickFrequency = 1, Value = settings.IdleSpeed, Width = 200, HorizontalAlignment = HorizontalAlignment.Left };
            speed.ValueChanged += (s, e) => { settings.IdleSpeed = (int)speed.Value; ScheduleSave(); };
            _idleSpeedPanel.Children.Add(speed);
            panel.Children.Add(_idleSpeedPanel);

            panel.Children.Add(Caption("Idle brightness"));
            var idleBrightness = new Slider { Minimum = 10, Maximum = 255, Value = settings.IdleBrightness, Width = 200, HorizontalAlignment = HorizontalAlignment.Left };
            idleBrightness.ValueChanged += (s, e) => { settings.IdleBrightness = (int)idleBrightness.Value; ScheduleSave(); };
            panel.Children.Add(idleBrightness);
            UpdateIdleControls();

            panel = _systemPanel = new StackPanel();
            panel.Children.Add(Heading("RaceHub patch", top: 0));
            panel.Children.Add(new TextBlock
            {
                Text = "Makes RaceHub leave the LEDs the plugin controls alone (no flicker). Apply it again after every RaceHub update. "
                     + "RaceHub is closed while patching and started again afterwards; Windows asks for administrator permission.",
                Foreground = TextDim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 6)
            });
            var buttons = new WrapPanel();
            _patchButton = SmallButton("Patch RaceHub", () => RunPatch(false));
            MakePrimary(_patchButton);
            _restoreButton = SmallButton("Restore original", () => RunPatch(true));
            buttons.Children.Add(_patchButton);
            buttons.Children.Add(_restoreButton);
            panel.Children.Add(buttons);
            _patchStatus = new TextBlock { Foreground = TextLight, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
            panel.Children.Add(_patchStatus);

            panel.Children.Add(new Border { Height = 1, Background = Brand.Divider, Margin = new Thickness(0, 16, 0, 0) });
            panel.Children.Add(Heading("Plugin version"));
            panel.Children.Add(new TextBlock { Text = "Version " + PluginUpdater.VersionText, Foreground = TextLight, FontFamily = Brand.Mono, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) });
            string last = PluginUpdater.LastUpdateResult();
            if (last.Length > 0)
                panel.Children.Add(new TextBlock { Text = "Last update: " + last, Foreground = last.StartsWith("OK") ? Brand.Green : Brand.Red, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 2), ToolTip = PluginUpdater.LastUpdateLog });
            panel.Children.Add(new TextBlock
            {
                Text = "Update now closes SimHub, gets the latest version from GitHub, builds it and starts SimHub again. Needs Git and the .NET SDK; Windows asks for administrator permission.",
                Foreground = TextDim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6)
            });
            var updateButtons = new WrapPanel();
            _checkButton = SmallButton("Check for updates", () => CheckForUpdates());
            _updateButton = SmallButton("Update now", UpdateNow);
            MakePrimary(_updateButton);
            updateButtons.Children.Add(_checkButton);
            updateButtons.Children.Add(_updateButton);
            panel.Children.Add(updateButtons);
            _updateStatus = new TextBlock { Foreground = TextLight, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
            panel.Children.Add(_updateStatus);
            if (_lastCheck != null) ShowCheck(_lastCheck); else Loaded += (s, e) => { if (_lastCheck == null) CheckForUpdates(); };
        }

        async void CheckForUpdates()
        {
            _checkButton.IsEnabled = false;
            _updateStatus.Foreground = TextDim;
            _updateStatus.Text = "Checking GitHub…";
            try { ShowCheck(_lastCheck = await PluginUpdater.CheckAsync()); }
            catch (Exception ex)
            {
                _updateStatus.Foreground = Brand.Red;
                _updateStatus.Text = "Could not check GitHub: " + (ex.InnerException?.Message ?? ex.Message);
            }
            finally { _checkButton.IsEnabled = true; }
        }

        void ShowCheck(PluginUpdater.CheckResult result)
        {
            _updateStatus.Foreground = result.UpdateAvailable ? Brand.Orange : TextLight;
            _updateStatus.Text = result.Message;
        }

        void UpdateNow()
        {
            string question = (_lastCheck != null && !_lastCheck.UpdateAvailable ? _lastCheck.Message + "\n\n" : "")
                + "SimHub will close, the plugin is updated from GitHub and built, and SimHub starts again.\n\nContinue?";
            if (MessageBox.Show(question, "Update Asetek Button LEDs", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;

            _plugin.SaveSettings();
            string error;
            try { error = PluginUpdater.StartUpdate(_plugin.Log); }
            catch (Exception ex) { error = "Update could not start: " + ex.Message; }
            if (error != null)
            {
                _updateStatus.Foreground = Brand.Red;
                _updateStatus.Text = error;
                return;
            }
            _updateStatus.Text = "Updating… SimHub closes now.";
            // The update window waits for SimHub to exit, because the plugin DLL can't be replaced while it is loaded.
            Application.Current?.Dispatcher.BeginInvoke(new Action(() => Application.Current.Shutdown()));
        }

        /// <summary>The flag list of the profile being edited.</summary>
        void RebuildFlagGrid()
        {
            if (_flagGridHost == null) return;
            _flagRows.Clear();
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(78) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            int row = 0;
            void Cell(UIElement el, int col) { Grid.SetRow(el, row); Grid.SetColumn(el, col); grid.Children.Add(el); }
            grid.RowDefinitions.Add(new RowDefinition());
            Cell(new TextBlock { Text = "Flag", Foreground = TextDim }, 0);
            Cell(new TextBlock { Text = "Colour", Foreground = TextDim }, 2);
            Cell(new TextBlock { Text = "Blink", Foreground = TextDim }, 3);

            foreach (var flag in _plugin.FlagsOf(_editProfile) ?? new List<FlagSetting>())
            {
                var f = flag;
                row++;
                grid.RowDefinitions.Add(new RowDefinition());
                var on = new CheckBox { Content = f.Name, Foreground = TextLight, IsChecked = f.Enabled, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 3, 4, 3), ToolTip = f.Property };
                on.Click += (s, e) => { lock (_plugin.SettingsLock) f.Enabled = on.IsChecked == true; ScheduleSave(); };
                Cell(on, 0);

                var swatch = new Border { Width = 22, Height = 20, BorderBrush = Rim, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 4, 0), Background = Hex(NormalizeHex(f.Color) ?? "#000000"), Cursor = Cursors.Hand, ToolTip = "Click to pick a colour" };
                var color = new TextBox { Text = f.Color, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
                color.TextChanged += (s, e) =>
                {
                    var hex = NormalizeHex(color.Text);
                    if (hex == null) return;
                    swatch.Background = Hex(hex);
                    lock (_plugin.SettingsLock) f.Color = hex;
                    ScheduleSave();
                };
                swatch.MouseLeftButtonDown += (s, e) => ShowPalette(swatch, hex => color.Text = hex);
                Cell(swatch, 1);
                Cell(color, 2);

                var blink = new TextBox { Text = f.BlinkMs.ToString(CultureInfo.InvariantCulture), VerticalAlignment = VerticalAlignment.Center };
                blink.TextChanged += (s, e) => { if (int.TryParse(blink.Text, out var v) && v >= 0) { lock (_plugin.SettingsLock) f.BlinkMs = v; ScheduleSave(); } };
                Cell(blink, 3);

                var state = new TextBlock { Text = "●", Foreground = LedOffStroke, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, ToolTip = "Lit while this flag is out" };
                Cell(state, 4);
                _flagRows.Add((f, state));
            }
            _flagGridHost.Child = grid;
        }

        void RebuildIdleChips()
        {
            var settings = _plugin.Settings;
            _idleChips.Children.Clear();
            List<string> colors;
            lock (_plugin.SettingsLock) colors = settings.IdleColors.ToList();
            for (int i = 0; i < colors.Count; i++)
            {
                int index = i;
                var hex = NormalizeHex(colors[i]) ?? "#000000";
                var chip = new Border { Width = 26, Height = 22, Margin = new Thickness(0, 0, 4, 4), Background = Hex(hex), BorderBrush = Rim, BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = $"{index + 1}: {hex} (click to remove)" };
                chip.MouseLeftButtonDown += (s, e) =>
                {
                    lock (_plugin.SettingsLock) { if (index < settings.IdleColors.Count && settings.IdleColors.Count > 1) settings.IdleColors.RemoveAt(index); }
                    ScheduleSave();
                    RebuildIdleChips();
                };
                _idleChips.Children.Add(chip);
            }
        }

        void UpdateIdleControls()
        {
            if (_idleColorPanel == null || _idleSwitchPanel == null || _idleSpeedPanel == null) return;
            var mode = _plugin.Settings.Idle;
            bool canSwitch = mode == IdleMode.Breathing || mode == IdleMode.Scanner;
            bool flash = mode == IdleMode.ScannerFlash;                 // always goes through the colour list
            bool switching = flash || canSwitch && _plugin.Settings.IdleColorSwitch;
            _idleSwitchPanel.Visibility = canSwitch || flash ? Visibility.Visible : Visibility.Collapsed;
            if (_idleSwitchBox != null) _idleSwitchBox.Visibility = flash ? Visibility.Collapsed : Visibility.Visible;
            _idleColorsPanel.Visibility = switching ? Visibility.Visible : Visibility.Collapsed;
            _idleColorPanel.Visibility = (mode == IdleMode.Static || canSwitch) && !switching ? Visibility.Visible : Visibility.Collapsed;
            _idleSpeedPanel.Visibility = mode == IdleMode.Breathing || mode == IdleMode.Rainbow || mode == IdleMode.Scanner || flash ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Section heading: a green bar and the title in Rajdhani capitals.</summary>
        UIElement Heading(string text, double top = 14)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, top, 0, 6) };
            row.Children.Add(new Border { Width = 3, Height = 16, Background = Brand.Green, CornerRadius = new CornerRadius(1), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = text.ToUpperInvariant(), FontFamily = Brand.Heading, FontWeight = FontWeights.Bold, FontSize = 18, Foreground = TextLight, VerticalAlignment = VerticalAlignment.Center });
            return row;
        }

        /// <summary>Small colour palette below a swatch.</summary>
        void ShowPalette(FrameworkElement target, Action<string> pick)
        {
            var popup = new Popup { PlacementTarget = target, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true };
            var pal = new WrapPanel { Width = 6 * 24 + 8, Background = PanelBrush };
            foreach (var hex in Palette)
            {
                var b = new Border { Width = 20, Height = 20, Margin = new Thickness(2), Background = Hex(hex), BorderBrush = Rim, BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = hex };
                b.MouseLeftButtonDown += (s, e) => { pick(hex); popup.IsOpen = false; };
                pal.Children.Add(b);
            }
            popup.Child = new Border { Child = pal, BorderBrush = Rim, BorderThickness = new Thickness(1), Padding = new Thickness(2) };
            popup.IsOpen = true;
        }

        async void RunPatch(bool restore)
        {
            _patchButton.IsEnabled = _restoreButton.IsEnabled = false;
            _patchStatus.Foreground = TextLight;
            _patchStatus.Text = (restore ? "Restoring" : "Patching") + " RaceHub… confirm the Windows permission prompt.";
            try
            {
                string result = await RaceHubPatch.RunAsync(restore, _plugin.Log);
                bool failed = result.IndexOf("cancel", StringComparison.OrdinalIgnoreCase) >= 0
                           || result.IndexOf("fail", StringComparison.OrdinalIgnoreCase) >= 0
                           || result.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0
                           || result.IndexOf("changed", StringComparison.OrdinalIgnoreCase) >= 0
                           || result.IndexOf("denied", StringComparison.OrdinalIgnoreCase) >= 0;
                _patchStatus.Foreground = failed ? Brand.Red : Brand.Green;
                _patchStatus.Text = result;
            }
            catch (Exception ex)
            {
                _patchStatus.Foreground = Brand.Red;
                _patchStatus.Text = "Failed: " + ex.Message;
                _plugin.Log("RaceHub patch failed: " + ex);
            }
            finally { _patchButton.IsEnabled = _restoreButton.IsEnabled = true; }
        }

        StackPanel ColorRow(out TextBox box, out Border swatch, Action<string> onChange)
        {
            var panel = new StackPanel();
            var row = new DockPanel();
            var sw = new Border { Width = 28, Height = 22, BorderBrush = Rim, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 6, 0) };
            DockPanel.SetDock(sw, Dock.Left);
            row.Children.Add(sw);
            var tb = new TextBox();
            tb.TextChanged += (s, e) =>
            {
                var hex = NormalizeHex(tb.Text);
                if (hex == null) return;
                sw.Background = Hex(hex);
                onChange(hex);
            };
            row.Children.Add(tb);
            panel.Children.Add(row);

            var pal = new WrapPanel { Margin = new Thickness(34, 4, 0, 0) };
            foreach (var hex in Palette)
            {
                var b = new Border { Width = 20, Height = 20, Margin = new Thickness(0, 0, 4, 4), Background = Hex(hex), BorderBrush = Rim, BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = hex };
                b.MouseLeftButtonDown += (s, e) => tb.Text = hex;
                pal.Children.Add(b);
            }
            panel.Children.Add(pal);
            box = tb;
            swatch = sw;
            return panel;
        }

        TextBlock Caption(string text) => new TextBlock { Text = text, Foreground = TextDim, FontFamily = Brand.Heading, FontWeight = FontWeights.SemiBold, FontSize = 14, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 3) };

        TextBox Input(Action<string> onChange)
        {
            var tb = new TextBox();
            tb.TextChanged += (s, e) => onChange(tb.Text);
            return tb;
        }

        Button SmallButton(string text, Action onClick)
        {
            var b = new Button { Content = text.ToUpperInvariant(), Margin = new Thickness(0, 0, 6, 4) };
            b.Click += (s, e) => onClick();
            return b;
        }

        void MakePrimary(Button b)
        {
            if (TryFindResource("PrimaryButton") is Style style) b.Style = style;
        }

        // ---------------------------------------------------------------- selection & editing

        void Select(int index, bool add)
        {
            if (!add) _selected.Clear();
            if (add && _selected.Contains(index)) _selected.Remove(index); else if (!_selected.Contains(index)) _selected.Add(index);
            if (_sideTabs != null) _sideTabs.SelectedItem = _ledTab;
            ShowSelection();
            Refresh();
        }

        LedConfig Led(int index) => _plugin.LedsOf(_editProfile).FirstOrDefault(l => l.Index == index);
        LedConfig First => _selected.Count > 0 ? Led(_selected[0]) : null;

        void ShowSelection()
        {
            _loading = true;
            try
            {
                foreach (var kv in _shapes)
                {
                    bool sel = _selected.Contains(kv.Key);
                    kv.Value.StrokeThickness = sel ? 2.5 : 1;
                }

                var first = First;
                bool any = first != null;
                _ledPanel.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
                _deselect.Visibility = any ? Visibility.Visible : Visibility.Collapsed;

                if (!any)
                {
                    _title.Text = "No LED selected";
                    _hint.Text = "Click an LED on the wheel to edit it (Ctrl+click for several). LEDs the plugin controls glow in their live colour; LEDs RaceHub controls only show a faint hint.";
                    _rulesList.ItemsSource = null;
                    _ruleEditor.Visibility = Visibility.Collapsed;
                    return;
                }

                _title.Text = _selected.Count == 1 ? first.Label : $"{_selected.Count} LEDs selected";
                _hint.Text = _selected.Count == 1
                    ? $"LED {first.Index} · effects position {PositionOf(first.Index)}"
                    : "Changes to the checkbox, colour source and base colour apply to all selected LEDs. The rules shown are those of " + first.Label + ".";
                _enabledBox.IsChecked = first.Enabled;
                _srcRules.IsChecked = first.Source == LedSource.Rules;
                _srcSimHub.IsChecked = first.Source == LedSource.SimHub;
                _defaultColorBox.Text = first.DefaultColor;
                _defaultSwatch.Background = Hex(NormalizeHex(first.DefaultColor) ?? "#000000");
                RefreshRulesList(0);
                UpdateRulesVisibility();
            }
            finally { _loading = false; }
        }

        void UpdateRulesVisibility()
        {
            var first = First;
            _rulesSection.Visibility = first != null && first.Source == LedSource.Rules ? Visibility.Visible : Visibility.Collapsed;
        }

        void RefreshRulesList(int selectIndex)
        {
            var first = First;
            bool wasLoading = _loading;
            _loading = true;
            try
            {
                _rulesList.ItemsSource = first?.Rules.Select(Describe).ToList();
                if (first != null && first.Rules.Count > 0)
                    _rulesList.SelectedIndex = Math.Max(0, Math.Min(selectIndex, first.Rules.Count - 1));
            }
            finally { _loading = wasLoading; }
            ShowRule();
        }

        static string Describe(LedRule r)
        {
            string cond = r.Comparison == Comparison.IsTrue ? "is on" : r.Comparison == Comparison.IsFalse ? "is off"
                        : $"{Symbol(r.Comparison)} {r.Value.ToString(CultureInfo.InvariantCulture)}";
            string prop = r.Property.Split('.').LastOrDefault() ?? "";
            return $"{(r.Enabled ? "" : "(off) ")}{(string.IsNullOrEmpty(r.Name) ? prop : r.Name)}: {prop} {cond} → {r.Color}{(r.BlinkMs > 0 ? $" blink {r.BlinkMs}" : "")}";
        }

        static string Symbol(Comparison c) => c == Comparison.Greater ? ">" : c == Comparison.GreaterOrEqual ? ">=" : c == Comparison.Less ? "<"
                                           : c == Comparison.LessOrEqual ? "<=" : c == Comparison.Equal ? "=" : c == Comparison.NotEqual ? "≠" : c.ToString();

        LedRule CurrentRule
        {
            get
            {
                var first = First;
                int i = _rulesList.SelectedIndex;
                return first != null && i >= 0 && i < first.Rules.Count ? first.Rules[i] : null;
            }
        }

        void ShowRule()
        {
            var r = CurrentRule;
            _ruleEditor.Visibility = r == null ? Visibility.Collapsed : Visibility.Visible;
            if (r == null) return;
            bool wasLoading = _loading;
            _loading = true;
            try
            {
                _ruleName.Text = r.Name;
                _ruleProperty.Text = r.Property;
                _ruleComparison.SelectedItem = r.Comparison;
                _ruleValue.Text = r.Value.ToString(CultureInfo.InvariantCulture);
                _ruleColor.Text = r.Color;
                _ruleSwatch.Background = Hex(NormalizeHex(r.Color) ?? "#000000");
                _ruleBlink.Text = r.BlinkMs.ToString();
                _ruleIgnoreZero.IsChecked = r.IgnoreZero;
                _ruleEnabled.IsChecked = r.Enabled;
                _ruleValue.IsEnabled = r.Comparison != Comparison.IsTrue && r.Comparison != Comparison.IsFalse;
            }
            finally { _loading = wasLoading; }
        }

        void ForSelected(Action<LedConfig> change)
        {
            if (_loading) return;
            lock (_plugin.SettingsLock)
                foreach (var i in _selected) { var l = Led(i); if (l != null) change(l); }
            ScheduleSave();
        }

        void EditRule(Action<LedRule> change)
        {
            if (_loading) return;
            var r = CurrentRule;
            if (r == null) return;
            lock (_plugin.SettingsLock) change(r);
            _ruleValue.IsEnabled = r.Comparison != Comparison.IsTrue && r.Comparison != Comparison.IsFalse;
            // Refresh the description of this row only.
            int i = _rulesList.SelectedIndex;
            if (_rulesList.ItemsSource is List<string> items && i >= 0 && i < items.Count)
            {
                items[i] = Describe(r);
                _loading = true;
                try { _rulesList.Items.Refresh(); _rulesList.SelectedIndex = i; } finally { _loading = false; }
            }
            ScheduleSave();
        }

        void AddRule()
        {
            var first = First;
            if (first == null) return;
            lock (_plugin.SettingsLock)
                first.Rules.Add(new LedRule { Name = "New rule", Property = "DataCorePlugin.GameData.PitLimiterOn", Comparison = Comparison.IsTrue, Color = "#FF0000" });
            RefreshRulesList(first.Rules.Count - 1);
            ScheduleSave();
        }

        void RemoveRule()
        {
            var first = First;
            int i = _rulesList.SelectedIndex;
            if (first == null || i < 0 || i >= first.Rules.Count) return;
            lock (_plugin.SettingsLock) first.Rules.RemoveAt(i);
            RefreshRulesList(i);
            ScheduleSave();
        }

        void MoveRule(int delta)
        {
            var first = First;
            int i = _rulesList.SelectedIndex, j = i + delta;
            if (first == null || i < 0 || j < 0 || j >= first.Rules.Count) return;
            lock (_plugin.SettingsLock)
            {
                var r = first.Rules[i];
                first.Rules.RemoveAt(i);
                first.Rules.Insert(j, r);
            }
            RefreshRulesList(j);
            ScheduleSave();
        }

        void CopyRulesToSelection()
        {
            var first = First;
            if (first == null || _selected.Count < 2) return;
            var json = Newtonsoft.Json.JsonConvert.SerializeObject(first.Rules);
            lock (_plugin.SettingsLock)
                foreach (var i in _selected.Skip(1))
                {
                    var l = Led(i);
                    if (l == null) continue;
                    l.Rules = Newtonsoft.Json.JsonConvert.DeserializeObject<List<LedRule>>(json);
                    l.DefaultColor = first.DefaultColor;
                    l.Source = first.Source;
                }
            ScheduleSave();
        }

        void ScheduleSave()
        {
            if (_saveTimer == null) return;
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        // ---------------------------------------------------------------- live refresh

        void Refresh()
        {
            foreach (var kv in _shapes)
            {
                var led = Led(kv.Key);
                var c = _plugin.GetPreview(kv.Key);
                bool controlled = led != null && led.Enabled;
                bool selected = _selected.Contains(kv.Key);
                var col = Color.FromRgb(c.R, c.G, c.B);
                if (_drawn.TryGetValue(kv.Key, out var last) && last.Color == col && last.Controlled == controlled && last.Selected == selected) continue;
                _drawn[kv.Key] = (col, controlled, selected);

                bool off = c.R < 6 && c.G < 6 && c.B < 6;
                bool lit = !off && controlled;
                var shape = kv.Value;
                if (lit)
                {
                    // Plugin controls it and it is on: full colour with a soft glow, like a lit LED.
                    shape.Fill = new SolidColorBrush(col);
                    shape.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = col, ShadowDepth = 0, BlurRadius = 12, Opacity = 0.85 };
                }
                else if (!off)
                {
                    // RaceHub controls it: only a faint tint of the plugin's colour.
                    shape.Fill = new SolidColorBrush(Color.FromRgb((byte)(0x23 + c.R / 5), (byte)(0x23 + c.G / 5), (byte)(0x23 + c.B / 5)));
                    shape.Effect = null;
                }
                else
                {
                    shape.Fill = LedOff;
                    shape.Effect = null;
                }
                shape.Stroke = selected ? SelectBrush : lit ? new SolidColorBrush(col) : LedOffStroke;
                if (_badgeText.TryGetValue(kv.Key, out var label))
                    label.Foreground = lit ? Hex("#111111") : Hex("#9A9A9A");
            }

            var s = _plugin.Settings;
            bool connected = _plugin.ConnectionStatus.StartsWith("Connected");
            _statusDot.Fill = !s.Enabled ? LedOffStroke : !connected ? Brand.Red : _plugin.GameRunning || _plugin.Idle ? Brand.Green : Brand.Orange;
            _status.Text = $"{(s.Enabled ? "Sending" : "Not sending")} · {(_plugin.GameRunning ? "game running" : _plugin.Idle ? "no game: idle animation" : "no game")} · wheel: {_plugin.ConnectionStatus}" +
                           (_plugin.Engine == null ? " · SimHub LED effects unavailable" : "");

            if (_plugin.CurrentGame != _shownGame) FillProfileBox();

            if (_sideTabs.SelectedItem == _flagsTab)
            {
                string active = _plugin.ActiveFlag;
                _flagState.Text = !_plugin.Settings.FlagOverride ? "Flag override is off."
                                : active != null ? "Flag out now: " + active : "No flag out.";
                foreach (var (flag, state) in _flagRows)
                    state.Foreground = flag.Name == active ? Hex(NormalizeHex(flag.Color) ?? "#FFFFFF") : LedOffStroke;
            }

            var r = CurrentRule;
            _liveValue.Text = r == null ? "" : "Live value: " + (_plugin.GetLiveValue(r.Property) is string v && v.Length > 0 ? v : "(start a game to see it)");
        }

        // ---------------------------------------------------------------- helpers

        static string NormalizeHex(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var t = text.Trim().TrimStart('#');
            if (t.Length != 6 || !int.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _)) return null;
            return "#" + t.ToUpperInvariant();
        }

        static SolidColorBrush Hex(string hex)
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}
