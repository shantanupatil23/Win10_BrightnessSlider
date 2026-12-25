using System;
using System.Collections.Generic;
using System.Linq;

namespace Win10_BrightnessSlider
{
    public static class LuxCurveMapper
    {
        public static double MapLuxToBrightness(double lux, AutoBrightnessSettings settings)
        {
            if (settings == null)
                settings = new AutoBrightnessSettings();

            double clampedLux = double.IsNaN(lux) || double.IsInfinity(lux)
                ? 0.0
                : Math.Max(0.0, Math.Min(100000.0, lux));

            var rawPoints = (settings.CurvePoints != null && settings.CurvePoints.Count > 0)
                ? settings.CurvePoints
                : AutoBrightnessSettings.CreateDefaultCurvePoints();

            // Sort by lux and collapse duplicate lux entries (keeping the latest defined brightness).
            var sorted = new List<LuxCurvePoint>();
            foreach (var pt in rawPoints
                .Where(p => p != null && !double.IsNaN(p.Lux) && !double.IsInfinity(p.Lux))
                .OrderBy(p => p.Lux))
            {
                double ptLux = Math.Max(0.0, pt.Lux);
                int ptBri = Math.Max(0, Math.Min(100, pt.Brightness));
                if (sorted.Count > 0 && Math.Abs(sorted[sorted.Count - 1].Lux - ptLux) < 1e-9)
                {
                    sorted[sorted.Count - 1] = new LuxCurvePoint(ptLux, ptBri);
                }
                else
                {
                    sorted.Add(new LuxCurvePoint(ptLux, ptBri));
                }
            }

            if (sorted.Count == 0)
            {
                return ClampToBounds(50.0, settings);
            }

            if (sorted.Count == 1 || clampedLux <= sorted[0].Lux)
            {
                return ClampToBounds(sorted[0].Brightness, settings);
            }

            if (clampedLux >= sorted[sorted.Count - 1].Lux)
            {
                return ClampToBounds(sorted[sorted.Count - 1].Brightness, settings);
            }

            // Interpolate smoothly in log10(lux + 1) space to match human visual perception.
            double logLux = Math.Log10(clampedLux + 1.0);
            for (int i = 0; i < sorted.Count - 1; i++)
            {
                var p0 = sorted[i];
                var p1 = sorted[i + 1];
                if (clampedLux >= p0.Lux && clampedLux <= p1.Lux)
                {
                    double log0 = Math.Log10(p0.Lux + 1.0);
                    double log1 = Math.Log10(p1.Lux + 1.0);
                    double span = log1 - log0;
                    double t = span > 1e-9 ? (logLux - log0) / span : 0.0;
                    double mapped = p0.Brightness + t * (p1.Brightness - p0.Brightness);
                    return ClampToBounds(mapped, settings);
                }
            }

            return ClampToBounds(sorted[sorted.Count - 1].Brightness, settings);
        }

        private static double ClampToBounds(double brightness, AutoBrightnessSettings settings)
        {
            int minBri = Math.Max(0, Math.Min(100, settings.MinBrightness));
            int maxBri = Math.Max(0, Math.Min(100, settings.MaxBrightness));
            if (minBri > maxBri)
            {
                int tmp = minBri;
                minBri = maxBri;
                maxBri = tmp;
            }
            return Math.Max(minBri, Math.Min(maxBri, brightness));
        }
    }
}
