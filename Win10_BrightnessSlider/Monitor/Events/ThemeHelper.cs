using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Windows.Forms;

namespace Win10_BrightnessSlider.Monitor.Events
{

    public static class ThemeHelper
    {
        // static ThemeChangeEvents() {
        //    SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
        //}

        //private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e) {
        //    if (e.Category == UserPreferenceCategory.General)
        //        setTheme();
        //}

        /// <summary>
        /// NOTICE - please use **TaskbarUtil.isTaskbarColor_Light()**
        /// <para></para>
        /// may throw "RegKey Not Found Exception", when debugging if not found..  !!! app crashes without error  on customer pc.
        /// </summary>
        /// <returns></returns>
        public static bool ThemeIsLight_viaRegedit()
        {
            RegistryKey registry =
                Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false);
            return (int)registry.GetValue("SystemUsesLightTheme") == 1;
        }

        public static void setTheme()
        {
            var br = ThemeIsLight_viaRegedit() ? Brushes.White : Brushes.Black;
            MessageBox.Show(br.ToString());
        }

        /// <summary>
        /// Reads the Windows 11 Fluent accent color (AccentLight2 for dark mode, AccentDark1 for light mode)
        /// from the registry, falling back to DWM AccentColor or default Win11 blue.
        /// </summary>
        public static Color GetWindowsAccentColor(bool isLightTaskbar)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", false))
                {
                    if (key?.GetValue("AccentPalette") is byte[] palette && palette.Length >= 20)
                    {
                        // Index 1 (bytes 4..7) = AccentLight2 (dark mode); Index 4 (bytes 16..19) = AccentDark1 (light mode)
                        int offset = isLightTaskbar ? 16 : 4;
                        return Color.FromArgb(255, palette[offset], palette[offset + 1], palette[offset + 2]);
                    }
                }
            }
            catch { }

            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM", false))
                {
                    if (key?.GetValue("AccentColor") is int abgr)
                    {
                        int r = abgr & 0xFF;
                        int g = (abgr >> 8) & 0xFF;
                        int b = (abgr >> 16) & 0xFF;
                        return Color.FromArgb(255, r, g, b);
                    }
                }
            }
            catch { }

            return isLightTaskbar
                ? Color.FromArgb(0, 103, 192)
                : Color.FromArgb(76, 194, 255);
        }
    }



}
