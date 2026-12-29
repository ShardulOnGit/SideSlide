using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace SideSlide
{
    /// <summary>
    /// Reads raw Precision Touchpad contacts via the Win32 Raw Input API and hid.dll.
    /// No drivers, hooks, services, or admin rights are required.
    /// Runs its own STA thread with a message-only window.
    /// </summary>
    internal sealed class TouchpadReader : IDisposable
    {
        // ---- Win32 constants ----
        private const int WM_INPUT = 0x00FF;
        private const int WM_CLOSE = 0x0010;
        private const int WM_DESTROY = 0x0002;

        private const uint RIDEV_INPUTSINK = 0x00000100;
        private const uint RIDEV_REMOVE = 0x00000001;
        private const uint RID_INPUT = 0x10000003;
        private const uint RIDI_PREPARSEDDATA = 0x20000005;
        private const uint RIM_TYPEHID = 2;

        private const ushort PageGeneric = 0x01;
        private const ushort UsageX = 0x30;
        private const ushort UsageY = 0x31;
        private const ushort PageDigitizer = 0x0D;
        private const ushort UsageTouchPad = 0x05;
        private const ushort UsageTipSwitch = 0x42;
        private const ushort UsageContactId = 0x51;

        private const int HidpSuccess = 0x00110000;
        private static readonly IntPtr HwndMessage = new IntPtr(-3);

        /// <summary>
        /// Receives one normalized contact frame per HID report. count may be 0 (all fingers lifted).
        /// The frame array is reused for the next report, so the handler must not retain it.
        /// </summary>
        public Action<TouchContact[], int> FrameHandler;

        private readonly object _sync = new object();
        private Thread _thread;
        private volatile bool _stopping;
        private IntPtr _hwnd;
        private WndProc _proc; // keep delegate alive while window exists

        private readonly Dictionary<IntPtr, DeviceInfo> _devices = new Dictionary<IntPtr, DeviceInfo>();
        private readonly byte[] _buffer = new byte[8192];
        private readonly GCHandle _bufferPin;
        private readonly IntPtr _bufferPtr;
        private int _bufferReleased;
        private readonly List<TouchContact> _frame = new List<TouchContact>(8);
        private readonly ushort[] _usages = new ushort[32];
        // Scratch buffers reused for every report so handling a touch frame allocates nothing.
        private readonly byte[] _report = new byte[1024];
        private TouchContact[] _snapshot = new TouchContact[32];

        public TouchpadReader()
        {
            _bufferPin = GCHandle.Alloc(_buffer, GCHandleType.Pinned);
            _bufferPtr = _bufferPin.AddrOfPinnedObject();
        }

        public bool IsAlive
        {
            get { lock (_sync) { return _thread != null; } }
        }

        public bool IsRunning
        {
            get { lock (_sync) { return _thread != null && !_stopping; } }
        }

        /// <summary>Starts the reader thread. Returns false if a reader is already running or stuck stopping.</summary>
        public bool Start()
        {
            lock (_sync)
            {
                if (_thread != null) return false;
                _stopping = false;
                _thread = new Thread(Pump);
                _thread.IsBackground = true;
                _thread.Name = "SideSlide.Touchpad";
                _thread.SetApartmentState(ApartmentState.STA);
                _thread.Start();
                return true;
            }
        }

        /// <summary>Stops the reader and waits briefly for the thread to exit. Idempotent.</summary>
        public void Stop()
        {
            Thread t;
            lock (_sync)
            {
                t = _thread;
                if (t == null) return;
                _stopping = true;
            }
            IntPtr hwnd = _hwnd;
            if (hwnd != IntPtr.Zero) PostMessageW(hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            if (!t.Join(2000))
            {
                // Leave _thread set so Start() refuses to spawn a duplicate reader that would
                // deliver every WM_INPUT twice.
                Log.Warn("TouchpadReader: thread did not exit within 2s");
            }
        }

        public void Dispose()
        {
            Stop();
            if (Interlocked.Exchange(ref _bufferReleased, 1) == 0 && _bufferPin.IsAllocated)
                _bufferPin.Free();
        }

        private void Pump()
        {
            try
            {
                _proc = WindowProc;
                WNDCLASSEXW wc = new WNDCLASSEXW();
                wc.cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEXW));
                wc.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_proc);
                wc.hInstance = GetModuleHandleW(null);
                wc.lpszClassName = "SideSlideRawTouchpad";
                RegisterClassExW(ref wc);

                _hwnd = CreateWindowExW(0, wc.lpszClassName, "", 0, 0, 0, 0, 0,
                    HwndMessage, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
                if (_hwnd == IntPtr.Zero)
                {
                    Log.Warn("TouchpadReader: CreateWindowEx failed, error=" + Marshal.GetLastWin32Error());
                    return;
                }

                RAWINPUTDEVICE rid = new RAWINPUTDEVICE();
                rid.usUsagePage = PageDigitizer;
                rid.usUsage = UsageTouchPad;
                rid.dwFlags = RIDEV_INPUTSINK;
                rid.hwndTarget = _hwnd;
                RAWINPUTDEVICE[] ridArr = new RAWINPUTDEVICE[] { rid };
                if (!RegisterRawInputDevices(ridArr, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE))))
                {
                    Log.Warn("TouchpadReader: Precision Touchpad not found or registration failed, error=" + Marshal.GetLastWin32Error());
                    return;
                }

                Log.Info("TouchpadReader: raw touchpad input registered");
                MSG msg;
                while (!_stopping && GetMessageW(out msg, IntPtr.Zero, 0, 0) > 0)
                {
                    TranslateMessage(ref msg);
                    DispatchMessageW(ref msg);
                }
            }
            catch (Exception ex)
            {
                Log.Error("TouchpadReader.Pump", ex);
            }
            finally
            {
                Unregister();
                foreach (DeviceInfo d in _devices.Values)
                {
                    if (d.Preparsed != IntPtr.Zero) Marshal.FreeHGlobal(d.Preparsed);
                }
                _devices.Clear();
                _hwnd = IntPtr.Zero;
                lock (_sync)
                {
                    if (ReferenceEquals(_thread, Thread.CurrentThread))
                    {
                        _thread = null;
                        Log.Info("TouchpadReader: stopped" + (_stopping ? "" : " unexpectedly"));
                    }
                }
            }
        }

        private static void Unregister()
        {
            try
            {
                RAWINPUTDEVICE rid = new RAWINPUTDEVICE();
                rid.usUsagePage = PageDigitizer;
                rid.usUsage = UsageTouchPad;
                rid.dwFlags = RIDEV_REMOVE;
                rid.hwndTarget = IntPtr.Zero;
                RegisterRawInputDevices(new RAWINPUTDEVICE[] { rid }, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
            }
            catch
            {
            }
        }

        private IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case WM_INPUT:
                    try { OnInput(lParam); }
                    catch (Exception ex) { Log.Error("TouchpadReader.OnInput", ex); }
                    break;
                case WM_CLOSE:
                    DestroyWindow(hwnd);
                    return IntPtr.Zero;
                case WM_DESTROY:
                    PostQuitMessage(0);
                    return IntPtr.Zero;
            }
            return DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        private void OnInput(IntPtr lParam)
        {
            uint size = (uint)_buffer.Length;
            uint got = GetRawInputData(lParam, RID_INPUT, _bufferPtr, ref size, (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER)));
            if (got == unchecked((uint)-1) || got == 0) return;
            if (BitConverter.ToUInt32(_buffer, 0) != RIM_TYPEHID) return;

            IntPtr device = Marshal.ReadIntPtr(_bufferPtr, 8); // RAWINPUTHEADER.hDevice
            DeviceInfo info = Describe(device);
            if (info == null) return;

            int hdr = Marshal.SizeOf(typeof(RAWINPUTHEADER));
            uint reportSize = BitConverter.ToUInt32(_buffer, hdr);
            uint reportCount = BitConverter.ToUInt32(_buffer, hdr + 4);
            if (reportSize == 0 || reportCount == 0 || reportSize > _report.Length) return;

            int total = (int)(reportSize * reportCount);
            if (hdr + 8 + total > _buffer.Length) return;

            byte[] report = _report;
            for (uint r = 0; r < reportCount; r++)
            {
                Buffer.BlockCopy(_buffer, hdr + 8 + (int)(r * reportSize), report, 0, (int)reportSize);
                _frame.Clear();
                for (int li = 0; li < info.Links.Length; li++)
                {
                    ushort link = info.Links[li];
                    if (!IsTouching(info.Preparsed, link, report, reportSize)) continue;

                    uint rawX, rawY;
                    if (HidP_GetUsageValue(0, PageGeneric, link, UsageX, out rawX, info.Preparsed, report, reportSize) != HidpSuccess) continue;
                    if (HidP_GetUsageValue(0, PageGeneric, link, UsageY, out rawY, info.Preparsed, report, reportSize) != HidpSuccess) continue;

                    int id = link;
                    uint rawId;
                    if (HidP_GetUsageValue(0, PageDigitizer, link, UsageContactId, out rawId, info.Preparsed, report, reportSize) == HidpSuccess)
                        id = (int)rawId;

                    double fx = Fraction(rawX, info.XMin[li], info.XMax[li]);
                    double fy = Fraction(rawY, info.YMin[li], info.YMax[li]);
                    _frame.Add(new TouchContact(id, fx, fy));
                }

                Action<TouchContact[], int> handler = FrameHandler;
                if (handler != null)
                {
                    int count = _frame.Count;
                    if (count > _snapshot.Length) _snapshot = new TouchContact[count];
                    for (int i = 0; i < count; i++) _snapshot[i] = _frame[i];
                    // The array is reused for the next report; the handler must consume it synchronously.
                    handler(_snapshot, count);
                }
            }
        }

        private bool IsTouching(IntPtr preparsed, ushort link, byte[] report, uint reportSize)
        {
            uint length = (uint)_usages.Length;
            if (HidP_GetUsages(0, PageDigitizer, link, _usages, ref length, preparsed, report, reportSize) != HidpSuccess)
                return false;
            for (uint i = 0; i < length && i < _usages.Length; i++)
            {
                if (_usages[i] == UsageTipSwitch) return true;
            }
            return false;
        }

        private static double Fraction(uint raw, int min, int max)
        {
            if (max <= min) return 0.0;
            double f = (raw - (double)min) / (max - min);
            if (f < 0.0) return 0.0;
            if (f > 1.0) return 1.0;
            return f;
        }

        private DeviceInfo Describe(IntPtr device)
        {
            DeviceInfo known;
            if (_devices.TryGetValue(device, out known))
                return known.Links.Length > 0 ? known : null;

            uint size = 0;
            if (GetRawInputDeviceInfoW(device, RIDI_PREPARSEDDATA, IntPtr.Zero, ref size) != 0 || size == 0)
                return null;

            IntPtr pp = Marshal.AllocHGlobal((int)size);
            HIDP_CAPS caps;
            if (GetRawInputDeviceInfoW(device, RIDI_PREPARSEDDATA, pp, ref size) == unchecked((uint)-1) ||
                HidP_GetCaps(pp, out caps) != HidpSuccess)
            {
                Marshal.FreeHGlobal(pp);
                _devices[device] = DeviceInfo.Empty;
                return null;
            }

            ushort count = caps.NumberInputValueCaps;
            if (count == 0)
            {
                Marshal.FreeHGlobal(pp);
                _devices[device] = DeviceInfo.Empty;
                return null;
            }

            HIDP_VALUE_CAPS[] all = new HIDP_VALUE_CAPS[count];
            if (HidP_GetValueCaps(0, all, ref count, pp) != HidpSuccess)
            {
                Marshal.FreeHGlobal(pp);
                _devices[device] = DeviceInfo.Empty;
                return null;
            }

            List<ushort> links = new List<ushort>();
            List<int> xmin = new List<int>(), xmax = new List<int>(), ymin = new List<int>(), ymax = new List<int>();
            for (int i = 0; i < count && i < all.Length; i++)
            {
                HIDP_VALUE_CAPS xc = all[i];
                if (xc.UsagePage != PageGeneric || xc.NotRange_Usage != UsageX) continue;

                // Find the Y capability in the same link collection.
                bool haveY = false;
                int y0 = 0, y1 = 0;
                for (int j = 0; j < count && j < all.Length; j++)
                {
                    HIDP_VALUE_CAPS yc = all[j];
                    if (yc.LinkCollection == xc.LinkCollection && yc.UsagePage == PageGeneric && yc.NotRange_Usage == UsageY)
                    {
                        y0 = yc.LogicalMin; y1 = yc.LogicalMax; haveY = true; break;
                    }
                }
                if (!haveY) continue;

                // De-duplicate links (some descriptors expose X more than once per collection).
                if (links.Contains(xc.LinkCollection)) continue;
                links.Add(xc.LinkCollection);
                xmin.Add(xc.LogicalMin); xmax.Add(xc.LogicalMax);
                ymin.Add(y0); ymax.Add(y1);
            }

            if (links.Count == 0)
            {
                Marshal.FreeHGlobal(pp);
                _devices[device] = DeviceInfo.Empty;
                Log.Warn("TouchpadReader: HID device has no touchpad X/Y contacts (not a PTP collection)");
                return null;
            }

            DeviceInfo info = new DeviceInfo();
            info.Preparsed = pp;
            info.Links = links.ToArray();
            info.XMin = xmin.ToArray(); info.XMax = xmax.ToArray();
            info.YMin = ymin.ToArray(); info.YMax = ymax.ToArray();
            _devices[device] = info;
            Log.Info("TouchpadReader: device ready, contacts=" + info.Links.Length +
                     " X=" + info.XMin[0] + ".." + info.XMax[0] + " Y=" + info.YMin[0] + ".." + info.YMax[0]);
            return info;
        }

        private sealed class DeviceInfo
        {
            public static readonly DeviceInfo Empty = new DeviceInfo();

            public IntPtr Preparsed;
            public ushort[] Links;
            public int[] XMin, XMax, YMin, YMax;

            public DeviceInfo()
            {
                Links = new ushort[0];
                XMin = new int[0]; XMax = new int[0];
                YMin = new int[0]; YMax = new int[0];
            }
        }

        private delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        // ---- P/Invoke ----
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern ushort RegisterClassExW(ref WNDCLASSEXW c);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateWindowExW(uint exStyle, string cls, string name, uint style,
            int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);

        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern void PostQuitMessage(int code);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string name);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, uint count, uint size);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputData(IntPtr hRawInput, uint cmd, IntPtr data, ref uint size, uint headerSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputDeviceInfoW(IntPtr hDevice, uint cmd, IntPtr data, ref uint size);

        [DllImport("user32.dll")]
        private static extern int GetMessageW(out MSG msg, IntPtr hwnd, uint min, uint max);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG msg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessageW(ref MSG msg);

        [DllImport("hid.dll")]
        private static extern int HidP_GetCaps(IntPtr preparsed, out HIDP_CAPS caps);

        [DllImport("hid.dll")]
        private static extern int HidP_GetValueCaps(int type, [In, Out] HIDP_VALUE_CAPS[] caps, ref ushort len, IntPtr preparsed);

        [DllImport("hid.dll")]
        private static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage,
            out uint value, IntPtr preparsed, byte[] report, uint reportLength);

        [DllImport("hid.dll")]
        private static extern int HidP_GetUsages(int type, ushort page, ushort link, [In, Out] ushort[] usages,
            ref uint length, IntPtr preparsed, byte[] report, uint reportLength);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEXW
        {
            public uint cbSize;
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpszMenuName;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICE
        {
            public ushort usUsagePage;
            public ushort usUsage;
            public uint dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTHEADER
        {
            public uint dwType;
            public uint dwSize;
            public IntPtr hDevice;
            public IntPtr wParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int ptX;
            public int ptY;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HIDP_VALUE_CAPS
        {
            public ushort UsagePage;
            public byte ReportID;
            [MarshalAs(UnmanagedType.U1)] public bool IsAlias;
            public ushort BitField;
            public ushort LinkCollection;
            public ushort LinkUsage;
            public ushort LinkUsagePage;
            [MarshalAs(UnmanagedType.U1)] public bool IsRange;
            [MarshalAs(UnmanagedType.U1)] public bool IsStringRange;
            [MarshalAs(UnmanagedType.U1)] public bool IsDesignatorRange;
            [MarshalAs(UnmanagedType.U1)] public bool IsAbsolute;
            [MarshalAs(UnmanagedType.U1)] public bool HasNull;
            public byte Reserved;
            public ushort BitSize;
            public ushort ReportCount;
            public ushort Reserved2a, Reserved2b, Reserved2c, Reserved2d, Reserved2e;
            public uint UnitsExp;
            public uint Units;
            public int LogicalMin;
            public int LogicalMax;
            public int PhysicalMin;
            public int PhysicalMax;
            public ushort NotRange_Usage;
            public ushort NotRange_Reserved1;
            public ushort NotRange_StringIndex;
            public ushort NotRange_Reserved2;
            public ushort NotRange_DesignatorIndex;
            public ushort NotRange_Reserved3;
            public ushort NotRange_DataIndex;
            public ushort NotRange_Reserved4;
        }
    }
}
