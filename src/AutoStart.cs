using System;
using Microsoft.Win32;

namespace SideSlide
{
    /// <summary>Per-user auto-start via HKCU\...\Run (no admin rights, no UAC prompt).</summary>
    internal static class AutoStart
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "SideSlide";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object value = key.GetValue(ValueName);
                    string s = value as string;
                    return s != null && s.IndexOf("SideSlide.exe", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Keeps the registered auto-start command pointing at the current exe location
        /// (e.g. if the app folder was moved) without touching anything else.
        /// </summary>
        public static void EnsurePath(string exePath)
        {
            try
            {
                string expected = "\"" + exePath + "\" --background";
                string current = null;
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key != null)
                    {
                        object value = key.GetValue(ValueName);
                        current = value as string;
                    }
                }
                if (!string.Equals(current, expected, StringComparison.Ordinal))
                {
                    SetEnabled(true, exePath);
                    Log.Info("AutoStart path refreshed to current exe location");
                }
            }
            catch (Exception ex)
            {
                Log.Warn("AutoStart.EnsurePath failed: " + ex.Message);
            }
        }

        public static bool SetEnabled(bool enable, string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (key == null) return false;
                    if (enable)
                    {
                        string value = "\"" + exePath + "\" --background";
                        key.SetValue(ValueName, value, RegistryValueKind.String);
                        Log.Info("AutoStart enabled: " + value);
                    }
                    else
                    {
                        key.DeleteValue(ValueName, false);
                        Log.Info("AutoStart disabled");
                    }
                    return true;
                }
            }
            catch (Exception ex)
            {
                Log.Error("AutoStart update failed", ex);
                return false;
            }
        }
    }
}
