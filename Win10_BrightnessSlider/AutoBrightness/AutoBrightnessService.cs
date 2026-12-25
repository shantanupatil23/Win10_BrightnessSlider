using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace Win10_BrightnessSlider
{
    /// <summary>
    /// Coordinates Settings_json persistence, AutoBrightnessEngine evaluation,
    /// the local/Tailscale HTTP receiver, and coalesced monitor brightness writes.
    /// </summary>
    public sealed class AutoBrightnessService : IDisposable
    {
        private readonly object _applyLock = new object();
        private readonly Action<int, string> _applyBrightnessToMonitors;
        private readonly Func<List<MonitorStatusInfo>> _getMonitors;
        private readonly Action _onStateChanged;

        private readonly AutoBrightnessEngine _engine;
        private readonly AutoBrightnessHttpServer _server;

        private int? _pendingBrightness;
        private string _pendingTargetMonitors;
        private bool _applyWorkerRunning;
        private volatile bool _isApplyingAutoBrightness;
        private bool _disposed;

        public AutoBrightnessService(
            Action<int, string> applyBrightnessToMonitors,
            Func<List<MonitorStatusInfo>> getMonitors = null,
            Action onStateChanged = null)
        {
            _applyBrightnessToMonitors = applyBrightnessToMonitors ?? throw new ArgumentNullException(nameof(applyBrightnessToMonitors));
            _getMonitors = getMonitors ?? (() => new List<MonitorStatusInfo>());
            _onStateChanged = onStateChanged;

            var initial = LoadAndEnsureSettings();
            _engine = new AutoBrightnessEngine(initial);
            _server = new AutoBrightnessHttpServer(
                getToken: () => _engine.GetSettingsSnapshot().SharedToken,
                onLuxReceived: HandleLuxReceived,
                getStatus: () => _engine.GetStatus(),
                getSettings: () => _engine.GetSettingsSnapshot(),
                onSettingsUpdated: UpdateSettingsFromApi,
                onPauseChanged: paused =>
                {
                    _engine.SetManualPause(paused);
                    _onStateChanged?.Invoke();
                },
                getMonitors: _getMonitors);

            if (initial.Enabled)
            {
                StartServerForSettings(initial);
            }
        }

        public bool IsApplyingAutoBrightness => _isApplyingAutoBrightness;

        public AutoBrightnessSettings CurrentSettings => _engine.GetSettingsSnapshot();

        public AutoBrightnessStatus CurrentStatus => _engine.GetStatus();

        public List<IPEndPoint> BoundEndPoints => _server.BoundEndPoints;

        public bool IsServerRunning => _server.IsRunning;

        public string GetLocalWebUiUrl()
        {
            var cfg = CurrentSettings;
            var loopbackEp = _server.BoundEndPoints.FirstOrDefault(ep => IPAddress.IsLoopback(ep.Address));
            int port = loopbackEp?.Port ?? cfg.Port;
            return $"http://127.0.0.1:{port}/#token={Uri.EscapeDataString(cfg.SharedToken)}";
        }

        public string GetPreferredTailscaleUrl()
        {
            var cfg = CurrentSettings;
            var tsEp = _server.BoundEndPoints.FirstOrDefault(ep => TailscaleNetworkHelper.IsTailscaleIpv4(ep.Address));
            if (tsEp != null)
                return $"http://{tsEp.Address}:{tsEp.Port}";

            var detected = TailscaleNetworkHelper.GetLocalTailscaleIpv4Addresses().FirstOrDefault();
            if (detected != null)
                return $"http://{detected}:{cfg.Port}";

            return $"http://127.0.0.1:{cfg.Port}";
        }

        public void SetEnabled(bool enabled)
        {
            var cfg = CurrentSettings;
            cfg.Enabled = enabled;
            ApplyAndPersistSettings(cfg);
        }

        /// <summary>
        /// Ensures the local Web UI server is reachable (starting localhost-only if auto-brightness is currently disabled).
        /// </summary>
        public string EnsureWebUiRunningAndGetUrl()
        {
            var cfg = CurrentSettings;
            if (!_server.IsRunning)
            {
                var addrs = cfg.Enabled
                    ? TailscaleNetworkHelper.ResolveBindAddresses(cfg.BindMode)
                    : new List<IPAddress> { IPAddress.Loopback };
                _server.Start(addrs, cfg.Port);
            }
            return GetLocalWebUiUrl();
        }

        public void SetManualPause(bool paused)
        {
            _engine.SetManualPause(paused);
            _onStateChanged?.Invoke();
        }

        public void TogglePause()
        {
            var st = _engine.GetStatus();
            if (st.ManuallyPaused || st.OverridePaused)
                _engine.ResumeAll();
            else
                _engine.SetManualPause(true);

            _onStateChanged?.Invoke();
        }

        public void NotifyManualOverride(int? newBrightness = null)
        {
            if (_isApplyingAutoBrightness)
                return;

            var st = _engine.GetStatus();
            if (!st.Enabled)
                return;

            _engine.NotifyManualOverride(newBrightness);
            _onStateChanged?.Invoke();
        }

        public void RefreshNetworkBindings()
        {
            var cfg = CurrentSettings;
            if (!cfg.Enabled)
                return;

            var desired = TailscaleNetworkHelper.ResolveBindAddresses(cfg.BindMode);
            var current = _server.BoundEndPoints.Select(ep => ep.Address).ToList();
            bool same = desired.Count == current.Count && desired.All(d => current.Contains(d));
            if (!same)
            {
                StartServerForSettings(cfg);
            }
        }

        public string BuildTrayStatusLabel()
        {
            var st = _engine.GetStatus();
            if (!st.Enabled)
                return "Status: Disabled";

            if (st.ManuallyPaused)
                return "Status: Paused (manual)";

            if (st.OverridePaused)
            {
                int mins = Math.Max(1, (int)Math.Ceiling(st.PauseRemainingSeconds / 60.0));
                return $"Status: Paused ({mins}m manual override)";
            }

            if (st.LastLux.HasValue && st.LastAppliedBrightness.HasValue)
                return $"Status: Active ({Math.Round(st.LastLux.Value)} lux -> {st.LastAppliedBrightness.Value}%)";

            return $"Status: Listening (:{CurrentSettings.Port})";
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _server.Dispose();
        }

        private AutoBrightnessEvaluation HandleLuxReceived(double lux)
        {
            var eval = _engine.EvaluateLux(lux);
            if (eval.ShouldApply && eval.AppliedBrightness.HasValue)
            {
                EnqueueBrightnessApply(eval.AppliedBrightness.Value, _engine.GetSettingsSnapshot().TargetMonitors);
            }
            _onStateChanged?.Invoke();
            return eval;
        }

        private void EnqueueBrightnessApply(int brightness, string targetMonitors)
        {
            lock (_applyLock)
            {
                _pendingBrightness = brightness;
                _pendingTargetMonitors = targetMonitors;
                if (_applyWorkerRunning)
                    return;
                _applyWorkerRunning = true;
            }

            Task.Run(() =>
            {
                while (true)
                {
                    int targetVal;
                    string targetMon;
                    lock (_applyLock)
                    {
                        if (!_pendingBrightness.HasValue)
                        {
                            _applyWorkerRunning = false;
                            return;
                        }
                        targetVal = _pendingBrightness.Value;
                        targetMon = _pendingTargetMonitors;
                        _pendingBrightness = null;
                    }

                    try
                    {
                        _isApplyingAutoBrightness = true;
                        _applyBrightnessToMonitors(targetVal, targetMon);
                    }
                    catch (Exception ex)
                    {
                        RamLogger.Log("[AutoBrightness] Failed applying brightness: " + ex.Message);
                    }
                    finally
                    {
                        _isApplyingAutoBrightness = false;
                    }
                }
            });
        }

        private AutoBrightnessSettings UpdateSettingsFromApi(AutoBrightnessSettings incoming)
        {
            var previous = CurrentSettings;
            var saved = ApplyAndPersistSettings(incoming, restartDelayedIfNeeded: true, previous: previous);
            return saved;
        }

        private AutoBrightnessSettings ApplyAndPersistSettings(
            AutoBrightnessSettings incoming,
            bool restartDelayedIfNeeded = false,
            AutoBrightnessSettings previous = null)
        {
            var prev = previous ?? CurrentSettings;
            var next = (incoming ?? new AutoBrightnessSettings()).Clone();
            next.EnsureValid();

            Settings_json.Update(st =>
            {
                st.AutoBrightness = next.Clone();
            });

            _engine.UpdateSettings(next);

            bool bindingChanged =
                prev.Enabled != next.Enabled ||
                prev.Port != next.Port ||
                !string.Equals(prev.BindMode, next.BindMode, StringComparison.OrdinalIgnoreCase);

            if (bindingChanged)
            {
                Action rebind = () =>
                {
                    if (_disposed) return;
                    if (next.Enabled)
                        StartServerForSettings(next);
                    else
                        _server.Stop();
                };

                if (restartDelayedIfNeeded)
                {
                    // Let the HTTP response flush before rebinding ports/interfaces.
                    Task.Run(async () =>
                    {
                        await Task.Delay(250).ConfigureAwait(false);
                        rebind();
                    });
                }
                else
                {
                    rebind();
                }
            }

            _onStateChanged?.Invoke();
            return next;
        }

        private void StartServerForSettings(AutoBrightnessSettings cfg)
        {
            var bindAddresses = TailscaleNetworkHelper.ResolveBindAddresses(cfg.BindMode);
            _server.Start(bindAddresses, cfg.Port);
        }

        private static AutoBrightnessSettings LoadAndEnsureSettings()
        {
            var root = Settings_json.Get();
            bool needSave = false;
            if (root.AutoBrightness == null)
            {
                root.AutoBrightness = new AutoBrightnessSettings();
                needSave = true;
            }
            if (root.AutoBrightness.EnsureValid())
            {
                needSave = true;
            }
            if (needSave)
            {
                root.SaveTo_JsonFile();
            }
            return root.AutoBrightness.Clone();
        }
    }
}
