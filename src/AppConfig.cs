using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace SideSlide
{
    /// <summary>Settings stored in %LOCALAPPDATA%\SideSlide\settings.ini (key=value).</summary>
    internal sealed class AppConfig
    {
        public bool Enabled = true;
        public bool SwapSides = false;
        public bool PinCursor = true;
        public bool InvertDirection = false;
        public bool TipShown = false;
        public double Sensitivity = 1.0;
        public double EdgeWidth = 0.12;
        public double ActivationDistance = 0.03;
        public bool AdaptiveFine = true;
        public bool MuteAtZero = true;
        public bool OsdAtTop = false;
        public int OsdDurationMs = 1300;

        public static AppConfig Load()
        {
            AppConfig c = new AppConfig();
            bool exists = false;
            try
            {
                string file = AppPaths.SettingsFile;
                if (File.Exists(file))
                {
                    exists = true;
                    string[] lines = File.ReadAllLines(file, Encoding.UTF8);
                    foreach (string raw in lines)
                    {
                        string line = raw == null ? "" : raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                        string val = line.Substring(eq + 1).Trim();
                        switch (key)
                        {
                            case "enabled": c.Enabled = ParseBool(val, c.Enabled); break;
                            case "swap_sides": c.SwapSides = ParseBool(val, c.SwapSides); break;
                            case "pin_cursor": c.PinCursor = ParseBool(val, c.PinCursor); break;
                            case "invert_direction": c.InvertDirection = ParseBool(val, c.InvertDirection); break;
                            case "tip_shown": c.TipShown = ParseBool(val, c.TipShown); break;
                            case "sensitivity": c.Sensitivity = Clamp(ParseDouble(val, c.Sensitivity), 0.2, 3.0); break;
                            case "edge_width": c.EdgeWidth = Clamp(ParseDouble(val, c.EdgeWidth), 0.05, 0.25); break;
                            case "activation_distance": c.ActivationDistance = Clamp(ParseDouble(val, c.ActivationDistance), 0.01, 0.08); break;
                            case "adaptive_fine": c.AdaptiveFine = ParseBool(val, c.AdaptiveFine); break;
                            case "mute_at_zero": c.MuteAtZero = ParseBool(val, c.MuteAtZero); break;
                            case "osd_position": c.OsdAtTop = ParseOsdPosition(val, c.OsdAtTop); break;
                            case "osd_duration_ms": c.OsdDurationMs = ClampInt(ParseInt(val, c.OsdDurationMs), 400, 5000); break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Config load failed, using defaults: " + ex.Message);
            }

            if (!exists)
            {
                try
                {
                    Directory.CreateDirectory(AppPaths.DataDir);
                    c.Save();
                }
                catch
                {
                }
            }
            return c;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(AppPaths.DataDir);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# SideSlide settings. Use the tray menu, or edit and choose 'Reload settings file'.");
                sb.AppendLine("# Left edge controls brightness, right edge controls volume by default.");
                sb.AppendLine("enabled=" + BoolText(Enabled));
                sb.AppendLine("swap_sides=" + BoolText(SwapSides));
                sb.AppendLine("pin_cursor=" + BoolText(PinCursor));
                sb.AppendLine("invert_direction=" + BoolText(InvertDirection));
                sb.AppendLine("sensitivity=" + Sensitivity.ToString("0.###", CultureInfo.InvariantCulture));
                sb.AppendLine("edge_width=" + EdgeWidth.ToString("0.###", CultureInfo.InvariantCulture));
                sb.AppendLine("activation_distance=" + ActivationDistance.ToString("0.###", CultureInfo.InvariantCulture));
                sb.AppendLine("adaptive_fine=" + BoolText(AdaptiveFine));
                sb.AppendLine("mute_at_zero=" + BoolText(MuteAtZero));
                sb.AppendLine("osd_position=" + (OsdAtTop ? "top" : "bottom"));
                sb.AppendLine("osd_duration_ms=" + OsdDurationMs);
                sb.AppendLine("tip_shown=" + BoolText(TipShown));
                File.WriteAllText(AppPaths.SettingsFile, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Log.Warn("Config save failed: " + ex.Message);
            }
        }

        public void CopyFrom(AppConfig other)
        {
            if (other == null) return;
            Enabled = other.Enabled;
            SwapSides = other.SwapSides;
            PinCursor = other.PinCursor;
            InvertDirection = other.InvertDirection;
            TipShown = other.TipShown;
            Sensitivity = other.Sensitivity;
            EdgeWidth = other.EdgeWidth;
            ActivationDistance = other.ActivationDistance;
            AdaptiveFine = other.AdaptiveFine;
            MuteAtZero = other.MuteAtZero;
            OsdAtTop = other.OsdAtTop;
            OsdDurationMs = other.OsdDurationMs;
        }

        private static bool ParseBool(string s, bool fallback)
        {
            if (string.Equals(s, "true", StringComparison.OrdinalIgnoreCase) || s == "1" || string.Equals(s, "yes", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(s, "false", StringComparison.OrdinalIgnoreCase) || s == "0" || string.Equals(s, "no", StringComparison.OrdinalIgnoreCase)) return false;
            return fallback;
        }

        private static double ParseDouble(string s, double fallback)
        {
            double v;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        private static double Clamp(double v, double min, double max)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return min;
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static int ParseInt(string s, int fallback)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        private static int ClampInt(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static bool ParseOsdPosition(string s, bool fallback)
        {
            if (string.Equals(s, "top", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(s, "bottom", StringComparison.OrdinalIgnoreCase)) return false;
            return fallback;
        }

        private static string BoolText(bool b) { return b ? "true" : "false"; }
    }
}
