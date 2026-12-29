using System;
using System.Runtime.InteropServices;

namespace SideSlide
{
    /// <summary>
    /// Toggles mute on the default microphone (default communications capture device,
    /// falling back to the default capture device) through the Core Audio API.
    /// No polling and no cached state: the endpoint is queried fresh each time the action
    /// runs, so changing the default microphone or muting from elsewhere is always respected.
    /// </summary>
    internal static class MicrophoneController
    {
        private const int EcCapture = 1;          // EDataFlow.eCapture
        private const int EcConsole = 0;          // ERole.eConsole
        private const int EcCommunications = 2;   // ERole.eCommunications

        private static readonly object _gate = new object();

        public static bool Toggle(out bool nowMuted)
        {
            nowMuted = false;
            lock (_gate)
            {
                IMMDeviceEnumerator enumerator = null;
                IMMDevice device = null;
                IAudioEndpointVolume endpoint = null;
                try
                {
                    enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                    int hr = enumerator.GetDefaultAudioEndpoint(EcCapture, EcCommunications, out device);
                    if (hr != 0 || device == null)
                    {
                        if (device != null)
                        {
                            try { Marshal.ReleaseComObject(device); } catch { }
                            device = null;
                        }
                        hr = enumerator.GetDefaultAudioEndpoint(EcCapture, EcConsole, out device);
                    }
                    if (hr != 0 || device == null)
                    {
                        Log.Warn("MicrophoneController: no default capture endpoint hr=0x" + hr.ToString("X8"));
                        return false;
                    }

                    Guid iid = typeof(IAudioEndpointVolume).GUID;
                    object obj;
                    hr = device.Activate(ref iid, 23 /*CLSCTX_ALL*/, IntPtr.Zero, out obj);
                    if (hr != 0 || obj == null)
                    {
                        Log.Warn("MicrophoneController: Activate failed hr=0x" + hr.ToString("X8"));
                        return false;
                    }
                    endpoint = (IAudioEndpointVolume)obj;

                    bool muted;
                    hr = endpoint.GetMute(out muted);
                    if (hr < 0)
                    {
                        Log.Warn("MicrophoneController: GetMute failed hr=0x" + hr.ToString("X8"));
                        return false;
                    }

                    bool want = !muted;
                    Guid ctx = Guid.Empty;
                    hr = endpoint.SetMute(want, ref ctx);
                    if (hr < 0)
                    {
                        Log.Warn("MicrophoneController: SetMute failed hr=0x" + hr.ToString("X8"));
                        return false;
                    }
                    nowMuted = want;
                    return true;
                }
                catch (Exception ex)
                {
                    Log.Warn("MicrophoneController.Toggle: " + ex.Message);
                    return false;
                }
                finally
                {
                    if (endpoint != null) { try { Marshal.ReleaseComObject(endpoint); } catch { } }
                    if (device != null) { try { Marshal.ReleaseComObject(device); } catch { } }
                    if (enumerator != null) { try { Marshal.ReleaseComObject(enumerator); } catch { } }
                }
            }
        }

        /// <summary>Reads the current mute state of the default microphone without changing it.</summary>
        public static bool TryGetMuted(out bool muted)
        {
            muted = false;
            lock (_gate)
            {
                IMMDeviceEnumerator enumerator = null;
                IMMDevice device = null;
                IAudioEndpointVolume endpoint = null;
                try
                {
                    enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                    int hr = enumerator.GetDefaultAudioEndpoint(EcCapture, EcCommunications, out device);
                    if (hr != 0 || device == null)
                    {
                        if (device != null)
                        {
                            try { Marshal.ReleaseComObject(device); } catch { }
                            device = null;
                        }
                        hr = enumerator.GetDefaultAudioEndpoint(EcCapture, EcConsole, out device);
                    }
                    if (hr != 0 || device == null) return false;

                    Guid iid = typeof(IAudioEndpointVolume).GUID;
                    object obj;
                    hr = device.Activate(ref iid, 23 /*CLSCTX_ALL*/, IntPtr.Zero, out obj);
                    if (hr != 0 || obj == null) return false;
                    endpoint = (IAudioEndpointVolume)obj;

                    bool m;
                    hr = endpoint.GetMute(out m);
                    if (hr < 0) return false;
                    muted = m;
                    return true;
                }
                catch (Exception ex)
                {
                    Log.Warn("MicrophoneController.TryGetMuted: " + ex.Message);
                    return false;
                }
                finally
                {
                    if (endpoint != null) { try { Marshal.ReleaseComObject(endpoint); } catch { } }
                    if (device != null) { try { Marshal.ReleaseComObject(device); } catch { } }
                    if (enumerator != null) { try { Marshal.ReleaseComObject(enumerator); } catch { } }
                }
            }
        }

        /// <summary>Sets the mute state of the default microphone explicitly (used by tests).</summary>
        public static bool SetMuted(bool muted)
        {
            lock (_gate)
            {
                IMMDeviceEnumerator enumerator = null;
                IMMDevice device = null;
                IAudioEndpointVolume endpoint = null;
                try
                {
                    enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                    int hr = enumerator.GetDefaultAudioEndpoint(EcCapture, EcCommunications, out device);
                    if (hr != 0 || device == null)
                    {
                        if (device != null)
                        {
                            try { Marshal.ReleaseComObject(device); } catch { }
                            device = null;
                        }
                        hr = enumerator.GetDefaultAudioEndpoint(EcCapture, EcConsole, out device);
                    }
                    if (hr != 0 || device == null) return false;

                    Guid iid = typeof(IAudioEndpointVolume).GUID;
                    object obj;
                    hr = device.Activate(ref iid, 23 /*CLSCTX_ALL*/, IntPtr.Zero, out obj);
                    if (hr != 0 || obj == null) return false;
                    endpoint = (IAudioEndpointVolume)obj;

                    Guid ctx = Guid.Empty;
                    hr = endpoint.SetMute(muted, ref ctx);
                    return hr >= 0;
                }
                catch (Exception ex)
                {
                    Log.Warn("MicrophoneController.SetMuted: " + ex.Message);
                    return false;
                }
                finally
                {
                    if (endpoint != null) { try { Marshal.ReleaseComObject(endpoint); } catch { } }
                    if (device != null) { try { Marshal.ReleaseComObject(device); } catch { } }
                    if (enumerator != null) { try { Marshal.ReleaseComObject(enumerator); } catch { } }
                }
            }
        }

        // ---- Core Audio COM interop (capture side, same IAudioEndpointVolume interface) ----
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorComObject
        {
        }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
            [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
            [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, uint clsCtx, IntPtr activationParams,
                [MarshalAs(UnmanagedType.IUnknown)] out object iface);
            [PreserveSig] int OpenPropertyStore(uint access, out IntPtr store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out uint state);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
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
