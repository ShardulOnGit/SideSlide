using System;

namespace SideSlide
{
    /// <summary>Callbacks from the top-strip action picker. Invoked on the touchpad reader thread.</summary>
    internal interface ITopActionSink
    {
        void OnPickerOpened(int index);
        void OnPickerSelectionChanged(int index);
        void OnPickerCommitted(int index);
        void OnPickerCancelled();
    }

    internal sealed class TopActionSettings
    {
        /// <summary>Number of slots in the picker (the pad is split into this many columns).</summary>
        public int SlotCount = 5;

        /// <summary>Fraction of pad height at the very top that belongs to the picker strip.</summary>
        public double BandHeight = 0.18;

        /// <summary>Horizontal travel (fraction of pad width) before the picker HUD opens.</summary>
        public double OpenDistance = 0.05;

        /// <summary>Horizontal travel must exceed vertical travel by this factor before opening.</summary>
        public double HorizontalBias = 1.2;

        /// <summary>
        /// How far below the strip (fraction of pad height) the finger may drift before the
        /// gesture is treated as cancelled.
        /// </summary>
        public double CancelDrop = 0.18;

        /// <summary>Half-width of the dead band around each slot boundary (fraction of pad width).</summary>
        public double Hysteresis = 0.025;
    }

    /// <summary>
    /// Pure, UI-free state machine for the top-strip action picker.
    ///
    /// A single finger that starts in the top band and swipes horizontally opens the picker.
    /// While open, the finger's absolute X position selects one of the slots (left to right),
    /// with a small hysteresis band around each boundary. Lifting the finger commits the
    /// highlighted slot. A second finger, a different contact id, a large downward drift, or
    /// a reset cancels without committing.
    ///
    /// While OwnsGesture is true, the owner must not feed those frames to the edge-slider
    /// engine, and the pad must be fully released (empty frame) before anything else starts.
    /// </summary>
    internal sealed class TopActionEngine
    {
        private enum State
        {
            Idle,
            Candidate,
            Open,
            Suppressed
        }

        private readonly TopActionSettings _settings;
        private readonly ITopActionSink _sink;

        private State _state = State.Idle;
        private int _id;
        private double _startX;
        private double _startY;
        private int _selected = -1;
        // Contact id seen in Idle below the band: it must lift before a picker can start, so a
        // touch that began on the rest of the pad and drifts up into the strip is not adopted.
        private int _blockedId = -1;

        public TopActionEngine(TopActionSettings settings, ITopActionSink sink)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            if (sink == null) throw new ArgumentNullException("sink");
            _settings = settings;
            _sink = sink;
        }

        /// <summary>True while the picker owns the current touch sequence (candidate, open, or suppressed).</summary>
        public bool OwnsGesture { get { return _state != State.Idle; } }

        /// <summary>True while the picker HUD is open on screen.</summary>
        public bool IsOpen { get { return _state == State.Open; } }

        /// <summary>Currently highlighted slot, or -1 when the picker is not open.</summary>
        public int SelectedIndex { get { return _selected; } }

        /// <summary>Aborts any in-progress gesture and returns to idle (e.g. on config reload).</summary>
        public void Reset()
        {
            bool wasOpen = _state == State.Open;
            _state = State.Idle;
            _selected = -1;
            _blockedId = -1;
            if (wasOpen) _sink.OnPickerCancelled();
        }

        /// <summary>
        /// Safety timeout: cancels an open picker and ignores touches until all fingers lift.
        /// </summary>
        public void CancelAndSuppress()
        {
            bool wasOpen = _state == State.Open;
            _state = State.Suppressed;
            _selected = -1;
            if (wasOpen) _sink.OnPickerCancelled();
        }

        public void Process(TouchContact[] frame, int count)
        {
            if (frame == null || count <= 0)
            {
                // Every finger is up: committing an open picker is the lift-to-run step.
                int committed = _state == State.Open ? _selected : -1;
                _state = State.Idle;
                _selected = -1;
                _blockedId = -1;
                if (committed >= 0) _sink.OnPickerCommitted(committed);
                return;
            }

            if (count > 1)
            {
                CancelForMultiFinger();
                return;
            }

            TouchContact c = frame[0];
            double dropLimit = _settings.BandHeight + _settings.CancelDrop;

            switch (_state)
            {
                case State.Idle:
                    if (c.Id == _blockedId) return;
                    if (c.Y <= _settings.BandHeight)
                    {
                        _state = State.Candidate;
                        _id = c.Id;
                        _startX = c.X;
                        _startY = c.Y;
                        _selected = -1;
                    }
                    else
                    {
                        _blockedId = c.Id;
                    }
                    return;

                case State.Candidate:
                {
                    if (c.Id != _id || c.Y > dropLimit)
                    {
                        _state = State.Suppressed;
                        return;
                    }
                    double adx = Math.Abs(c.X - _startX);
                    double ady = Math.Abs(c.Y - _startY);
                    // Small epsilon so exact-threshold travel (e.g. 0.95 -> 0.90) is not lost
                    // to binary floating-point rounding.
                    if (adx >= _settings.OpenDistance - 1e-9 && adx >= ady * _settings.HorizontalBias)
                    {
                        _selected = SlotFor(c.X, -1);
                        _state = State.Open;
                        _sink.OnPickerOpened(_selected);
                    }
                    return;
                }

                case State.Open:
                {
                    if (c.Id != _id || c.Y > dropLimit)
                    {
                        _state = State.Suppressed;
                        _selected = -1;
                        _sink.OnPickerCancelled();
                        return;
                    }
                    int slot = SlotFor(c.X, _selected);
                    if (slot != _selected)
                    {
                        _selected = slot;
                        _sink.OnPickerSelectionChanged(slot);
                    }
                    return;
                }

                case State.Suppressed:
                    return;
            }
        }

        private void CancelForMultiFinger()
        {
            bool wasOpen = _state == State.Open;
            _state = State.Suppressed;
            _selected = -1;
            if (wasOpen) _sink.OnPickerCancelled();
        }

        /// <summary>
        /// Maps a normalized X coordinate to a slot. When <paramref name="current"/> is a
        /// valid slot, switching away from it requires crossing a boundary by Hysteresis,
        /// so a finger resting on a boundary does not flicker between two slots.
        /// </summary>
        private int SlotFor(double x, int current)
        {
            int n = _settings.SlotCount;
            if (n < 1) n = 1;
            if (x < 0.0) x = 0.0;
            else if (x > 1.0) x = 1.0;

            double step = 1.0 / n;
            int slot = (int)(x * n);
            if (slot >= n) slot = n - 1;
            if (slot < 0) slot = 0;

            if (current >= 0 && slot != current)
            {
                double h = _settings.Hysteresis;
                if (slot > current && x < (current + 1) * step + h) slot = current;
                else if (slot < current && x > current * step - h) slot = current;
            }
            return slot;
        }
    }
}
