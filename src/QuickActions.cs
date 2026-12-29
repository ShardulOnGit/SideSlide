using System;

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
            new QuickAction(ShowDesktop, "Show desktop", "\uE7F4")
        };

        public static QuickAction[] All { get { return _all; } }

        public static QuickAction Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            string k = key.Trim();
            for (int i = 0; i < _all.Length; i++)
            {
                if (string.Equals(_all[i].Key, k, StringComparison.OrdinalIgnoreCase)) return _all[i];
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
    }
}
