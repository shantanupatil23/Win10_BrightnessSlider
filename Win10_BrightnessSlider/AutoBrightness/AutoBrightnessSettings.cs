using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;

namespace Win10_BrightnessSlider
{
    public class LuxCurvePoint
    {
        public double Lux { get; set; }
        public int Brightness { get; set; }

        public LuxCurvePoint() { }

        public LuxCurvePoint(double lux, int brightness)
        {
            Lux = lux;
            Brightness = brightness;
        }
    }

    public class AutoBrightnessSettings
    {
        public const int DefaultPort = 8766;
        public const string BindModeTailscaleAndLocalhost = "TailscaleAndLocalhost";
        public const string BindModeLocalhostOnly = "LocalhostOnly";
        public const string BindModeAllInterfaces = "AllInterfaces";

        /// <summary>
        /// Enables the local/Tailscale HTTP receiver and auto-brightness processing.
        /// </summary>
        public bool Enabled { get; set; } = false;

        /// <summary>
        /// TCP port for the HTTP receiver (default 8766 to avoid colliding with activity-tracker on 8765).
        /// </summary>
        public int Port { get; set; } = DefaultPort;

        /// <summary>
        /// Which local interface(s) the HTTP receiver binds to:
        /// "TailscaleAndLocalhost" (default), "LocalhostOnly", or "AllInterfaces".
        /// </summary>
        public string BindMode { get; set; } = BindModeTailscaleAndLocalhost;

        /// <summary>
        /// Shared bearer token required by authenticated endpoints (auto-generated if empty).
        /// </summary>
        public string SharedToken { get; set; } = "";

        /// <summary>
        /// Minimum allowed brightness output (0-100).
        /// </summary>
        public int MinBrightness { get; set; } = 10;

        /// <summary>
        /// Maximum allowed brightness output (0-100).
        /// </summary>
        public int MaxBrightness { get; set; } = 100;

        /// <summary>
        /// Exponential moving average smoothing factor (0.05-1.0). Lower = smoother, slower response.
        /// </summary>
        public double EmaAlpha { get; set; } = 0.35;

        /// <summary>
        /// Minimum percentage-point change required before writing a new brightness level (hysteresis/deadband).
        /// </summary>
        public int DeadbandPercent { get; set; } = 4;

        /// <summary>
        /// Minimum seconds between consecutive hardware brightness updates.
        /// </summary>
        public double CooldownSeconds { get; set; } = 3.0;

        /// <summary>
        /// Minutes to automatically pause auto-brightness after any manual slider/wheel adjustment (0 disables auto-pause).
        /// </summary>
        public int ManualOverridePauseMinutes { get; set; } = 0;

        /// <summary>
        /// Which monitor(s) receive auto-brightness updates: "All" (default), "Primary", or "Secondary".
        /// </summary>
        public string TargetMonitors { get; set; } = "All";

        /// <summary>
        /// Piecewise log-interpolated lux-to-brightness control points.
        /// </summary>
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public List<LuxCurvePoint> CurvePoints { get; set; } = CreateDefaultCurvePoints();

        public static List<LuxCurvePoint> CreateDefaultCurvePoints()
        {
            return new List<LuxCurvePoint>
            {
                new LuxCurvePoint(0, 10),
                new LuxCurvePoint(10, 22),
                new LuxCurvePoint(50, 38),
                new LuxCurvePoint(200, 58),
                new LuxCurvePoint(600, 76),
                new LuxCurvePoint(2000, 92),
                new LuxCurvePoint(5000, 100),
            };
        }

        public static string GenerateSecureToken()
        {
            var bytes = new byte[24];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }
            return Convert.ToBase64String(bytes)
                .Replace('+', '-')
                .Replace('/', '_')
                .TrimEnd('=');
        }

        /// <summary>
        /// Validates and clamps settings in place. Returns true if any value was repaired or initialized (e.g., token generated).
        /// </summary>
        public bool EnsureValid()
        {
            bool changed = false;

            if (Port < 1024 || Port > 65535)
            {
                Port = DefaultPort;
                changed = true;
            }

            if (string.IsNullOrWhiteSpace(BindMode) ||
                (!BindMode.Equals(BindModeTailscaleAndLocalhost, StringComparison.OrdinalIgnoreCase) &&
                 !BindMode.Equals(BindModeLocalhostOnly, StringComparison.OrdinalIgnoreCase) &&
                 !BindMode.Equals(BindModeAllInterfaces, StringComparison.OrdinalIgnoreCase)))
            {
                BindMode = BindModeTailscaleAndLocalhost;
                changed = true;
            }

            if (string.IsNullOrWhiteSpace(SharedToken))
            {
                SharedToken = GenerateSecureToken();
                changed = true;
            }

            int clampedMin = ClampInt(MinBrightness, 0, 100);
            int clampedMax = ClampInt(MaxBrightness, 0, 100);
            if (clampedMin > clampedMax)
            {
                int tmp = clampedMin;
                clampedMin = clampedMax;
                clampedMax = tmp;
            }
            if (clampedMin != MinBrightness || clampedMax != MaxBrightness)
            {
                MinBrightness = clampedMin;
                MaxBrightness = clampedMax;
                changed = true;
            }

            double clampedAlpha = double.IsNaN(EmaAlpha) || double.IsInfinity(EmaAlpha)
                ? 0.35
                : Math.Max(0.05, Math.Min(1.0, EmaAlpha));
            if (double.IsNaN(EmaAlpha) || double.IsInfinity(EmaAlpha) || Math.Abs(clampedAlpha - EmaAlpha) > 1e-9)
            {
                EmaAlpha = clampedAlpha;
                changed = true;
            }

            int clampedDeadband = ClampInt(DeadbandPercent, 0, 50);
            if (clampedDeadband != DeadbandPercent)
            {
                DeadbandPercent = clampedDeadband;
                changed = true;
            }

            double clampedCooldown = double.IsNaN(CooldownSeconds) || double.IsInfinity(CooldownSeconds)
                ? 3.0
                : Math.Max(0.0, Math.Min(300.0, CooldownSeconds));
            if (double.IsNaN(CooldownSeconds) || double.IsInfinity(CooldownSeconds) || Math.Abs(clampedCooldown - CooldownSeconds) > 1e-9)
            {
                CooldownSeconds = clampedCooldown;
                changed = true;
            }

            int clampedPause = ClampInt(ManualOverridePauseMinutes, 0, 720);
            if (clampedPause != ManualOverridePauseMinutes)
            {
                ManualOverridePauseMinutes = clampedPause;
                changed = true;
            }

            if (string.IsNullOrWhiteSpace(TargetMonitors) ||
                (!TargetMonitors.Equals("All", StringComparison.OrdinalIgnoreCase) &&
                 !TargetMonitors.Equals("Primary", StringComparison.OrdinalIgnoreCase) &&
                 !TargetMonitors.Equals("Secondary", StringComparison.OrdinalIgnoreCase)))
            {
                TargetMonitors = "All";
                changed = true;
            }

            if (CurvePoints == null || CurvePoints.Count < 2)
            {
                CurvePoints = CreateDefaultCurvePoints();
                changed = true;
            }
            else
            {
                var cleaned = CurvePoints
                    .Where(p => p != null && !double.IsNaN(p.Lux) && !double.IsInfinity(p.Lux))
                    .Select(p => new LuxCurvePoint(
                        Math.Max(0.0, Math.Min(100000.0, p.Lux)),
                        ClampInt(p.Brightness, 0, 100)))
                    .OrderBy(p => p.Lux)
                    .ToList();

                if (cleaned.Count < 2)
                {
                    CurvePoints = CreateDefaultCurvePoints();
                    changed = true;
                }
                else
                {
                    if (cleaned.Count != CurvePoints.Count)
                    {
                        changed = true;
                    }
                    else
                    {
                        for (int i = 0; i < cleaned.Count; i++)
                        {
                            var orig = CurvePoints[i];
                            if (orig == null ||
                                Math.Abs(orig.Lux - cleaned[i].Lux) > 1e-9 ||
                                orig.Brightness != cleaned[i].Brightness)
                            {
                                changed = true;
                                break;
                            }
                        }
                    }

                    CurvePoints = cleaned;
                }
            }

            return changed;
        }

        public AutoBrightnessSettings Clone()
        {
            return new AutoBrightnessSettings
            {
                Enabled = Enabled,
                Port = Port,
                BindMode = BindMode,
                SharedToken = SharedToken,
                MinBrightness = MinBrightness,
                MaxBrightness = MaxBrightness,
                EmaAlpha = EmaAlpha,
                DeadbandPercent = DeadbandPercent,
                CooldownSeconds = CooldownSeconds,
                ManualOverridePauseMinutes = ManualOverridePauseMinutes,
                TargetMonitors = TargetMonitors,
                CurvePoints = CurvePoints != null
                    ? CurvePoints.Select(p => new LuxCurvePoint(p.Lux, p.Brightness)).ToList()
                    : CreateDefaultCurvePoints(),
            };
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
