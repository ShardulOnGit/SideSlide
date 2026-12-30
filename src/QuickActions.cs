using System;
using System.Collections.Generic;

namespace SideSlide
{
    /// <summary>One selectable entry of the top-strip action picker.</summary>
    internal sealed class QuickAction
    {
        public readonly string Key;
        public readonly string Label;
        public readonly string Glyph; // Segoe Fluent Icons / Segoe MDL2 Assets code point

        public QuickAction(string key, string label, string glyph)
        {
            Key = key;
            Label = label;
            Glyph = glyph;
        }

        public override string ToString()
        {
            return Label;
        }
    }

    /// <summary>
    /// Catalogue of actions offered by the top-strip picker, and their execution.
    /// Nothing here runs until the user commits a slot, so the catalogue itself costs nothing
    /// while idle. Execution is serialized so overlapping key chords can never interleave.
    /// </summary>
    internal static class QuickActions
    {
        public const string None = "none";
        public const string MicMute = "mic_mute";
        public const string SpeakerMute = "speaker_mute";
        public const string Screenshot = "screenshot";
        public const string Copy = "copy";
        public const string Paste = "paste";
        public const string Cut = "cut";
        public const string Undo = "undo";
        public const string Redo = "redo";
        public const string SelectAll = "select_all";
        public const string PlayPause = "play_pause";
        public const string NextTrack = "next_track";
        public const string PrevTrack = "prev_track";
        public const string ClipboardHistory = "clipboard_history";
        public const string Emoji = "emoji";
        public const string LockPc = "lock_pc";
        public const string ShowDesktop = "show_desktop";
        public const string MinimizeAll = "minimize_all";
        public const string RestoreWindows = "restore_windows";
        public const string SwitchWindow = "switch_window";
        public const string TaskView = "task_view";
        public const string Notifications = "notifications";
        public const string RecordScreen = "record_screen";
        public const string CustomPrefix = "custom:";

        // Virtual key codes.
        private const byte VkShift = 0x10;
        private const byte VkControl = 0x11;
        private const byte VkLWin = 0x5B;
        private const byte VkA = 0x41;
        private const byte VkC = 0x43;
        private const byte VkD = 0x44;
        private const byte VkS = 0x53;
        private const byte VkV = 0x56;
        private const byte VkX = 0x58;
        private const byte VkY = 0x59;
        private const byte VkZ = 0x5A;
        private const byte VkOemPeriod = 0xBE;
        private const byte VkM = 0x4D;
        private const byte VkTab = 0x09;
        private const byte VkMenu = 0x12; // Alt modifier
        private const byte VkR = 0x52;
        private const byte VkMediaNextTrack = 0xB0;
        private const byte VkMediaPrevTrack = 0xB1;
        private const byte VkMediaPlayPause = 0xB3;

        private static readonly object _execGate = new object();

        private static readonly QuickAction[] _all = new QuickAction[]
        {
            new QuickAction(None, "None", "\uE738"),
            new QuickAction(MicMute, "Mute mic", "\uE720"),
            new QuickAction(Screenshot, "Screenshot", "\uE722"),
            new QuickAction(Copy, "Copy", "\uE8C8"),
            new QuickAction(Paste, "Paste", "\uE77F"),
            new QuickAction(Cut, "Cut", "\uE8C6"),
            new QuickAction(Undo, "Undo", "\uE7A7"),
            new QuickAction(Redo, "Redo", "\uE7A6"),
            new QuickAction(SelectAll, "Select all", "\uE8B3"),
            new QuickAction(PlayPause, "Play/Pause", "\uE768"),
            new QuickAction(NextTrack, "Next track", "\uE893"),
            new QuickAction(PrevTrack, "Previous track", "\uE892"),
            new QuickAction(SpeakerMute, "Mute speakers", "\uE74F"),
            new QuickAction(ClipboardHistory, "Clipboard", "\uE81C"),
            new QuickAction(Emoji, "Emoji", "\uE76E"),
            new QuickAction(LockPc, "Lock PC", "\uE72E"),
            new QuickAction(ShowDesktop, "Show desktop", "\uE7F4"),
            new QuickAction(MinimizeAll, "Minimize all", "\uE92E"),
            new QuickAction(RestoreWindows, "Restore windows", "\uE73B"),
            new QuickAction(SwitchWindow, "Switch window", "\uE8A5"),
            new QuickAction(TaskView, "Task view", "\uE7C4"),
            new QuickAction(Notifications, "Notifications", "\uE7E7"),
            new QuickAction(RecordScreen, "Record screen", "\uE7B8")
        };

        public static QuickAction[] All { get { return _all; } }

        public static QuickAction Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            string k = key.Trim();

            // Check built-in actions first
            for (int i = 0; i < _all.Length; i++)
            {
                if (string.Equals(_all[i].Key, k, StringComparison.OrdinalIgnoreCase)) return _all[i];
            }

            // Handle custom actions (custom:Ctrl+Alt+S)
            if (k.StartsWith(CustomPrefix, StringComparison.OrdinalIgnoreCase))
            {
                string display = k.Substring(CustomPrefix.Length);
                return new QuickAction(k, "Custom: " + display, "\uE773"); // Keyboard glyph
            }

            return null;
        }

        /// <summary>Returns the canonical key for a config value, or fallback when unknown.</summary>
        public static string Normalize(string key, string fallback)
        {
            QuickAction a = Find(key);
            if (a != null) return a.Key;
            return fallback ?? None;
        }

        public static string Label(string key)
        {
            QuickAction a = Find(key);
            return a != null ? a.Label : (key ?? "");
        }

        public static string Glyph(string key)
        {
            QuickAction a = Find(key);
            return a != null ? a.Glyph : "";
        }

        /// <summary>
        /// Runs an action and returns a short toast message for the OSD, or null when the
        /// action is silent. Never throws.
        /// </summary>
        public static string Execute(string key, VolumeController volume)
        {
            QuickAction action = Find(key);
            if (action == null || action.Key == None) return null;

            lock (_execGate)
            {
                try
                {
                    switch (action.Key)
                    {
                        case MicMute:
                        {
                            bool muted;
                            if (MicrophoneController.Toggle(out muted))
                                return muted ? "Microphone muted" : "Microphone on";
                            return "Microphone unavailable";
                        }
                        case SpeakerMute:
                        {
                            if (volume == null) return "Volume unavailable";
                            volume.Refresh();
                            bool want = !volume.Muted;
                            if (volume.SetMuted(want)) return want ? "Speakers muted" : "Speakers on";
                            return "Volume unavailable";
                        }
                        case Screenshot:
                            NativeMethods.SendKeyCombo(VkLWin, VkShift, VkS); // Win+Shift+S
                            return null;
                        case Copy:
                            NativeMethods.SendKeyCombo(VkControl, VkC);
                            return null;
                        case Paste:
                            NativeMethods.SendKeyCombo(VkControl, VkV);
                            return null;
                        case Cut:
                            NativeMethods.SendKeyCombo(VkControl, VkX);
                            return null;
                        case Undo:
                            NativeMethods.SendKeyCombo(VkControl, VkZ);
                            return null;
                        case Redo:
                            NativeMethods.SendKeyCombo(VkControl, VkY);
                            return null;
                        case SelectAll:
                            NativeMethods.SendKeyCombo(VkControl, VkA);
                            return null;
                        case PlayPause:
                            NativeMethods.SendKeyCombo(VkMediaPlayPause);
                            return null;
                        case NextTrack:
                            NativeMethods.SendKeyCombo(VkMediaNextTrack);
                            return null;
                        case PrevTrack:
                            NativeMethods.SendKeyCombo(VkMediaPrevTrack);
                            return null;
                        case ClipboardHistory:
                            NativeMethods.SendKeyCombo(VkLWin, VkV);
                            return null;
                        case Emoji:
                            NativeMethods.SendKeyCombo(VkLWin, VkOemPeriod);
                            return null;
                        case LockPc:
                            if (!NativeMethods.LockWorkStation())
                                Log.Warn("QuickActions: LockWorkStation failed");
                            return null;
                        case ShowDesktop:
                            NativeMethods.SendKeyCombo(VkLWin, VkD);
                            return null;
                        case MinimizeAll:
                            NativeMethods.SendKeyCombo(VkLWin, VkM);
                            return null;
                        case RestoreWindows:
                            NativeMethods.SendKeyCombo(VkLWin, VkShift, VkM);
                            return null;
                        case SwitchWindow:
                            NativeMethods.SendKeyCombo(VkMenu, VkTab); // Alt+Tab
                            return null;
                        case TaskView:
                            NativeMethods.SendKeyCombo(VkLWin, VkTab);
                            return null;
                        case Notifications:
                            NativeMethods.SendKeyCombo(VkLWin, VkA);
                            return null;
                        case RecordScreen:
                            NativeMethods.SendKeyCombo(VkLWin, VkMenu, VkR); // Win+Alt+R
                            return null;
                        default:
                            if (action.Key.StartsWith(CustomPrefix, StringComparison.OrdinalIgnoreCase))
                            {
                                string keys = action.Key.Substring(CustomPrefix.Length);
                                ExecuteCustomKeys(keys);
                                return null;
                            }
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Log.Warn("QuickActions.Execute(" + action.Key + "): " + ex.Message);
                    return "Action failed";
                }
            }
            return null;
        }

        /// <summary>
        /// Parses a custom key string like "Ctrl+C" or "Win+Shift+S" and executes it.
        /// Format: comma-separated chords, each chord is modifier+key (e.g., "Ctrl+C,Win+S")
        /// For simplicity, we support single chord: Mod1+Mod2+Key
        /// </summary>
        private static void ExecuteCustomKeys(string keyString)
        {
            if (string.IsNullOrWhiteSpace(keyString)) return;

            try
            {
                // Parse format: "Ctrl+Alt+S" or "Win+C" etc.
                string[] parts = keyString.Split('+');
                List<byte> modifiers = new List<byte>();
                byte key = 0;

                foreach (string part in parts)
                {
                    string p = part.Trim().ToLowerInvariant();
                    switch (p)
                    {
                        case "ctrl":
                        case "control":
                            modifiers.Add(VkControl);
                            break;
                        case "alt":
                            modifiers.Add(VkMenu);
                            break;
                        case "shift":
                            modifiers.Add(VkShift);
                            break;
                        case "win":
                        case "lwin":
                        case "rwin":
                            modifiers.Add(VkLWin);
                            break;
                        default:
                            key = KeyStringToVk(p);
                            break;
                    }
                }

                if (key != 0)
                {
                    byte[] allKeys = new byte[modifiers.Count + 1];
                    for (int i = 0; i < modifiers.Count; i++) allKeys[i] = modifiers[i];
                    allKeys[modifiers.Count] = key;
                    NativeMethods.SendKeyCombo(allKeys);
                }
            }
            catch (Exception ex)
            {
                Log.Warn("ExecuteCustomKeys(" + keyString + "): " + ex.Message);
            }
        }

        /// <summary>Creates a custom action key from a human-readable string like "Ctrl+Alt+S".</summary>
        public static string MakeCustomKey(string keyString)
        {
            return CustomPrefix + keyString.Trim();
        }

        private static byte KeyStringToVk(string key)
        {
            // Single character keys
            if (key.Length == 1)
            {
                char c = char.ToUpperInvariant(key[0]);
                if (c >= 'A' && c <= 'Z') return (byte)c;
                if (c >= '0' && c <= '9') return (byte)c;
            }

            // Named keys
            switch (key.ToLowerInvariant())
            {
                case "tab": return VkTab;
                case "space": return 0x20;
                case "enter": return 0x0D;
                case "esc": case "escape": return 0x1B;
                case "left": return 0x25;
                case "up": return 0x26;
                case "right": return 0x27;
                case "down": return 0x28;
                case "f1": return 0x70;
                case "f2": return 0x71;
                case "f3": return 0x72;
                case "f4": return 0x73;
                case "f5": return 0x74;
                case "f6": return 0x75;
                case "f7": return 0x76;
                case "f8": return 0x77;
                case "f9": return 0x78;
                case "f10": return 0x79;
                case "f11": return 0x7A;
                case "f12": return 0x7B;
                case "delete": return 0x2E;
                case "backspace": return 0x08;
                case "insert": return 0x2D;
                case "home": return 0x24;
                case "end": return 0x23;
                case "pageup": return 0x21;
                case "pagedown": return 0x22;
                default: return 0;
            }
        }
    }
}
