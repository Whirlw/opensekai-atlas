using System;
using OpenSekai.Shared.Playback;

namespace Sekai.Core.Live
{
    /// <summary>The live audio clock drives playing steps. Only rests advance on wall time.</summary>
    internal sealed class PracticePlayback : IPracticeControls
    {
        private readonly PracticePlan _plan;
        private readonly Func<double> _position;
        private readonly Action<double, bool> _jump;
        private readonly Action<double> _setRate;
        private readonly Action<double> _setBoundary;
        private readonly Action _hold;
        private readonly Action _resume;
        private readonly Action _quit;
        private readonly Action _countIn;
        private readonly double _countInSeconds;
        private double _countInLeft;
        // A clip counts in before every pass. Between two passes the old one is held for a
        // moment first, so the view can cover the jump back to the start.
        internal const double SWITCH_SECONDS = 1.35d;
        private const double SWITCH_HALF_SECONDS = SWITCH_SECONDS / 2d;
        private readonly bool _countInPasses;
        private double _switchLeft;
        private double _passStart;
        private bool _firstPass;
        private PracticeSequence _sequence;
        private bool _free;
        private bool _closed;
        private double? _nextPassStart;
        private double _rate = 1;

        public PracticePlayback(PracticePlan plan, double minimum, double maximum, Func<double> position,
            Action<double, bool> jump, Action<double> setRate, Action<double> setBoundary,
            Action hold, Action resume, Action quit, double countInSeconds = 0d, Action countIn = null)
        {
            _plan = plan;
            MinimumSeconds = minimum;
            MaximumSeconds = maximum;
            _position = position;
            _jump = jump;
            _setRate = setRate;
            _setBoundary = setBoundary;
            _hold = hold;
            _resume = resume;
            _quit = quit;
            _countInSeconds = countInSeconds;
            _countIn = countIn;
            _countInPasses = plan.Kind == PracticePlanKind.Clip && countInSeconds > 0d;
        }

        public double MinimumSeconds { get; }
        public double MaximumSeconds { get; }
        public double PositionSeconds => Math.Clamp(_position(), MinimumSeconds, MaximumSeconds);
        public bool Paused { get; private set; }
        public bool Completed { get; private set; }
        public bool Resting => !_free && _sequence?.Phase == PracticePhase.Resting;
        /// <summary>Leaving a pause counts in before the take runs; nothing is judged meanwhile.</summary>
        public bool CountingIn => _countInLeft > 0d;
        private bool Transitioning => _switchLeft > 0d;
        public bool Switching => Transitioning && !_firstPass;
        public float SwitchOpacity => (float)(Math.Min(_switchLeft, SWITCH_SECONDS - _switchLeft) / SWITCH_HALF_SECONDS);
        public bool IsPlaying => !_closed && !Paused && !Resting && !Completed && !CountingIn && !Transitioning;
        internal bool AtSegmentEnd => IsPlaying && _position() >= (_free ? MaximumSeconds : _sequence.EndSeconds);
        public double Rate => _rate;

        public void Restart()
        {
            if (_closed) return;
            Paused = false;
            _countInLeft = 0d;
            _switchLeft = 0d;
            _firstPass = true;
            _free = false;
            _nextPassStart = null;
            double start = Math.Max(_plan.StartSeconds, MinimumSeconds);
            double end = Math.Min(_plan.EndSeconds ?? MaximumSeconds, MaximumSeconds);
            Completed = end <= start;
            if (Completed)
            {
                _hold();
                return;
            }

            _sequence = new PracticeSequence(_plan.Template, start, end);
            _setBoundary(end);
            if (Resting) _jump(start, false);
            ApplyStep();
        }

        private void ApplyStep()
        {
            Completed = _sequence.Phase == PracticePhase.Completed;
            if (Completed || Resting)
            {
                _hold();
                return;
            }

            SetRate(_sequence.Speed);
            _passStart = _nextPassStart ?? _sequence.StartSeconds;
            _nextPassStart = null;
            if (!_countInPasses)
            {
                _jump(_passStart, true);
                return;
            }

            _hold();
            _switchLeft = _firstPass ? SWITCH_HALF_SECONDS : SWITCH_SECONDS;
        }

        private void BeginCountIn()
        {
            _firstPass = false;
            _countInLeft = _countInSeconds;
            _countIn?.Invoke();
        }

        public void SetRate(double speed)
        {
            if (_closed || !double.IsFinite(speed) || speed < PracticeStep.MIN_SPEED || speed > PracticeStep.MAX_SPEED) return;
            _rate = (float)speed;
            if (!_free && _sequence?.Phase == PracticePhase.Playing) _sequence.SetSpeed((float)speed);
            _setRate(_rate);
        }

        public void TogglePause()
        {
            if (_closed || Completed) return;
            Paused = !Paused;
            if (Resting) return;
            if (Paused)
            {
                // Holding again also cancels a count-in that was still running. A pause between
                // two passes lands on the next one's start, where the resume counts in.
                if (Transitioning)
                {
                    if (_switchLeft >= SWITCH_HALF_SECONDS) _jump(_passStart, false);
                    _switchLeft = 0d;
                }
                _countInLeft = 0d;
                _hold();
            }
            else if (_countInSeconds > 0d) BeginCountIn();
            else _resume();
        }

        public void Seek(double chartSeconds)
        {
            if (_closed || (!Paused && !Completed) || !double.IsFinite(chartSeconds)) return;
            double target = Math.Clamp(chartSeconds, MinimumSeconds, MaximumSeconds);
            if (_free || Completed || target < _sequence.StartSeconds || target >= _sequence.EndSeconds)
            {
                _free = true;
                _setBoundary(MaximumSeconds);
                _nextPassStart = null;
            }
            else if (Resting)
            {
                // Keep the remaining silence. Only the next audible pass starts at the cursor.
                _nextPassStart = target;
            }
            Completed = false;
            Paused = true;
            _jump(target, false);
        }

        /// <returns>True when changing steps, so the caller does not judge the old frame.</returns>
        public bool Tick(double deltaSeconds)
        {
            if (_closed || Paused || Completed) return false;
            if (Transitioning)
            {
                if (deltaSeconds <= 0d) return false;
                if (_switchLeft > SWITCH_HALF_SECONDS)
                {
                    // Render one fully covered frame before seeking and revealing the new pass.
                    _switchLeft = Math.Max(SWITCH_HALF_SECONDS, _switchLeft - deltaSeconds);
                    return false;
                }
                if (_switchLeft == SWITCH_HALF_SECONDS) _jump(_passStart, false);
                _switchLeft = Math.Max(0d, _switchLeft - deltaSeconds);
                if (!Transitioning) BeginCountIn();
                return false;
            }
            if (CountingIn)
            {
                _countInLeft -= deltaSeconds;
                if (_countInLeft > 0d) return false;
                _countInLeft = 0d;
                _resume();
                return false;
            }
            if (_free)
            {
                if (_position() < MaximumSeconds) return false;
                Completed = true;
                _hold();
                return true;
            }

            if (!_sequence.Advance(_position(), deltaSeconds)) return false;
            ApplyStep();
            return true;
        }

        public void Quit()
        {
            if (_closed) return;
            _closed = true;
            _hold();
            _quit();
        }
    }
}
