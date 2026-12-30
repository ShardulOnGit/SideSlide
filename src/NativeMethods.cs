using System;
using System.Runtime.InteropServices;

namespace SideSlide
{
    internal static class NativeMethods
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SIZE
        {
            public int cx;
            public int cy;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        internal struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetCursorPos(out POINT point);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetCursorPos(int x, int y);

        // Confines the pointer to a rectangle. While a slider is active this pins the cursor
        // without synthesizing mouse movement on every touch frame (SetCursorPos per frame made
        // the pointer jitter and added input traffic).
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "ClipCursor")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool ClipCursor(ref RECT rect);

        [DllImport("user32.dll", SetLastError = true, EntryPoint = "ClipCursor")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ClipCursorNone(IntPtr rect);

        internal static void ReleaseCursorClip()
        {
            try { ClipCursorNone(IntPtr.Zero); } catch { }
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool DestroyIcon(IntPtr hIcon);

        // Synthesizes a system media key (e.g. VK_VOLUME_UP 0xAF) so the shell shows its native OSD.
        [DllImport("user32.dll")]
        internal static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        private const uint KeyEventExtendedKey = 0x0001;
        private const uint KeyEventKeyUp = 0x0002;

        /// <summary>
        /// Extra-info tag attached to keys we inject, so tests can identify and swallow
        /// synthetic chords in a low-level keyboard hook without affecting other apps.
        /// </summary>
        internal static readonly UIntPtr SyntheticKeyMarker = new UIntPtr(0x534C5344);

        /// <summary>
        /// Synthesizes a key chord for the foreground window: modifiers/keys are pressed in
        /// order and released in reverse (e.g. Ctrl down, C down, C up, Ctrl up). Used only by
        /// top-strip quick actions when the user commits one.
        /// </summary>
        internal static void SendKeyCombo(params byte[] keys)
        {
            if (keys == null || keys.Length == 0) return;
            int n = keys.Length;
            uint[] flags = new uint[n];
            try
            {
                for (int i = 0; i < n; i++)
                {
                    byte vk = keys[i];
                    uint f = IsExtendedKey(vk) ? KeyEventExtendedKey : 0u;
                    flags[i] = f;
                    keybd_event(vk, (byte)MapVirtualKey(vk, 0), f, SyntheticKeyMarker);
                }
            }
            finally
            {
                for (int i = n - 1; i >= 0; i--)
                {
                    byte vk = keys[i];
                    keybd_event(vk, (byte)MapVirtualKey(vk, 0), flags[i] | KeyEventKeyUp, SyntheticKeyMarker);
                }
            }
        }

        private static bool IsExtendedKey(byte vk)
        {
            if (vk == 0x5B || vk == 0x5C) return true; // left/right Windows key
            if (vk == 0xB0 || vk == 0xB1 || vk == 0xB3) return true; // media next / previous / play-pause
            return false;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool LockWorkStation();

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        /// <summary>System DPI scale factor (1.0 at 96 DPI, 1.5 at 150%, 2.0 at 200%).</summary>
        internal static float GetSystemDpiScale()
        {
            try
            {
                uint dpi = GetDpiForSystem();
                if (dpi >= 72u && dpi <= 480u) return dpi / 96f;
            }
            catch
            {
            }
            try
            {
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
                {
                    float dpi = g.DpiX;
                    if (dpi >= 72f && dpi <= 480f) return dpi / 96f;
                }
            }
            catch
            {
            }
            return 1f;
        }

        internal static void EnableDpiAwareness()
        {
            try
            {
                // Per-monitor v2 when available (Windows 10 1703+), otherwise system DPI aware.
                if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return;
            }
            catch
            {
            }
            try { SetProcessDPIAware(); } catch { }
        }

        [DllImport("psapi.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EmptyWorkingSet(IntPtr hProcess);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        /// <summary>
        /// Releases our startup working set once so the idle tray process stays tiny. Never
        /// called periodically: repeated trims only cause page-out/page-in churn.
        /// </summary>
        internal static void TrimWorkingSetOnce()
        {
            try { EmptyWorkingSet(GetCurrentProcess()); } catch { }
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        internal static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        internal static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool DeleteObject(IntPtr hObject);

        // Global hotkey support (Win+Ctrl+S for Settings)
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        internal const uint MOD_ALT = 0x0001;
        internal const uint MOD_CONTROL = 0x0002;
        internal const uint MOD_SHIFT = 0x0004;
        internal const uint MOD_WIN = 0x0008;
        internal const uint VK_S = 0x53;

        internal const int WM_HOTKEY = 0x0312;
        internal const int HOTKEY_ID_SETTINGS = 0x9C55; // arbitrary unique ID

    }
}
