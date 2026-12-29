using System;
using System.Runtime.InteropServices;
using IAudioEndpointVolume = SideSlide.VolumeController.IAudioEndpointVolume;
using IMMDevice = SideSlide.VolumeController.IMMDevice;
using IMMDeviceEnumerator = SideSlide.VolumeController.IMMDeviceEnumerator;
using MMDeviceEnumeratorComObject = SideSlide.VolumeController.MMDeviceEnumeratorComObject;

namespace SideSlide
{
    /// <summary>
    /// Toggles mute on the default microphone (default communications capture device,
    /// falling back to the default capture device) through the Core Audio API.
    /// No polling and no cached state: the endpoint is queried fresh each time the action
    /// runs, so changing the default microphone or muting from elsewhere is always respected.
    ///
    /// The Core Audio COM declarations live in VolumeController and are reused here: the CLR
    /// maps a CLSID to a single managed coclass per process, so a second identical [ComImport]
    /// class would make the cast to a separate interface type fail.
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
                    if (!TryGetEndpoint(enumerator, out device)) return false;

                    Guid iid = typeof(IAudioEndpointVolume).GUID;
                    object obj;
                    int hr = device.Activate(ref iid, 23 /*CLSCTX_ALL*/, IntPtr.Zero, out obj);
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
                    Release(endpoint, device, enumerator);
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
                    if (!TryGetEndpoint(enumerator, out device)) return false;

                    Guid iid = typeof(IAudioEndpointVolume).GUID;
                    object obj;
                    int hr = device.Activate(ref iid, 23 /*CLSCTX_ALL*/, IntPtr.Zero, out obj);
                    if (hr != 0 || obj == null)
                    {
                        Log.Warn("MicrophoneController: Activate failed hr=0x" + hr.ToString("X8"));
                        return false;
                    }
                    endpoint = (IAudioEndpointVolume)obj;

                    bool m;
                    hr = endpoint.GetMute(out m);
                    if (hr < 0)
                    {
                        Log.Warn("MicrophoneController: GetMute failed hr=0x" + hr.ToString("X8"));
                        return false;
                    }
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
                    Release(endpoint, device, enumerator);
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
                    if (!TryGetEndpoint(enumerator, out device)) return false;

                    Guid iid = typeof(IAudioEndpointVolume).GUID;
                    object obj;
                    int hr = device.Activate(ref iid, 23 /*CLSCTX_ALL*/, IntPtr.Zero, out obj);
                    if (hr != 0 || obj == null)
                    {
                        Log.Warn("MicrophoneController: Activate failed hr=0x" + hr.ToString("X8"));
                        return false;
                    }
                    endpoint = (IAudioEndpointVolume)obj;

                    Guid ctx = Guid.Empty;
                    hr = endpoint.SetMute(muted, ref ctx);
                    if (hr < 0)
                    {
                        Log.Warn("MicrophoneController: SetMute failed hr=0x" + hr.ToString("X8"));
                        return false;
                    }
                    return true;
                }
                catch (Exception ex)
                {
                    Log.Warn("MicrophoneController.SetMuted: " + ex.Message);
                    return false;
                }
                finally
                {
                    Release(endpoint, device, enumerator);
                }
            }
        }

        /// <summary>
        /// Picks the default communications capture endpoint and falls back to the default
        /// console capture endpoint when the communications role has none.
        /// </summary>
        private static bool TryGetEndpoint(IMMDeviceEnumerator enumerator, out IMMDevice device)
        {
            device = null;
            int hr = enumerator.GetDefaultAudioEndpoint(EcCapture, EcCommunications, out device);
            if (hr == 0 && device != null) return true;

            if (device != null)
            {
                try { Marshal.ReleaseComObject(device); } catch { }
                device = null;
            }
            hr = enumerator.GetDefaultAudioEndpoint(EcCapture, EcConsole, out device);
            if (hr == 0 && device != null) return true;

            if (device != null)
            {
                try { Marshal.ReleaseComObject(device); } catch { }
                device = null;
            }
            Log.Warn("MicrophoneController: no default capture endpoint hr=0x" + hr.ToString("X8"));
            return false;
        }

        private static void Release(object endpoint, object device, object enumerator)
        {
            if (endpoint != null) { try { Marshal.ReleaseComObject(endpoint); } catch { } }
            if (device != null) { try { Marshal.ReleaseComObject(device); } catch { } }
            if (enumerator != null) { try { Marshal.ReleaseComObject(enumerator); } catch { } }
        }
    }
}
