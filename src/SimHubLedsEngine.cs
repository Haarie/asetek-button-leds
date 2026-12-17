using System;
using System.Drawing;
using System.Reflection;
using SimHub.Plugins.DataPlugins.RGBDriver;
using SimHub.Plugins.DataPlugins.RGBDriver.Settings;

namespace AsetekButtonLeds
{
    /// <summary>
    /// Wraps SimHub's own LED effects engine (RGBLedsDriver, the same one SimHub uses for its LED devices).
    /// It brings SimHub's LED editor (profiles, effects, conditions, preview) and computes one colour per
    /// LED position; the plugin sends those colours to the wheel.
    ///
    /// This uses SimHub internals that are public but not documented for plugins, so a SimHub update may
    /// change them. Creation is wrapped by the caller: if it fails, the plugin falls back to its own rules.
    /// </summary>
    public sealed class SimHubLedsEngine : IDisposable
    {
        readonly RGBLedsDriver _driver;

        public SimHubLedsEngine(string settingsPath, int ledCount, Func<bool> isEnabled, Action<string> log)
        {
            // Same arguments as SimHub's own RGBDriverTestPlugin: free colours, multi-colour, brightness allowed.
            _driver = new RGBLedsDriver(settingsPath, false, null, false, false);

            // The LED count setter is internal; SimHub's device modules set it right after creating the driver.
            try
            {
                var prop = typeof(LedsSettings).GetProperty("ForcedLedCount", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                prop.GetSetMethod(true).Invoke(_driver.Settings, new object[] { ledCount });
            }
            catch (Exception ex)
            {
                log("Could not set the LED count of the SimHub LED editor (it will size itself from the effects): " + ex.Message);
            }

            _driver.SetEnabledCallback(isEnabled);
        }

        /// <summary>SimHub's LED editor UI.</summary>
        public System.Windows.Controls.Control SettingsControl => _driver.SettingsControl;

        /// <summary>Current colour per LED position (index 0 = position 1). May be shorter than the LED count.</summary>
        public Color[] GetColors() => _driver.GetResult(null);

        public void Save() => _driver.SaveSettings();

        public void Dispose() => _driver.Dispose();
    }
}
