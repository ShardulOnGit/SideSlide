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
        public double EdgeWidth = 0.10;
        public double ActivationDistance = 0.02;
        public double GestureZoneSize = 1.0;  // 0.5 to 2.0, scales both edge width and activation distance
        public bool AdaptiveFine = true;
        public bool MuteAtZero = true;
        public bool OsdAtTop = false;
        public int OsdDurationMs = 1300;
        // Top-strip action picker. Enabled by default with five useful actions.
        public bool TopActionsEnabled = true;
        public string TopAction1 = QuickActions.MicMute;
        public string TopAction2 = QuickActions.Screenshot;
        public string TopAction3 = QuickActions.Copy;
        public string TopAction4 = QuickActions.Paste;
        public string TopAction5 = QuickActions.SelectAll;
        public bool ShowGestureOverlay = false;  // Visual touchpad zone overlay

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
                            case "gesture_zone_size": c.GestureZoneSize = Clamp(ParseDouble(val, c.GestureZoneSize), 0.5, 2.0); break;
                            case "adaptive_fine": c.AdaptiveFine = ParseBool(val, c.AdaptiveFine); break;
                            case "mute_at_zero": c.MuteAtZero = ParseBool(val, c.MuteAtZero); break;
                            case "osd_position": c.OsdAtTop = ParseOsdPosition(val, c.OsdAtTop); break;
                            case "osd_duration_ms": c.OsdDurationMs = ClampInt(ParseInt(val, c.OsdDurationMs), 400, 5000); break;
                            case "top_actions_enabled": c.TopActionsEnabled = ParseBool(val, c.TopActionsEnabled); break;
                            case "top_action_1": c.TopAction1 = QuickActions.Normalize(val, c.TopAction1); break;
                            case "top_action_2": c.TopAction2 = QuickActions.Normalize(val, c.TopAction2); break;
                            case "top_action_3": c.TopAction3 = QuickActions.Normalize(val, c.TopAction3); break;
                            case "top_action_4": c.TopAction4 = QuickActions.Normalize(val, c.TopAction4); break;
                            case "top_action_5": c.TopAction5 = QuickActions.Normalize(val, c.TopAction5); break;
                            case "show_gesture_overlay": c.ShowGestureOverlay = ParseBool(val, c.ShowGestureOverlay); break;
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
                sb.AppendLine("gesture_zone_size=" + GestureZoneSize.ToString("0.###", CultureInfo.InvariantCulture));
                sb.AppendLine("adaptive_fine=" + BoolText(AdaptiveFine));
                sb.AppendLine("mute_at_zero=" + BoolText(MuteAtZero));
                sb.AppendLine("osd_position=" + (OsdAtTop ? "top" : "bottom"));
                sb.AppendLine("osd_duration_ms=" + OsdDurationMs);
                sb.AppendLine("top_actions_enabled=" + BoolText(TopActionsEnabled));
                sb.AppendLine("top_action_1=" + TopAction1);
                sb.AppendLine("top_action_2=" + TopAction2);
                sb.AppendLine("top_action_3=" + TopAction3);
                sb.AppendLine("top_action_4=" + TopAction4);
                sb.AppendLine("top_action_5=" + TopAction5);
                sb.AppendLine("show_gesture_overlay=" + BoolText(ShowGestureOverlay));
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
            GestureZoneSize = other.GestureZoneSize;
            AdaptiveFine = other.AdaptiveFine;
            MuteAtZero = other.MuteAtZero;
            OsdAtTop = other.OsdAtTop;
            OsdDurationMs = other.OsdDurationMs;
            TopActionsEnabled = other.TopActionsEnabled;
            TopAction1 = other.TopAction1;
            TopAction2 = other.TopAction2;
            TopAction3 = other.TopAction3;
            TopAction4 = other.TopAction4;
            TopAction5 = other.TopAction5;
            ShowGestureOverlay = other.ShowGestureOverlay;
        }

        /// <summary>Edge width used by the gesture engine and overlay, scaled by GestureZoneSize.</summary>
        public double EffectiveEdgeWidth
        {
            get { return Clamp(EdgeWidth * GestureZoneSize, 0.025, 0.5); }
        }

        /// <summary>Start distance used by the gesture engine, scaled by GestureZoneSize.</summary>
        public double EffectiveActivationDistance
        {
            get { return Clamp(ActivationDistance * GestureZoneSize, 0.005, 0.16); }
        }

        /// <summary>Action key configured for a picker slot (0..4), or "none".</summary>
        public string TopActionAt(int index)
        {
            switch (index)
            {
                case 0: return TopAction1;
                case 1: return TopAction2;
                case 2: return TopAction3;
                case 3: return TopAction4;
                case 4: return TopAction5;
                default: return QuickActions.None;
            }
        }

        /// <summary>Sets a picker slot to a known action key (unknown keys become "none").</summary>
        public void SetTopAction(int index, string key)
        {
            key = QuickActions.Normalize(key, QuickActions.None);
            switch (index)
            {
                case 0: TopAction1 = key; break;
                case 1: TopAction2 = key; break;
                case 2: TopAction3 = key; break;
                case 3: TopAction4 = key; break;
                case 4: TopAction5 = key; break;
            }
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
