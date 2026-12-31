using System;
using System.Diagnostics;
using System.Windows.Threading;

namespace WindowsDynamicIsland
{
    public enum TimerSubMode { Stopwatch, Countdown }

    public class TimerManager
    {
        private readonly DispatcherTimer _tickTimer = new();
        private readonly Stopwatch _stopwatch = new();
        private TimeSpan _stopwatchBase = TimeSpan.Zero;

        private TimeSpan _timerDuration = TimeSpan.FromMinutes(5);
        private DateTime _timerStartTime;
        private TimeSpan _timerRemaining = TimeSpan.FromMinutes(5);
        private bool _isTimerRunning;

        public event EventHandler? StateChanged;
        public event EventHandler? TimerFinished;

        public TimerSubMode SubMode { get; set; } = TimerSubMode.Stopwatch;

        public bool IsStopwatchRunning => _stopwatch.IsRunning;
        public TimeSpan StopwatchElapsed => _stopwatchBase + _stopwatch.Elapsed;

        public bool IsTimerRunning => _isTimerRunning;
        public TimeSpan TimerDuration => _timerDuration;
        public TimeSpan TimerRemaining => _timerRemaining;

        public bool IsAnyActive => IsStopwatchRunning || IsTimerRunning;

        public TimerManager()
        {
            _tickTimer.Interval = TimeSpan.FromMilliseconds(100);
            _tickTimer.Tick += TickTimer_Tick;
        }

        private void TickTimer_Tick(object? sender, EventArgs e)
        {
            if (_isTimerRunning)
            {
                var elapsed = DateTime.UtcNow - _timerStartTime;
                var rem = _timerDuration - elapsed;
                if (rem <= TimeSpan.Zero)
                {
                    _timerRemaining = TimeSpan.Zero;
                    _isTimerRunning = false;
                    TimerFinished?.Invoke(this, EventArgs.Empty);
                }
                else
                {
                    _timerRemaining = rem;
                }
            }

            StateChanged?.Invoke(this, EventArgs.Empty);

            if (!IsAnyActive)
            {
                _tickTimer.Stop();
            }
        }

        #region Stopwatch Controls
        public void StartStopwatch()
        {
            _stopwatch.Start();
            if (!_tickTimer.IsEnabled) _tickTimer.Start();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void StopStopwatch()
        {
            _stopwatch.Stop();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ResetStopwatch()
        {
            _stopwatch.Reset();
            _stopwatchBase = TimeSpan.Zero;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        #endregion

        #region Timer Controls
        public void SetTimerDuration(TimeSpan duration)
        {
            _timerDuration = duration;
            _timerRemaining = duration;
            _isTimerRunning = false;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void StartTimer()
        {
            if (_timerRemaining <= TimeSpan.Zero) _timerRemaining = _timerDuration;
            _timerStartTime = DateTime.UtcNow - (_timerDuration - _timerRemaining);
            _isTimerRunning = true;
            if (!_tickTimer.IsEnabled) _tickTimer.Start();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void PauseTimer()
        {
            if (_isTimerRunning)
            {
                var elapsed = DateTime.UtcNow - _timerStartTime;
                _timerRemaining = _timerDuration - elapsed;
                if (_timerRemaining < TimeSpan.Zero) _timerRemaining = TimeSpan.Zero;
                _isTimerRunning = false;
            }
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ResetTimer()
        {
            _isTimerRunning = false;
            _timerRemaining = _timerDuration;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        #endregion
    }
}

