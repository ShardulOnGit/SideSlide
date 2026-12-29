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
        private int _lastPinTick;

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
            if (_pinning) _lastPinTick = Environment.TickCount;
            // High-resolution monotonic clock so adaptive fine control sees steady finger speeds.
            _engine.Process(frame, count, _clock.Elapsed.TotalMilliseconds);
        }

        /// <summary>
        /// Safety net for the cursor clip: if touch frames stop arriving while the pointer is
        /// pinned (e.g. a lost finger-up report or a touchpad that stopped reporting), release
        /// the clip so the mouse can never stay confined to a 1x1 point. Called by the watchdog.
        /// </summary>
        public void ReleasePinIfStale(int maxAgeMs)
        {
            if (!_pinning) return;
            if (unchecked(Environment.TickCount - _lastPinTick) < maxAgeMs) return;
            Log.Warn("GestureController: cursor pin timed out, releasing clip");
            EndPin();
            _active = ActiveControl.None;
        }

        /// <summary>Abort any in-progress gesture (e.g. on reload or shutdown).</summary>
        public void Reset()
        {
            EndPin();
            _active = ActiveControl.None;
            _engine.Reset();
        }

        public void OnSliderStarted(PadSide side)
        {
            _active = ActiveControl.None;
            EndPin();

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
            {
                NativeMethods.RECT clip = new NativeMethods.RECT();
                clip.Left = _pinned.X;
                clip.Top = _pinned.Y;
                clip.Right = _pinned.X + 1;
                clip.Bottom = _pinned.Y + 1;
                _pinning = NativeMethods.ClipCursor(ref clip);
                if (_pinning) _lastPinTick = Environment.TickCount;
            }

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
                EndPin();
                _active = ActiveControl.None;
                return;
            }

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
            EndPin();
            _active = ActiveControl.None;
        }

        private void EndPin()
        {
            if (!_pinning) return;
            _pinning = false;
            NativeMethods.ReleaseCursorClip();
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
