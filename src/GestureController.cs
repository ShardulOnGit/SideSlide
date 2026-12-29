using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace SideSlide
{
    /// <summary>
    /// Connects the gesture state machines (reader thread) to the volume/brightness
    /// controllers, the top-strip action picker and the OSD (UI thread). Also implements
    /// cursor pinning so the pointer does not wander during a slider or picker gesture.
    /// </summary>
    internal sealed class GestureController : IGestureSink, ITopActionSink
    {
        private const int PickerOpShow = 1;
        private const int PickerOpSelect = 2;
        private const int PickerOpCancel = 3;
        private const int PickerOpCommit = 4;

        private static readonly Color BrightnessAccent = Color.FromArgb(255, 190, 60);
        private static readonly Color VolumeAccent = Color.FromArgb(90, 170, 255);

        private enum ActiveControl { None, Volume, Brightness }

        private readonly AppConfig _config;
        private readonly GestureEngine _engine;
        private readonly TopActionEngine _top;
        private readonly VolumeController _volume;
        private readonly BrightnessController _brightness;
        private readonly Control _ui; // OSD form, used only for BeginInvoke from this thread
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        // Guards both state machines: the reader thread feeds frames while the UI thread
        // can reset them (config reload, shutdown, watchdog safety timeouts).
        private readonly object _gate = new object();

        private ActiveControl _active;
        private bool _pinning;
        private NativeMethods.POINT _pinned;
        private int _lastPinTick;
        private int _lastFrameTick;

        // UI thread only: action keys shown by the currently open picker.
        private string[] _pickerKeys;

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
            _top = new TopActionEngine(new TopActionSettings(), this);
        }

        /// <summary>Entry point for each touchpad frame (reader thread).</summary>
        public void OnFrame(TouchContact[] frame, int count)
        {
            lock (_gate)
            {
                int now = Environment.TickCount;
                _lastFrameTick = now;
                if (_pinning) _lastPinTick = now;

                // The top strip owns a touch from the moment a single finger lands in it, and
                // the picker's own suppression wins until the pad is fully released. Frames are
                // offered to it only while no edge slider is already tracking the contact.
                // Fully-released frames are always offered too: the edge slider engine may still
                // be holding the contact as a candidate on that same frame, and the picker needs
                // the release to clear its own per-contact state for the next touch.
                if (_config.Enabled && _config.TopActionsEnabled)
                {
                    if (count <= 0)
                    {
                        bool pickerOwned = _top.OwnsGesture;
                        _top.Process(frame, 0);
                        if (pickerOwned) return;
                    }
                    else if (_top.OwnsGesture || (!_engine.IsActive && !_engine.HasCandidate))
                    {
                        _top.Process(frame, count);
                        if (_top.OwnsGesture) return;
                    }
                }
                else if (_top.OwnsGesture)
                {
                    _top.Reset();
                }

                // High-resolution monotonic clock so adaptive fine control sees steady finger speeds.
                _engine.Process(frame, count, _clock.Elapsed.TotalMilliseconds);
            }
        }

        /// <summary>
        /// Safety net for the cursor clip and the action picker: if touch frames stop arriving
        /// while the pointer is pinned or the picker HUD is open (e.g. a lost finger-up report
        /// or a touchpad that stopped reporting), release the clip and dismiss the HUD so the
        /// mouse can never stay confined and the HUD never gets stuck on screen.
        /// Called by the watchdog on the UI thread.
        /// </summary>
        public void ReleasePinIfStale(int maxAgeMs)
        {
            lock (_gate)
            {
                int now = Environment.TickCount;
                if (_pinning && unchecked(now - _lastPinTick) >= maxAgeMs)
                {
                    Log.Warn("GestureController: cursor pin timed out, releasing clip");
                    EndPin();
                    _active = ActiveControl.None;
                }
                if (_top.IsOpen && unchecked(now - _lastFrameTick) >= maxAgeMs)
                {
                    Log.Warn("GestureController: action picker timed out, dismissing");
                    _top.CancelAndSuppress(); // fires OnPickerCancelled: releases clip + closes HUD
                }
            }
        }

        /// <summary>Abort any in-progress gesture (e.g. on reload or shutdown).</summary>
        public void Reset()
        {
            lock (_gate)
            {
                _top.Reset();
                EndPin();
                _active = ActiveControl.None;
                _engine.Reset();
            }
        }

        // ---- Edge slider callbacks (reader thread, under _gate) ----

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

            BeginPin();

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

        // ---- Top-strip picker callbacks (reader thread, under _gate) ----

        public void OnPickerOpened(int index)
        {
            BeginPin();
            PostPickerUi(PickerOpShow, index);
        }

        public void OnPickerSelectionChanged(int index)
        {
            PostPickerUi(PickerOpSelect, index);
        }

        public void OnPickerCommitted(int index)
        {
            EndPin();
            PostPickerUi(PickerOpCommit, index);
        }

        public void OnPickerCancelled()
        {
            EndPin();
            PostPickerUi(PickerOpCancel, 0);
        }

        // ---- Cursor pinning ----

        private void BeginPin()
        {
            if (!_config.PinCursor) return;
            if (!NativeMethods.GetCursorPos(out _pinned)) return;
            NativeMethods.RECT clip = new NativeMethods.RECT();
            clip.Left = _pinned.X;
            clip.Top = _pinned.Y;
            clip.Right = _pinned.X + 1;
            clip.Bottom = _pinned.Y + 1;
            _pinning = NativeMethods.ClipCursor(ref clip);
            if (_pinning) _lastPinTick = Environment.TickCount;
        }

        private void EndPin()
        {
            if (!_pinning) return;
            _pinning = false;
            NativeMethods.ReleaseCursorClip();
        }

        // ---- OSD updates ----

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

        // ---- Top-strip picker UI marshaling ----

        private void PostPickerUi(int op, int index)
        {
            try
            {
                if (_ui.IsHandleCreated)
                    _ui.BeginInvoke(new Action<int, int>(OnPickerUi), op, index);
            }
            catch (Exception ex)
            {
                Log.Warn("GestureController.PostPickerUi: " + ex.Message);
            }
        }

        /// <summary>Runs on the UI thread; BeginInvoke keeps show/select/commit/cancel in order.</summary>
        private void OnPickerUi(int op, int index)
        {
            try
            {
                OsdForm osd = _ui as OsdForm;
                if (osd == null || osd.IsDisposed) return;
                switch (op)
                {
                    case PickerOpShow:
                    {
                        string[] keys = new string[]
                        {
                            _config.TopActionAt(0),
                            _config.TopActionAt(1),
                            _config.TopActionAt(2),
                            _config.TopActionAt(3),
                            _config.TopActionAt(4)
                        };
                        _pickerKeys = keys;
                        osd.ShowPicker(keys, index);
                        Log.Info("Action picker opened, slot=" + index);
                        break;
                    }
                    case PickerOpSelect:
                        osd.SetPickerSelection(index);
                        break;
                    case PickerOpCancel:
                        _pickerKeys = null;
                        osd.ClosePicker();
                        Log.Info("Action picker cancelled");
                        break;
                    case PickerOpCommit:
                    {
                        string[] keys = _pickerKeys;
                        _pickerKeys = null;
                        osd.ClosePicker();
                        string key = null;
                        if (keys != null && index >= 0 && index < keys.Length) key = keys[index];
                        key = QuickActions.Normalize(key, QuickActions.None);
                        Log.Info("Action picker committed, slot=" + index + " action=" + key);
                        if (key == QuickActions.None) return;
                        // Never run key chords or COM calls on the UI thread.
                        ThreadPool.QueueUserWorkItem(RunQuickAction, key);
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("GestureController.OnPickerUi: " + ex.Message);
            }
        }

        private void RunQuickAction(object state)
        {
            string key = state as string;
            if (key == null) return;
            try
            {
                // Let the HUD disappear before a key chord (Snipping Tool overlay, paste, ...) lands.
                Thread.Sleep(35);
                string toast = QuickActions.Execute(key, _volume);
                if (!string.IsNullOrEmpty(toast))
                {
                    string glyph = QuickActions.Glyph(key);
                    if (_ui.IsHandleCreated)
                        _ui.BeginInvoke(new Action<string, string>(ShowToastUi), toast, glyph);
                }
            }
            catch (Exception ex)
            {
                Log.Warn("GestureController.RunQuickAction: " + ex.Message);
            }
        }

        private void ShowToastUi(string text, string glyph)
        {
            try
            {
                OsdForm osd = _ui as OsdForm;
                if (osd != null && !osd.IsDisposed) osd.ShowToast(text, glyph);
            }
            catch (Exception ex)
            {
                Log.Warn("GestureController.ShowToastUi: " + ex.Message);
            }
        }
    }
}
