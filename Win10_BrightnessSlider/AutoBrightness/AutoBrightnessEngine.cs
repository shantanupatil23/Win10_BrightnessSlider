using System;

namespace Win10_BrightnessSlider
{
    public enum AutoBrightnessDecisionKind
    {
        Applied,
        IgnoredDeadband,
        IgnoredCooldown,
        PausedManualOverride,
        PausedIndefinitely,
        Disabled,
        InvalidInput,
    }

    public class AutoBrightnessEvaluation
    {
        public AutoBrightnessDecisionKind Decision { get; set; }
        public double Lux { get; set; }
        public int RawTargetBrightness { get; set; }
        public int SmoothedTargetBrightness { get; set; }
        public int? AppliedBrightness { get; set; }
        public int PauseRemainingSeconds { get; set; }
        public DateTimeOffset TimestampUtc { get; set; }

        public bool ShouldApply => Decision == AutoBrightnessDecisionKind.Applied && AppliedBrightness.HasValue;

        public string DecisionCode
        {
            get
            {
                switch (Decision)
                {
                    case AutoBrightnessDecisionKind.Applied: return "applied";
                    case AutoBrightnessDecisionKind.IgnoredDeadband: return "ignored_deadband";
                    case AutoBrightnessDecisionKind.IgnoredCooldown: return "ignored_cooldown";
                    case AutoBrightnessDecisionKind.PausedManualOverride: return "paused_manual_override";
                    case AutoBrightnessDecisionKind.PausedIndefinitely: return "paused";
                    case AutoBrightnessDecisionKind.Disabled: return "disabled";
                    default: return "invalid_input";
                }
            }
        }
    }

    public class AutoBrightnessStatus
    {
        public bool Enabled { get; set; }
        public bool ManuallyPaused { get; set; }
        public bool OverridePaused { get; set; }
        public int PauseRemainingSeconds { get; set; }
        public double? LastLux { get; set; }
        public DateTimeOffset? LastReadingUtc { get; set; }
        public int? LastRawTargetBrightness { get; set; }
        public int? SmoothedTargetBrightness { get; set; }
        public int? LastAppliedBrightness { get; set; }
        public DateTimeOffset? LastAppliedUtc { get; set; }
        public long ReadingsReceived { get; set; }
        public long UpdatesApplied { get; set; }
    }

    /// <summary>
    /// Thread-safe, pure state machine for lux-to-brightness mapping, EMA smoothing,
    /// deadband/hysteresis, cooldown throttling, and manual-override auto-pausing.
    /// </summary>
    public class AutoBrightnessEngine
    {
        private readonly object _lock = new object();
        private readonly Func<DateTimeOffset> _clock;
        private AutoBrightnessSettings _settings;

        private bool _manuallyPaused;
        private DateTimeOffset? _manualOverridePauseUntilUtc;
        private bool _hasSmoothed;
        private double _smoothedTarget;
        private double? _lastLux;
        private DateTimeOffset? _lastReadingUtc;
        private int? _lastRawTargetBrightness;
        private int? _lastAppliedBrightness;
        private DateTimeOffset? _lastAppliedUtc;
        private long _readingsReceived;
        private long _updatesApplied;

        public AutoBrightnessEngine(AutoBrightnessSettings settings, Func<DateTimeOffset> clock = null)
        {
            _clock = clock ?? (() => DateTimeOffset.UtcNow);
            _settings = (settings ?? new AutoBrightnessSettings()).Clone();
            _settings.EnsureValid();
        }

        public AutoBrightnessSettings GetSettingsSnapshot()
        {
            lock (_lock)
            {
                return _settings.Clone();
            }
        }

        public void UpdateSettings(AutoBrightnessSettings settings)
        {
            if (settings == null)
                return;

            lock (_lock)
            {
                var next = settings.Clone();
                next.EnsureValid();
                bool wasEnabled = _settings.Enabled;
                _settings = next;

                if (!next.Enabled && wasEnabled)
                {
                    _hasSmoothed = false;
                }
            }
        }

        public AutoBrightnessEvaluation EvaluateLux(double lux)
        {
            lock (_lock)
            {
                var now = _clock();

                if (double.IsNaN(lux) || double.IsInfinity(lux) || lux < 0.0)
                {
                    return new AutoBrightnessEvaluation
                    {
                        Decision = AutoBrightnessDecisionKind.InvalidInput,
                        Lux = lux,
                        TimestampUtc = now,
                    };
                }

                double clampedLux = Math.Min(100000.0, lux);
                double rawMapped = LuxCurveMapper.MapLuxToBrightness(clampedLux, _settings);
                int rawRounded = (int)Math.Round(rawMapped);

                _lastLux = clampedLux;
                _lastReadingUtc = now;
                _lastRawTargetBrightness = rawRounded;
                _readingsReceived++;

                if (!_settings.Enabled)
                {
                    return new AutoBrightnessEvaluation
                    {
                        Decision = AutoBrightnessDecisionKind.Disabled,
                        Lux = clampedLux,
                        RawTargetBrightness = rawRounded,
                        SmoothedTargetBrightness = _hasSmoothed ? (int)Math.Round(_smoothedTarget) : rawRounded,
                        AppliedBrightness = _lastAppliedBrightness,
                        TimestampUtc = now,
                    };
                }

                if (_manuallyPaused)
                {
                    return new AutoBrightnessEvaluation
                    {
                        Decision = AutoBrightnessDecisionKind.PausedIndefinitely,
                        Lux = clampedLux,
                        RawTargetBrightness = rawRounded,
                        SmoothedTargetBrightness = _hasSmoothed ? (int)Math.Round(_smoothedTarget) : rawRounded,
                        AppliedBrightness = _lastAppliedBrightness,
                        TimestampUtc = now,
                    };
                }

                int overrideRemaining = GetOverridePauseRemainingSecondsLocked(now);
                if (overrideRemaining > 0)
                {
                    return new AutoBrightnessEvaluation
                    {
                        Decision = AutoBrightnessDecisionKind.PausedManualOverride,
                        Lux = clampedLux,
                        RawTargetBrightness = rawRounded,
                        SmoothedTargetBrightness = _hasSmoothed ? (int)Math.Round(_smoothedTarget) : rawRounded,
                        AppliedBrightness = _lastAppliedBrightness,
                        PauseRemainingSeconds = overrideRemaining,
                        TimestampUtc = now,
                    };
                }

                // Clear expired manual override timestamp if present.
                if (_manualOverridePauseUntilUtc.HasValue)
                {
                    _manualOverridePauseUntilUtc = null;
                }

                // Exponential moving average smoothing.
                double alpha = _settings.EmaAlpha;
                if (!_hasSmoothed)
                {
                    _smoothedTarget = rawMapped;
                    _hasSmoothed = true;
                }
                else
                {
                    _smoothedTarget = alpha * rawMapped + (1.0 - alpha) * _smoothedTarget;
                }

                int smoothedRounded = Math.Max(0, Math.Min(100, (int)Math.Round(_smoothedTarget)));

                // Enforce cooldown interval between consecutive brightness writes.
                if (_lastAppliedUtc.HasValue && _settings.CooldownSeconds > 0.0)
                {
                    double elapsed = (now - _lastAppliedUtc.Value).TotalSeconds;
                    if (elapsed < _settings.CooldownSeconds)
                    {
                        return new AutoBrightnessEvaluation
                        {
                            Decision = AutoBrightnessDecisionKind.IgnoredCooldown,
                            Lux = clampedLux,
                            RawTargetBrightness = rawRounded,
                            SmoothedTargetBrightness = smoothedRounded,
                            AppliedBrightness = _lastAppliedBrightness,
                            TimestampUtc = now,
                        };
                    }
                }

                // Enforce deadband / hysteresis against last applied brightness.
                if (_lastAppliedBrightness.HasValue &&
                    Math.Abs(smoothedRounded - _lastAppliedBrightness.Value) < _settings.DeadbandPercent)
                {
                    return new AutoBrightnessEvaluation
                    {
                        Decision = AutoBrightnessDecisionKind.IgnoredDeadband,
                        Lux = clampedLux,
                        RawTargetBrightness = rawRounded,
                        SmoothedTargetBrightness = smoothedRounded,
                        AppliedBrightness = _lastAppliedBrightness,
                        TimestampUtc = now,
                    };
                }

                _lastAppliedBrightness = smoothedRounded;
                _lastAppliedUtc = now;
                _updatesApplied++;

                return new AutoBrightnessEvaluation
                {
                    Decision = AutoBrightnessDecisionKind.Applied,
                    Lux = clampedLux,
                    RawTargetBrightness = rawRounded,
                    SmoothedTargetBrightness = smoothedRounded,
                    AppliedBrightness = smoothedRounded,
                    TimestampUtc = now,
                };
            }
        }

        public void NotifyManualOverride(int? newBrightness = null)
        {
            lock (_lock)
            {
                var now = _clock();
                if (newBrightness.HasValue)
                {
                    int clamped = Math.Max(0, Math.Min(100, newBrightness.Value));
                    _lastAppliedBrightness = clamped;
                    _smoothedTarget = clamped;
                    _hasSmoothed = true;
                }

                if (_settings.ManualOverridePauseMinutes > 0)
                {
                    _manualOverridePauseUntilUtc = now.AddMinutes(_settings.ManualOverridePauseMinutes);
                }
            }
        }

        public void SetManualPause(bool paused)
        {
            lock (_lock)
            {
                _manuallyPaused = paused;
                if (!paused)
                {
                    // Explicit resume also clears any active manual-override countdown and cooldown.
                    _manualOverridePauseUntilUtc = null;
                    _lastAppliedUtc = null;
                    _hasSmoothed = false;
                }
            }
        }

        public void ResumeAll()
        {
            SetManualPause(false);
        }

        public AutoBrightnessStatus GetStatus()
        {
            lock (_lock)
            {
                var now = _clock();
                int overrideRemaining = GetOverridePauseRemainingSecondsLocked(now);
                return new AutoBrightnessStatus
                {
                    Enabled = _settings.Enabled,
                    ManuallyPaused = _manuallyPaused,
                    OverridePaused = overrideRemaining > 0,
                    PauseRemainingSeconds = overrideRemaining,
                    LastLux = _lastLux,
                    LastReadingUtc = _lastReadingUtc,
                    LastRawTargetBrightness = _lastRawTargetBrightness,
                    SmoothedTargetBrightness = _hasSmoothed ? (int?)Math.Round(_smoothedTarget) : null,
                    LastAppliedBrightness = _lastAppliedBrightness,
                    LastAppliedUtc = _lastAppliedUtc,
                    ReadingsReceived = _readingsReceived,
                    UpdatesApplied = _updatesApplied,
                };
            }
        }

        private int GetOverridePauseRemainingSecondsLocked(DateTimeOffset now)
        {
            if (!_manualOverridePauseUntilUtc.HasValue)
                return 0;

            double remaining = (_manualOverridePauseUntilUtc.Value - now).TotalSeconds;
            if (remaining <= 0.0)
                return 0;

            return (int)Math.Ceiling(remaining);
        }
    }
}
