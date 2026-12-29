using System;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

namespace SideSlide
{
    /// <summary>
    /// Monitor brightness control. Prefers the laptop/panel WMI interface
    /// (root\WMI WmiMonitorBrightnessMethods) and falls back to DDC/CI (dxva2.dll)
    /// for external monitors that do not expose WMI brightness.
    /// Writes are coalesced on a short-throttled worker so slow WMI/DDC calls
    /// never stall gesture processing.
    /// </summary>
    internal sealed class BrightnessController : IDisposable
    {
        private enum Backend { None, Wmi, Ddc }

        private readonly object _gate = new object();
        private Backend _backend = Backend.None;
        private double _target;      // 0..100, what the OSD shows and what we are moving toward
        private int _lastApplied = -1;
        private bool _dirty;
        private int _failCount;
        private int _lastSync;
        private bool _disposed;

        private const int SyncIntervalMs = 4000;

        private Thread _worker;
        // AutoResetEvent, not ManualResetEvent: WaitOne must consume the signal, otherwise
        // the worker would spin at 100% CPU once a gesture has woken it.
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private volatile bool _stop;

        // WMI objects (worker-thread affinity kept by always creating them there).
        private ManagementObject _wmiMethods;

        // DDC/CI state.
        private PHYSICAL_MONITOR[] _ddcMonitors;
        private uint _ddcCount;
        private int _ddcIndex = -1;
        private uint _ddcMin, _ddcMax;

        public BrightnessController()
        {
            Init();
        }

        public bool Available
        {
            get { lock (_gate) { return _backend != Backend.None; } }
        }

        public string BackendName
        {
            get { return _backend == Backend.Wmi ? "WMI" : (_backend == Backend.Ddc ? "DDC/CI" : "none"); }
        }

        /// <summary>Target brightness as 0..1.</summary>
        public double Value
        {
            get { lock (_gate) { return _target / 100.0; } }
        }

        private void Init()
        {
            try
            {
                int current;
                if (TryReadWmi(out current))
                {
                    _backend = Backend.Wmi;
                    _target = current;
                    _lastApplied = current;
                    _lastSync = Environment.TickCount;
                    Log.Info("BrightnessController: using WMI backend, current=" + current);
                    StartWorker();
                    return;
                }
            }
            catch (Exception ex)
            {
                Log.Warn("BrightnessController: WMI init failed: " + ex.Message);
            }

            try
            {
                int pct;
                if (OpenDdc(out pct))
                {
                    _backend = Backend.Ddc;
                    _target = pct;
                    _lastApplied = pct;
                    _lastSync = Environment.TickCount;
                    Log.Info("BrightnessController: using DDC/CI backend, current=" + pct);
                    StartWorker();
                    return;
                }
            }
            catch (Exception ex)
            {
                Log.Warn("BrightnessController: DDC/CI init failed: " + ex.Message);
            }

            Log.Warn("BrightnessController: no controllable monitor found (brightness slider disabled)");
        }

        private void StartWorker()
        {
            _worker = new Thread(WorkerLoop);
            _worker.IsBackground = true;
            _worker.Name = "SideSlide.Brightness";
            _worker.Start();
        }

        /// <summary>Changes brightness by a normalized delta (e.g. 0.05 = +5%) and returns the new level (0..1).</summary>
        public bool Adjust(double delta, out double newValue)
        {
            lock (_gate)
            {
                if (_disposed || _backend == Backend.None)
                {
                    newValue = _target / 100.0;
                    return false;
                }
                double t = _target + delta * 100.0;
                if (t < 0.0) t = 0.0;
                if (t > 100.0) t = 100.0;
                _target = t;
                _dirty = true;
                newValue = _target / 100.0;
            }
            _wake.Set();
            return true;
        }

        public bool Refresh()
        {
            if (_backend == Backend.None) return false;
            int actual;
            if (!ReadActual(out actual)) return false;
            lock (_gate)
            {
                if (!_dirty)
                {
                    _target = actual;
                    _lastApplied = actual;
                }
            }
            return true;
        }

        private void WorkerLoop()
        {
            while (!_stop)
            {
                // Sleep until the next write is due or the next periodic sync is due.
                // Waking on a timer only every few seconds keeps idle CPU at ~0.
                int waitMs = 1000;
                lock (_gate)
                {
                    if (_backend != Backend.None)
                    {
                        int targetInt = (int)Math.Round(_target);
                        if (_dirty && targetInt != _lastApplied)
                        {
                            waitMs = 25; // brief coalesce window for bursts of slider moves
                        }
                        else
                        {
                            int due = SyncIntervalMs - unchecked(Environment.TickCount - _lastSync);
                            if (due < 100) due = 100;
                            waitMs = due > 1000 ? 1000 : due;
                        }
                    }
                }
                _wake.WaitOne(waitMs);
                if (_stop) break;

                int toApply = -1;
                bool doApply = false;
                bool doSync = false;
                lock (_gate)
                {
                    if (_backend == Backend.None) continue;
                    int targetInt = (int)Math.Round(_target);
                    if (_dirty)
                    {
                        if (targetInt != _lastApplied)
                        {
                            doApply = true;
                            toApply = targetInt;
                        }
                        else
                        {
                            _dirty = false; // already at the requested (rounded) value
                        }
                    }
                    if (!doApply && !_dirty && unchecked(Environment.TickCount - _lastSync) >= SyncIntervalMs)
                    {
                        doSync = true;
                    }
                }

                if (doApply)
                {
                    bool ok = WriteValue(toApply);
                    lock (_gate)
                    {
                        if (ok)
                        {
                            _lastApplied = toApply;
                            _failCount = 0;
                            if ((int)Math.Round(_target) == toApply) _dirty = false;
                        }
                        else
                        {
                            _failCount++;
                            if (_failCount >= 4)
                            {
                                _backend = Backend.None;
                                Log.Warn("BrightnessController: backend failed repeatedly, disabling brightness control");
                            }
                        }
                    }
                }
                else if (doSync)
                {
                    int actual;
                    bool ok = ReadActual(out actual);
                    lock (_gate)
                    {
                        _lastSync = Environment.TickCount;
                        if (ok && !_dirty)
                        {
                            _target = actual;
                            _lastApplied = actual;
                        }
                    }
                }
            }
        }

        // ---- Read / write dispatch ----
        private bool ReadActual(out int value)
        {
            value = 0;
            if (_backend == Backend.Wmi) return TryReadWmi(out value);
            if (_backend == Backend.Ddc) return TryReadDdc(out value);
            return false;
        }

        private bool WriteValue(int percent)
        {
            if (_backend == Backend.Wmi) return TryWriteWmi(percent);
            if (_backend == Backend.Ddc) return TryWriteDdc(percent);
            return false;
        }

        // ---- WMI backend ----
        private static bool TryReadWmi(out int value)
        {
            value = 0;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject mo in results)
                    {
                        using (mo)
                        {
                            object v = mo["CurrentBrightness"];
                            if (v == null) continue;
                            value = ClampPercent(Convert.ToInt32(v));
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("BrightnessController: WMI read failed: " + ex.Message);
            }
            return false;
        }

        private bool TryWriteWmi(int percent)
        {
            try
            {
                if (_wmiMethods == null)
                {
                    ManagementObjectSearcher searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods");
                    ManagementObjectCollection results = searcher.Get();
                    foreach (ManagementObject mo in results)
                    {
                        _wmiMethods = mo;
                        break;
                    }
                    if (_wmiMethods == null)
                    {
                        Log.Warn("BrightnessController: WmiMonitorBrightnessMethods instance disappeared");
                        return false;
                    }
                }

                object[] args = new object[] { (uint)1, (byte)ClampPercent(percent) };
                _wmiMethods.InvokeMethod("WmiSetBrightness", args);
                return true;
            }
            catch (Exception ex)
            {
                Log.Warn("BrightnessController: WMI write failed: " + ex.Message);
                try { if (_wmiMethods != null) _wmiMethods.Dispose(); } catch { }
                _wmiMethods = null;
                return false;
            }
        }

        private static int ClampPercent(int v)
        {
            if (v < 0) return 0;
            if (v > 100) return 100;
            return v;
        }

        // ---- DDC/CI backend (dxva2.dll) ----
        private bool OpenDdc(out int currentPercent)
        {
            currentPercent = 0;
            PHYSICAL_MONITOR[] found = null;
            uint foundCount = 0;
            int foundIndex = -1;
            uint foundMin = 0, foundMax = 0, foundCur = 0;

            MonitorEnumProc proc = delegate(IntPtr hMon, IntPtr hdc, ref RECT rect, IntPtr data)
            {
                uint count;
                if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) || count == 0) return true;
                PHYSICAL_MONITOR[] monitors = new PHYSICAL_MONITOR[count];
                if (!GetPhysicalMonitorsFromHMONITOR(hMon, count, monitors)) return true;
                for (int i = 0; i < monitors.Length; i++)
                {
                    uint mn, cur, mx;
                    if (GetMonitorBrightness(monitors[i].hPhysicalMonitor, out mn, out cur, out mx) && mx > mn)
                    {
                        found = monitors;
                        foundCount = count;
                        foundIndex = i;
                        foundMin = mn;
                        foundMax = mx;
                        foundCur = cur;
                        return false; // stop enumeration, found a controllable monitor
                    }
                }
                DestroyPhysicalMonitors(count, monitors);
                return true;
            };

            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, proc, IntPtr.Zero);
            GC.KeepAlive(proc);

            if (found == null || foundIndex < 0) return false;

            _ddcMonitors = found;
            _ddcCount = foundCount;
            _ddcIndex = foundIndex;
            _ddcMin = foundMin;
            _ddcMax = foundMax;
            currentPercent = (int)Math.Round((foundCur - (double)foundMin) * 100.0 / (foundMax - foundMin));
            return true;
        }

        private bool TryReadDdc(out int percent)
        {
            percent = 0;
            if (_ddcMonitors == null || _ddcIndex < 0) return false;
            uint mn, cur, mx;
            if (!GetMonitorBrightness(_ddcMonitors[_ddcIndex].hPhysicalMonitor, out mn, out cur, out mx)) return false;
            percent = (int)Math.Round((cur - (double)mn) * 100.0 / (mx - mn));
            return true;
        }

        private bool TryWriteDdc(int percent)
        {
            if (_ddcMonitors == null || _ddcIndex < 0) return false;
            uint raw = _ddcMin + (uint)Math.Round(ClampPercent(percent) / 100.0 * (_ddcMax - _ddcMin));
            return SetMonitorBrightness(_ddcMonitors[_ddcIndex].hPhysicalMonitor, raw);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szPhysicalMonitorDescription;
        }

        private delegate bool MonitorEnumProc(IntPtr hMon, IntPtr hdc, ref RECT rect, IntPtr data);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMon, out uint count);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMon, uint count, [Out] PHYSICAL_MONITOR[] monitors);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint min, out uint current, out uint max);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool SetMonitorBrightness(IntPtr hMonitor, uint brightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool DestroyPhysicalMonitors(uint count, [In] PHYSICAL_MONITOR[] monitors);

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                _backend = Backend.None;
            }
            _stop = true;
            _wake.Set();
            Thread w = _worker;
            if (w != null && w.IsAlive && !w.Join(1500))
            {
                // Background thread; process exit will clean it up.
            }
            try { if (_wmiMethods != null) _wmiMethods.Dispose(); } catch { }
            _wmiMethods = null;
            if (_ddcMonitors != null)
            {
                try { DestroyPhysicalMonitors(_ddcCount, _ddcMonitors); } catch { }
                _ddcMonitors = null;
            }
            _wake.Close();
        }
    }
}
