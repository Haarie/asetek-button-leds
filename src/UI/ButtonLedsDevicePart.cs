using System;
using System.Collections.Generic;
using System.Linq;
using GameReaderCommon;
using Newtonsoft.Json.Linq;
using SimHub.Plugins;
using SimHub.Plugins.Devices;

namespace AsetekButtonLeds.UI
{
    /// <summary>
    /// An extra part for SimHub's own "Asetek RaceHub LEDs and display" device. SimHub builds that device's
    /// tabs (LCD, LEDs, Controls) from its parts, so adding this part gives it "Button LEDs" and
    /// "Button LED effects" tabs. The part does no work itself: the plugin drives the LEDs and keeps its own
    /// settings, so this part reports "connected", saves nothing into SimHub's device file and ignores updates.
    ///
    /// Uses SimHub internals (public, but not documented for plugins). Everything is wrapped so a SimHub
    /// change can at worst make the tabs disappear; the plugin page in the left menu keeps working.
    /// </summary>
    public class ButtonLedsDevicePart : CompositableDeviceInstance
    {
        public const string Code = "AsetekButtonLeds";
        readonly AsetekButtonLedsPlugin _plugin;

        public ButtonLedsDevicePart(AsetekButtonLedsPlugin plugin) { _plugin = plugin; }

        public override string CompositeLabel => "Button LEDs";
        public override string CompositeCode => Code;

        public override void LoadDefaultSettings() { }
        public override DeviceState GetDeviceState() => DeviceState.Connected;
        public override JToken GetSettings(bool forTemplate, bool forDefaultSettings) => null;   // nothing in SimHub's device file
        public override void SetSettings(JToken settings, bool isDefault) { }
        public override void DataUpdate(PluginManager pluginManager, ref GameData data) { }
        public override void End() { }
        public override IEnumerable<DynamicButtonAction> GetDynamicButtonActions() { yield break; }

        public override IEnumerable<DeviceSettingControl> GetSettingsControls()
        {
            // Never throw here: SimHub builds all of the device's tabs in one go, so an exception would
            // leave the whole device page empty (LCD, LEDs and Controls included).
            var result = new List<DeviceSettingControl>();
            try { result.Add(new DeviceSettingControl(new WheelPage(_plugin), 900, "Button LEDs", DeviceSettingControlKind.None, true)); }
            catch (Exception ex) { _plugin.Log("Button LEDs tab failed: " + ex); }
            try
            {
                var effects = _plugin.CreateEffectsPage();
                if (effects != null)
                    result.Add(new DeviceSettingControl(effects, 901, "Button LED effects", DeviceSettingControlKind.None, true));
            }
            catch (Exception ex) { _plugin.Log("Button LED effects tab failed: " + ex); }
            return result;
        }

        /// <summary>
        /// Adds this part to every Asetek RaceHub device in SimHub that doesn't have it yet.
        /// Returns how many devices got the part. Safe to call repeatedly.
        /// </summary>
        public static int AttachToAsetekDevices(AsetekButtonLedsPlugin plugin, PluginManager pluginManager, Action<string> log)
        {
            var devicesPlugin = pluginManager.GetPlugin<DevicesPlugin>();
            if (devicesPlugin == null) return 0;

            int added = 0;
            foreach (var device in devicesPlugin.GetDevices<AsetekCompositeDeviceInstance>().ToList())
            {
                var parts = device.Devices;
                if (parts == null || parts.Any(p => p is ButtonLedsDevicePart)) continue;

                var part = new ButtonLedsDevicePart(plugin);
                part.SetRootInstance(device);
                // Swap in a new list instead of changing the existing one: SimHub's device thread may be
                // walking the old list right now. The first part stays first (SimHub treats it as the primary one).
                device.Devices = new List<CompositableDeviceInstance>(parts) { part };
                added++;
                log($"Added 'Button LEDs' tabs to SimHub device '{device.MainDisplayName}'");
            }
            return added;
        }
    }
}
