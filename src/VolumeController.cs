using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace SideSlide
{
    /// <summary>
    /// System master volume through the Windows Core Audio API (IAudioEndpointVolume).
    /// No admin rights, no third-party dependencies.
    /// Also knows how to make the shell show its native Windows 11 volume OSD:
    /// it taps the system volume key (which raises the real OSD) and immediately
    /// restores the exact level and mute state through Core Audio, so the OSD shows
    /// the value SideSlide set without the volume actually moving.
    /// </summary>
    internal sealed class VolumeController : IDisposable
    {
        public const double DefaultStep = 0.02;

        private const byte VkVolumeUp = 0xAF;
        private const byte VkVolumeDown = 0xAE;
        private const int NativeOsdMinIntervalMs = 70;

        private readonly object _gate = new object();
        private IMMDeviceEnumerator _enumerator;
        private IMMDevice _device;
        private IAudioEndpointVolume _endpoint;
        private double _value = 0.5;
        private bool _muted;
        private bool _muteAtZero;
        private bool _disposed;
        private int _osdTick;
        private int _restoreBusy;
        private int _restoreRequested;
        private int _nativeOsdCount;

        public bool Available
        {
            get { lock (_gate) { return EnsureEndpoint() != null; } }
        }

        /// <summary>Last known master volume in 0..1.</summary>
        public double Value
        {
            get { lock (_gate) { return _value; } }
        }

        public bool Refresh()
        {
            lock (_gate)
            {
                IAudioEndpointVolume ep = EnsureEndpoint();
                if (ep == null) return false;
                float v;
                int hr = ep.GetMasterVolumeLevelScalar(out v);
                if (hr != 0)
                {
                    ReleaseEndpoint();
                    ep = EnsureEndpoint();
                    if (ep == null) return false;
                    hr = ep.GetMasterVolumeLevelScalar(out v);
                    if (hr != 0) return false;
                }
                _value = Clamp01(v);
                bool mute;
                if (ep.GetMute(out mute) == 0) _muted = mute;
                return true;
            }
        }

        /// <summary>Current mute state as last read/set by this controller.</summary>
        public bool Muted
        {
            get { lock (_gate) { return _muted; } }
        }

        /// <summary>
        /// When true, sliding volume down to 0 mutes the device and sliding it back up
        /// (above 0) unmutes it. Off by default so other callers get plain level changes.
        /// </summary>
        public bool MuteAtZero
        {
            get { lock (_gate) { return _muteAtZero; } }
            set { lock (_gate) { _muteAtZero = value; } }
        }

        /// <summary>
        /// Changes volume by a normalized delta (e.g. 0.05 = +5%) and returns the new level.
        /// </summary>
        public bool Adjust(double delta, out double newValue)
        {
            lock (_gate)
            {
                newValue = _value;
                if (_disposed) return false;

                double target = Clamp01(_value + delta);
                IAudioEndpointVolume ep = EnsureEndpoint();
                if (ep == null) return false;

                Guid ctx = Guid.Empty;
                int hr = ep.SetMasterVolumeLevelScalar((float)target, ref ctx);
                if (hr != 0)
                {
                    // Default device may have changed: re-acquire once and retry.
                    ReleaseEndpoint();
                    ep = EnsureEndpoint();
                    if (ep == null) return false;
                    hr = ep.SetMasterVolumeLevelScalar((float)target, ref ctx);
                    if (hr != 0)
                    {
                        Log.Warn("VolumeController: SetMasterVolumeLevelScalar failed hr=0x" + hr.ToString("X8"));
                        return false;
                    }
                }

                if (_muteAtZero)
                {
                    // Reaching 0% mutes the device (so the OSD shows the muted speaker icon);
                    // sliding back up from 0% unmutes it again. A mute the user set elsewhere
                    // while the level is above 0% is left alone.
                    bool atZero = target <= 0.0005;
                    bool cameFromZero = _value <= 0.0005;
                    bool wantMute = atZero;
                    bool wantUnmute = !atZero && cameFromZero;

                    if ((wantMute && !_muted) || (wantUnmute && _muted))
                    {
                        bool newMute = wantMute;
                        int mhr = ep.SetMute(newMute, ref ctx);
                        if (mhr < 0)
                        {
                            ReleaseEndpoint();
                            ep = EnsureEndpoint();
                            if (ep != null) mhr = ep.SetMute(newMute, ref ctx);
                        }
                        // Any non-negative HRESULT is success (S_OK, or S_FALSE when nothing changed).
                        if (mhr >= 0)
                        {
                            _muted = newMute;
                        }
                        else
                        {
                            Log.Warn("VolumeController: SetMute failed hr=0x" + mhr.ToString("X8"));
                        }
                    }
                }

                _value = target;
                newValue = target;
                return true;
            }
        }

        /// <summary>Sets the mute state explicitly and returns whether it succeeded.</summary>
        public bool SetMuted(bool muted)
        {
            lock (_gate)
            {
                if (_disposed) return false;
                IAudioEndpointVolume ep = EnsureEndpoint();
                if (ep == null) return false;

                Guid ctx = Guid.Empty;
                int hr = ep.SetMute(muted, ref ctx);
                if (hr < 0)
                {
                    ReleaseEndpoint();
                    ep = EnsureEndpoint();
                    if (ep == null) return false;
                    hr = ep.SetMute(muted, ref ctx);
                }
                if (hr < 0)
                {
                    Log.Warn("VolumeController: SetMute failed hr=0x" + hr.ToString("X8"));
                    return false;
                }
                _muted = muted;
                return true;
            }
        }

        /// <summary>
        /// Asks the Windows shell to display its native volume OSD at the current level.
        /// Sends a system volume key, which the shell handles by showing the real OSD, and
        /// then restores the exact volume/mute state on a worker thread so the visible value
        /// is the one SideSlide set and nothing is left altered. Safe to call frequently
        /// (throttled internally); never throws.
        /// </summary>
        public void ShowNativeOsd()
        {
            try
            {
                bool sendUp;
                lock (_gate)
                {
                    if (_disposed) return;
                    if (unchecked(Environment.TickCount - _osdTick) < NativeOsdMinIntervalMs) return;
                    _osdTick = Environment.TickCount;
                    sendUp = _value < 0.995;

                    // Read the live mute state so the restore puts back exactly what the user had.
                    IAudioEndpointVolume ep = EnsureEndpoint();
                    if (ep != null)
                    {
                        bool m;
                        if (ep.GetMute(out m) == 0) _muted = m;
                    }
                }

                byte vk = sendUp ? VkVolumeUp : VkVolumeDown;
                NativeMethods.keybd_event(vk, 0, 0, UIntPtr.Zero);
                NativeMethods.keybd_event(vk, 0, 2 /*KEYEVENTF_KEYUP*/, UIntPtr.Zero);

                if (Interlocked.Increment(ref _nativeOsdCount) == 1)
                    Log.Info("VolumeController: native volume OSD enabled (shell volume key + exact restore)");

                Interlocked.Exchange(ref _restoreRequested, 1);
                if (Interlocked.CompareExchange(ref _restoreBusy, 1, 0) == 0)
                    ThreadPool.QueueUserWorkItem(RestoreAfterNativeOsd);
            }
            catch (Exception ex)
            {
                Log.Warn("VolumeController.ShowNativeOsd: " + ex.Message);
            }
        }

        private void RestoreAfterNativeOsd(object state)
        {
            try
            {
                while (Interlocked.Exchange(ref _restoreRequested, 0) == 1 && !_disposed)
                {
                    // First pass undoes the key press almost immediately; the second pass
                    // catches the shell applying its step slightly later, or a slider update
                    // that arrived while the first pass was running.
                    Thread.Sleep(20);
                    RestoreToDesired();
                    Thread.Sleep(85);
                    RestoreToDesired();
                }
            }
            catch (Exception ex)
            {
                Log.Warn("VolumeController.RestoreAfterNativeOsd: " + ex.Message);
            }
            finally
            {
                Interlocked.Exchange(ref _restoreBusy, 0);
            }

            // A trigger may have arrived between the loop exiting and the flag reset above.
            if (!_disposed && Interlocked.CompareExchange(ref _restoreRequested, 0, 0) == 1
                && Interlocked.CompareExchange(ref _restoreBusy, 1, 0) == 0)
            {
                ThreadPool.QueueUserWorkItem(RestoreAfterNativeOsd);
            }
        }

        private void RestoreToDesired()
        {
            lock (_gate)
            {
                if (_disposed) return;
                IAudioEndpointVolume ep = EnsureEndpoint();
                if (ep == null) return;

                double want = _value;
                bool wantMute = _muted;
                Guid ctx = Guid.Empty;

                float actualVolume;
                if (ep.GetMasterVolumeLevelScalar(out actualVolume) == 0 && Math.Abs(actualVolume - want) > 0.0015)
                {
                    int hr = ep.SetMasterVolumeLevelScalar((float)want, ref ctx);
                    if (hr != 0)
                    {
                        ReleaseEndpoint();
                        ep = EnsureEndpoint();
                        if (ep != null) ep.SetMasterVolumeLevelScalar((float)want, ref ctx);
                    }
                }

                bool actualMute;
                if (ep != null && ep.GetMute(out actualMute) == 0 && actualMute != wantMute)
                {
                    ep.SetMute(wantMute, ref ctx);
                }
            }
        }

        private IAudioEndpointVolume EnsureEndpoint()
        {
            if (_endpoint != null) return _endpoint;
            try
            {
                if (_enumerator == null)
                {
                    _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                }
                IMMDevice dev;
                int hr = _enumerator.GetDefaultAudioEndpoint(0 /*eRender*/, 1 /*eMultimedia*/, out dev);
                if (hr != 0 || dev == null)
                {
                    Log.Warn("VolumeController: no default audio endpoint hr=0x" + hr.ToString("X8"));
                    return null;
                }
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                object obj;
                hr = dev.Activate(ref iid, 23 /*CLSCTX_ALL*/, IntPtr.Zero, out obj);
                if (hr != 0 || obj == null)
                {
                    Marshal.ReleaseComObject(dev);
                    Log.Warn("VolumeController: Activate failed hr=0x" + hr.ToString("X8"));
                    return null;
                }
                _device = dev;
                _endpoint = (IAudioEndpointVolume)obj;

                float v;
                if (_endpoint.GetMasterVolumeLevelScalar(out v) == 0)
                    _value = Clamp01(v);
                bool m;
                if (_endpoint.GetMute(out m) == 0)
                    _muted = m;
                return _endpoint;
            }
            catch (Exception ex)
            {
                Log.Error("VolumeController.EnsureEndpoint", ex);
                ReleaseEndpoint();
                return null;
            }
        }

        private void ReleaseEndpoint()
        {
            if (_endpoint != null)
            {
                try { Marshal.ReleaseComObject(_endpoint); } catch { }
                _endpoint = null;
            }
            if (_device != null)
            {
                try { Marshal.ReleaseComObject(_device); } catch { }
                _device = null;
            }
        }

        private static double Clamp01(double v)
        {
            if (double.IsNaN(v)) return 0.0;
            if (v < 0.0) return 0.0;
            if (v > 1.0) return 1.0;
            return v;
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                ReleaseEndpoint();
                if (_enumerator != null)
                {
                    try { Marshal.ReleaseComObject(_enumerator); } catch { }
                    _enumerator = null;
                }
            }
        }

        // ---- Core Audio COM interop ----
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        internal class MMDeviceEnumeratorComObject
        {
        }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
            [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
            [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, uint clsCtx, IntPtr activationParams,
                [MarshalAs(UnmanagedType.IUnknown)] out object iface);
            [PreserveSig] int OpenPropertyStore(uint access, out IntPtr store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out uint state);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int GetChannelCount(out uint channelCount);
            [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid eventContext);
            [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid eventContext);
            [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
            [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, ref Guid eventContext);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid eventContext);
            [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid eventContext);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
            [PreserveSig] int GetVolumeStepInfo(out uint step, out uint stepCount);
            [PreserveSig] int VolumeStepUp(ref Guid eventContext);
            [PreserveSig] int VolumeStepDown(ref Guid eventContext);
            [PreserveSig] int QueryHardwareSupport(out uint hardwareSupportMask);
            [PreserveSig] int GetVolumeRange(out float minDb, out float maxDb, out float incrementDb);
        }
    }
}
