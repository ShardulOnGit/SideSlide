using System;

namespace SideSlide
{
    internal enum PadSide
    {
        None = 0,
        Left = 1,
        Right = 2
    }

    internal interface IGestureSink
    {
        void OnSliderStarted(PadSide side);
        void OnSliderDelta(PadSide side, double delta);
        void OnSliderEnded(PadSide side);
    }

    internal sealed class GestureSettings
    {
        /// <summary>Fraction of pad width treated as an edge slider (per side).</summary>
        public double EdgeWidth = 0.12;

        /// <summary>Vertical travel (fraction of pad height) before a slider takes over.</summary>
        public double ActivationDistance = 0.03;

        /// <summary>How far a finger may drift inward (fraction of pad width) before the gesture is abandoned.</summary>
        public double ExitMargin = 0.05;

        /// <summary>Vertical travel must exceed horizontal travel by this factor before activation.</summary>
        public double VerticalBias = 1.25;

        /// <summary>Value change (0..1) per full pad height of finger travel. Negative inverts direction.</summary>
        public double Sensitivity = 1.0;
    }

    /// <summary>
    /// Pure, UI-free gesture state machine.
    /// A single finger that starts in the left or right edge zone and moves mostly vertically
    /// becomes a continuous slider. Any second finger, lift, inward drift, or horizontal move
    /// ends/cancels the gesture.
    /// </summary>
    internal sealed class GestureEngine
    {
        private readonly GestureSettings _settings;
        private readonly IGestureSink _sink;

        private bool _active;
        private PadSide _side = PadSide.None;
        private int _activeId;
        private double _prevY;

        private bool _hasCandidate;
        private int _candidateId;
        private PadSide _candidateSide = PadSide.None;
        private double _candidateStartX;
        private double _candidateStartY;
        private bool _candidateFailed;

        private bool _suppressed;

        public GestureEngine(GestureSettings settings, IGestureSink sink)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            if (sink == null) throw new ArgumentNullException("sink");
            _settings = settings;
            _sink = sink;
        }

        public bool IsActive { get { return _active; } }
        public PadSide ActiveSide { get { return _active ? _side : PadSide.None; } }
        public bool HasCandidate { get { return _hasCandidate; } }

        /// <summary>Abort any in-progress gesture and wait for all fingers to lift.</summary>
        public void Reset()
        {
            EndActive();
            ClearCandidate();
            _suppressed = true;
        }

        public void Process(TouchContact[] frame, int count)
        {
            if (frame == null || count <= 0)
            {
                EndActive();
                ClearCandidate();
                _suppressed = false;
                return;
            }

            if (count > 1)
            {
                // Multi-finger input belongs to the OS (scroll, zoom, gestures), never our slider.
                EndActive();
                ClearCandidate();
                _suppressed = true;
                return;
            }

            TouchContact c = frame[0];

            // After a cancelled/multi-finger interaction, ignore the remaining finger(s)
            // until the pad is completely released.
            if (_suppressed) return;

            if (_active)
            {
                if (c.Id == _activeId)
                {
                    if (OutsideActiveZone(c.X))
                    {
                        EndActive();
                        ClearCandidate();
                        _suppressed = true;
                        return;
                    }

                    double deltaUp = _prevY - c.Y; // Y grows downward, so up is positive
                    _prevY = c.Y;
                    if (deltaUp != 0.0)
                    {
                        _sink.OnSliderDelta(_side, deltaUp * _settings.Sensitivity);
                    }
                    return;
                }

                // A different contact appeared without an empty frame in between.
                // End the slider and ignore everything until the pad is fully released.
                EndActive();
                ClearCandidate();
                _suppressed = true;
                return;
            }

            if (!_hasCandidate || c.Id != _candidateId)
            {
                _hasCandidate = true;
                _candidateId = c.Id;
                _candidateStartX = c.X;
                _candidateStartY = c.Y;
                _candidateSide = HitSide(c.X);
                _candidateFailed = false;
            }

            if (_candidateSide == PadSide.None || _candidateFailed) return;

            if (OutsideCandidateZone(c.X))
            {
                _candidateFailed = true;
                return;
            }

            double dx = c.X - _candidateStartX;
            double dyUp = _candidateStartY - c.Y;
            double adx = Math.Abs(dx);
            double ady = Math.Abs(dyUp);

            if (ady >= _settings.ActivationDistance && ady >= adx * _settings.VerticalBias)
            {
                _active = true;
                _side = _candidateSide;
                _activeId = c.Id;
                _prevY = c.Y;
                _hasCandidate = false;
                _sink.OnSliderStarted(_side);
            }
            else if (adx >= _settings.ActivationDistance && adx > ady)
            {
                // Clearly horizontal pointer movement in the edge zone: let the pointer work,
                // and do not hijack this contact later if it turns vertical.
                _candidateFailed = true;
            }
        }

        private PadSide HitSide(double x)
        {
            double w = _settings.EdgeWidth;
            if (x <= w) return PadSide.Left;
            if (x >= 1.0 - w) return PadSide.Right;
            return PadSide.None;
        }

        private bool OutsideCandidateZone(double x)
        {
            double w = _settings.EdgeWidth;
            double margin = _settings.ExitMargin;
            if (_candidateSide == PadSide.Left) return x > w + margin;
            if (_candidateSide == PadSide.Right) return x < 1.0 - w - margin;
            return true;
        }

        private bool OutsideActiveZone(double x)
        {
            double w = _settings.EdgeWidth;
            double margin = _settings.ExitMargin;
            if (_side == PadSide.Left) return x > w + margin;
            if (_side == PadSide.Right) return x < 1.0 - w - margin;
            return true;
        }

        private void EndActive()
        {
            if (!_active) return;
            PadSide side = _side;
            _active = false;
            _side = PadSide.None;
            _sink.OnSliderEnded(side);
        }

        private void ClearCandidate()
        {
            _hasCandidate = false;
            _candidateFailed = false;
            _candidateSide = PadSide.None;
        }
    }
}
