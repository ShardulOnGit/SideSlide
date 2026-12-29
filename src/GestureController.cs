using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace SideSlide
{
    /// <summary>
    /// Connects the gesture state machine (reader thread) to the volume/brightness
    /// controllers and the OSD (UI thread). Also implements cursor pinning so the
    /// pointer does not wander while sliding along a touchpad edge.
    /// </summary>
    internal sealed class GestureController : IGestureSink
    {
        private static readonly Color BrightnessAccent = Color.FromArgb(255, 190, 60);
        private static readonly Color VolumeAccent = Color.FromArgb(90, 170, 255);

        private enum ActiveControl { None, Volume, Brightness }

        private readonly AppConfig _config;
        private readonly GestureEngine _engine;
        private readonly VolumeController _volume;
        private readonly BrightnessController _brightness;
        private readonly Control _ui; // OSD form, used only for BeginInvoke from this thread
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private ActiveControl _active;
        private bool _pinning;
        private NativeMethods.POINT _pinned;

        // Latest pending OSD state, published with a single-flight BeginInvoke.
        private int _showPending;
        private volatile string _pendingTitle = "";
        private volatile int _pendingPercent;
        private volatile int _pendingArgb = BrightnessAccent.ToArgb();

        public GestureController(AppConfig config, GestureSettings settings, VolumeController volume,
            BrightnessController brightness, Control ui)
        {
            _config = config;
            _volume = volume;
            _brightness = brightness;
            _ui = ui;
            _engine = new GestureEngine(settings, this);
        }

        /// <summary>Entry point for each touchpad frame (reader thread).</summary>
        public void OnFrame(TouchContact[] frame, int count)
        {
            // High-resolution monotonic clock so adaptive fine control sees steady finger speeds.
            _engine.Process(frame, count, _clock.Elapsed.TotalMilliseconds);
        }

        /// <summary>Abort any in-progress gesture (e.g. on reload or shutdown).</summary>
        public void Reset()
        {
            _pinning = false;
            _active = ActiveControl.None;
            _engine.Reset();
        }

        public void OnSliderStarted(PadSide side)
        {
            _active = ActiveControl.None;
            _pinning = false;

            if (!_config.Enabled) return;

            PadSide targetSide = side;
            if (_config.SwapSides)
                targetSide = side == PadSide.Left ? PadSide.Right : PadSide.Left;

            if (targetSide == PadSide.Left)
            {
                if (!_brightness.Available) return;
                _active = ActiveControl.Brightness;
            }
            else
            {
                if (!_volume.Available) return;
                _active = ActiveControl.Volume;
            }

            if (_config.PinCursor && NativeMethods.GetCursorPos(out _pinned))
                _pinning = true;

            if (_active == ActiveControl.Brightness)
            {
                QueueShow(_active, _brightness.Value);
            }
            else
            {
                // Start from the device's actual level in case it was changed elsewhere
                // (keyboard keys, Windows UI) since the last gesture. Core Audio reads are cheap.
                _volume.Refresh();
                // Volume feedback uses the genuine Windows 11 OSD instead of our own.
                _volume.ShowNativeOsd();
            }
        }

        public void OnSliderDelta(PadSide side, double delta)
        {
            if (_active == ActiveControl.None) return;

            if (_config.InvertDirection) delta = -delta;

            double newValue;
            bool ok;
            if (_active == ActiveControl.Brightness)
                ok = _brightness.Adjust(delta, out newValue);
            else
                ok = _volume.Adjust(delta, out newValue);

            if (!ok)
            {
                _active = ActiveControl.None;
                return;
            }

            if (_pinning)
                NativeMethods.SetCursorPos(_pinned.X, _pinned.Y);

            if (_active == ActiveControl.Volume)
            {
                // Native Windows volume OSD, showing exactly the level we just applied.
                _volume.ShowNativeOsd();
                return;
            }

            QueueShow(_active, newValue);
        }

        public void OnSliderEnded(PadSide side)
        {
            if (_pinning)
            {
                NativeMethods.SetCursorPos(_pinned.X, _pinned.Y);
                _pinning = false;
            }
            _active = ActiveControl.None;
        }

        private void QueueShow(ActiveControl control, double value)
        {
            string title;
            Color accent;
            if (control == ActiveControl.Brightness)
            {
                title = "Brightness";
                accent = BrightnessAccent;
            }
            else if (control == ActiveControl.Volume)
            {
                title = "Volume";
                accent = VolumeAccent;
            }
            else
            {
                return;
            }

            if (value < 0.0) value = 0.0;
            if (value > 1.0) value = 1.0;

            _pendingTitle = title;
            _pendingPercent = (int)Math.Round(value * 100.0);
            _pendingArgb = accent.ToArgb();

            if (Interlocked.Exchange(ref _showPending, 1) == 0)
            {
                try
                {
                    if (_ui.IsHandleCreated)
                        _ui.BeginInvoke(new Action(FlushShow));
                    else
                        Interlocked.Exchange(ref _showPending, 0);
                }
                catch (Exception)
                {
                    Interlocked.Exchange(ref _showPending, 0);
                }
            }
        }

        private void FlushShow()
        {
            Interlocked.Exchange(ref _showPending, 0);
            string title = _pendingTitle;
            int percent = _pendingPercent;
            Color accent = Color.FromArgb(_pendingArgb);
            try
            {
                OsdForm osd = _ui as OsdForm;
                if (osd == null || osd.IsDisposed) return;
                osd.ShowLevel(title, percent / 100.0, accent);
            }
            catch (Exception ex)
            {
                Log.Warn("GestureController.FlushShow: " + ex.Message);
            }
        }
    }
}
