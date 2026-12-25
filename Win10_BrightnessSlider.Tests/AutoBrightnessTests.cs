using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Win10_BrightnessSlider;

namespace Win10_BrightnessSlider.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static int Main(string[] args)
        {
            Run("Settings_EnsureValid_GeneratesTokenAndClampsInvalidFields", Test_SettingsEnsureValid);
            Run("Settings_EnsureValid_IsIdempotentAndDetectsCurveRepairs", Test_SettingsEnsureValidCurveAndIdempotency);
            Run("Settings_JsonSerialization_DefaultsPartialAndCurveReplacement", Test_SettingsJsonSerialization);
            Run("Settings_Clone_ProducesIndependentDeepCopy", Test_SettingsClone);
            Run("LuxCurveMapper_EndpointsAndMonotonicLogInterpolation", Test_LuxCurveMapper);
            Run("LuxCurveMapper_RespectsMinMaxClampAndUnsortedDuplicates", Test_LuxCurveMapperBounds);
            Run("LuxCurveMapper_EdgeInputs_ZeroNegativeNaNInfinityHugeAndDegenerateCurves", Test_LuxCurveMapperEdgeCases);
            Run("Engine_Disabled_RecordsLuxWithoutApplying", Test_EngineDisabled);
            Run("Engine_AppliesInitialReadingThenEnforcesCooldown", Test_EngineCooldown);
            Run("Engine_CooldownExactBoundaryAndEmaTracking", Test_EngineCooldownExactBoundary);
            Run("Engine_EnforcesDeadbandHysteresis", Test_EngineDeadband);
            Run("Engine_DeadbandExactBoundaryUpDownAndZero", Test_EngineDeadbandExactBoundary);
            Run("Engine_EmaSmoothingGraduallyApproachesTarget", Test_EngineEmaSmoothing);
            Run("Engine_ManualOverrideAutoPausesAndExpiresCleanly", Test_EngineManualOverridePause);
            Run("Engine_ManualOverrideExactExpiryZeroPauseAndExtension", Test_EngineManualOverrideEdgeCases);
            Run("Engine_ExplicitPauseAndResumeClearsOverride", Test_EngineManualPauseAndResume);
            Run("Engine_RejectsInvalidLuxInputs", Test_EngineInvalidInputs);
            Run("Engine_UpdateSettingsDisableResetsSmoothing", Test_EngineUpdateSettingsResetsSmoothing);
            Run("TailscaleNetworkHelper_DetectsCgnatRangeCorrectly", Test_TailscaleDetection);
            Run("TailscaleNetworkHelper_ResolvesBindModes", Test_TailscaleBindModes);
            Run("HttpServer_FixedTimeEquals_MatchesAndRejects", Test_FixedTimeEquals);
            RunAsync("HttpServer_EndToEnd_HealthAuthLuxStatusSettingsPauseResume", Test_HttpServerEndToEnd).GetAwaiter().GetResult();
            RunAsync("HttpServer_AuthAndLuxValidationEdgeCases", Test_HttpServerAuthAndValidationEdgeCases).GetAwaiter().GetResult();

            Console.WriteLine();
            Console.WriteLine($"Tests completed: {_passed} passed, {_failed} failed.");
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine($"[PASS] {name}");
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine($"[FAIL] {name}: {ex}");
            }
        }

        private static async Task RunAsync(string name, Func<Task> test)
        {
            try
            {
                await test().ConfigureAwait(false);
                _passed++;
                Console.WriteLine($"[PASS] {name}");
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine($"[FAIL] {name}: {ex}");
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new Exception(message);
        }

        private static void AssertEqual<T>(T expected, T actual, string label = "")
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception($"{label} expected <{expected}> but got <{actual}>");
        }

        private static void Test_SettingsEnsureValid()
        {
            var cfg = new AutoBrightnessSettings
            {
                Port = 80,
                BindMode = "invalid",
                SharedToken = "",
                MinBrightness = 90,
                MaxBrightness = 20,
                EmaAlpha = 5.0,
                DeadbandPercent = -3,
                CooldownSeconds = -10,
                ManualOverridePauseMinutes = 9999,
                TargetMonitors = "Nope",
                CurvePoints = new List<LuxCurvePoint>(),
            };

            bool changed = cfg.EnsureValid();
            Assert(changed, "Expected EnsureValid to report changes");
            AssertEqual(AutoBrightnessSettings.DefaultPort, cfg.Port, "Port");
            AssertEqual(AutoBrightnessSettings.BindModeTailscaleAndLocalhost, cfg.BindMode, "BindMode");
            Assert(!string.IsNullOrWhiteSpace(cfg.SharedToken) && cfg.SharedToken.Length >= 24, "Token generated");
            AssertEqual(20, cfg.MinBrightness, "MinBrightness swapped");
            AssertEqual(90, cfg.MaxBrightness, "MaxBrightness swapped");
            AssertEqual(1.0, cfg.EmaAlpha, "EmaAlpha clamped");
            AssertEqual(0, cfg.DeadbandPercent, "Deadband clamped");
            AssertEqual(0.0, cfg.CooldownSeconds, "Cooldown clamped");
            AssertEqual(720, cfg.ManualOverridePauseMinutes, "Pause clamped");
            AssertEqual("All", cfg.TargetMonitors, "TargetMonitors");
            Assert(cfg.CurvePoints.Count >= 2, "Default curve restored");
        }

        private static void Test_LuxCurveMapper()
        {
            var cfg = new AutoBrightnessSettings();
            double b0 = LuxCurveMapper.MapLuxToBrightness(0, cfg);
            double b10 = LuxCurveMapper.MapLuxToBrightness(10, cfg);
            double b50 = LuxCurveMapper.MapLuxToBrightness(50, cfg);
            double b200 = LuxCurveMapper.MapLuxToBrightness(200, cfg);
            double b5000 = LuxCurveMapper.MapLuxToBrightness(5000, cfg);
            double b20000 = LuxCurveMapper.MapLuxToBrightness(20000, cfg);

            AssertEqual(10.0, Math.Round(b0), "0 lux");
            AssertEqual(22.0, Math.Round(b10), "10 lux");
            AssertEqual(38.0, Math.Round(b50), "50 lux");
            AssertEqual(58.0, Math.Round(b200), "200 lux");
            AssertEqual(100.0, Math.Round(b5000), "5000 lux");
            AssertEqual(100.0, Math.Round(b20000), "20000 lux");

            double mid = LuxCurveMapper.MapLuxToBrightness(100, cfg);
            Assert(mid > b50 && mid < b200, $"Expected 100 lux ({mid}) strictly between 50 lux ({b50}) and 200 lux ({b200})");
        }

        private static void Test_LuxCurveMapperBounds()
        {
            var cfg = new AutoBrightnessSettings
            {
                MinBrightness = 25,
                MaxBrightness = 80,
                CurvePoints = new List<LuxCurvePoint>
                {
                    new LuxCurvePoint(1000, 95),
                    new LuxCurvePoint(0, 5),
                    new LuxCurvePoint(100, 40),
                    new LuxCurvePoint(100, 50), // duplicate keeps latest
                }
            };

            AssertEqual(25.0, LuxCurveMapper.MapLuxToBrightness(0, cfg), "Min clamp");
            AssertEqual(50.0, LuxCurveMapper.MapLuxToBrightness(100, cfg), "Duplicate lux point");
            AssertEqual(80.0, LuxCurveMapper.MapLuxToBrightness(5000, cfg), "Max clamp");
        }

        private static void Test_EngineDisabled()
        {
            var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
            var cfg = new AutoBrightnessSettings { Enabled = false };
            var engine = new AutoBrightnessEngine(cfg, () => now);

            var eval = engine.EvaluateLux(200);
            AssertEqual(AutoBrightnessDecisionKind.Disabled, eval.Decision, "Disabled decision");
            Assert(!eval.ShouldApply, "Should not apply");
            AssertEqual(200.0, engine.GetStatus().LastLux.Value, "LastLux recorded");
            AssertEqual(1L, engine.GetStatus().ReadingsReceived, "ReadingsReceived");
        }

        private static void Test_EngineCooldown()
        {
            var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
            var cfg = new AutoBrightnessSettings
            {
                Enabled = true,
                EmaAlpha = 1.0,
                DeadbandPercent = 2,
                CooldownSeconds = 5.0,
            };
            var engine = new AutoBrightnessEngine(cfg, () => now);

            var e1 = engine.EvaluateLux(10);
            AssertEqual(AutoBrightnessDecisionKind.Applied, e1.Decision, "First apply");
            AssertEqual(22, e1.AppliedBrightness.Value, "First value");

            now = now.AddSeconds(2);
            var e2 = engine.EvaluateLux(2000);
            AssertEqual(AutoBrightnessDecisionKind.IgnoredCooldown, e2.Decision, "Within cooldown");

            now = now.AddSeconds(4);
            var e3 = engine.EvaluateLux(2000);
            AssertEqual(AutoBrightnessDecisionKind.Applied, e3.Decision, "After cooldown");
            AssertEqual(92, e3.AppliedBrightness.Value, "Applied after cooldown");
        }

        private static void Test_EngineDeadband()
        {
            var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
            var cfg = new AutoBrightnessSettings
            {
                Enabled = true,
                EmaAlpha = 1.0,
                DeadbandPercent = 5,
                CooldownSeconds = 0.0,
            };
            var engine = new AutoBrightnessEngine(cfg, () => now);

            var e1 = engine.EvaluateLux(200); // 58%
            AssertEqual(AutoBrightnessDecisionKind.Applied, e1.Decision, "Initial apply");
            AssertEqual(58, e1.AppliedBrightness.Value, "Initial 58%");

            now = now.AddSeconds(10);
            var e2 = engine.EvaluateLux(220); // ~59% (delta 1 < 5)
            AssertEqual(AutoBrightnessDecisionKind.IgnoredDeadband, e2.Decision, "Small delta ignored");

            now = now.AddSeconds(10);
            var e3 = engine.EvaluateLux(600); // 76% (delta 18 >= 5)
            AssertEqual(AutoBrightnessDecisionKind.Applied, e3.Decision, "Large delta applied");
            AssertEqual(76, e3.AppliedBrightness.Value, "Applied 76%");
        }

        private static void Test_EngineEmaSmoothing()
        {
            var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
            var cfg = new AutoBrightnessSettings
            {
                Enabled = true,
                EmaAlpha = 0.5,
                DeadbandPercent = 1,
                CooldownSeconds = 0.0,
            };
            var engine = new AutoBrightnessEngine(cfg, () => now);

            var e1 = engine.EvaluateLux(0); // raw 10, smoothed 10
            AssertEqual(10, e1.AppliedBrightness.Value, "Seeded at 10");

            var e2 = engine.EvaluateLux(5000); // raw 100, smoothed 0.5*100 + 0.5*10 = 55
            AssertEqual(55, e2.AppliedBrightness.Value, "EMA step 1 -> 55");

            var e3 = engine.EvaluateLux(5000); // raw 100, smoothed 0.5*100 + 0.5*55 = 77.5 -> 78
            AssertEqual(78, e3.AppliedBrightness.Value, "EMA step 2 -> 78");
        }

        private static void Test_EngineManualOverridePause()
        {
            var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
            var cfg = new AutoBrightnessSettings
            {
                Enabled = true,
                EmaAlpha = 1.0,
                DeadbandPercent = 2,
                CooldownSeconds = 0.0,
                ManualOverridePauseMinutes = 15,
            };
            var engine = new AutoBrightnessEngine(cfg, () => now);

            engine.NotifyManualOverride(40);
            var pausedEval = engine.EvaluateLux(2000);
            AssertEqual(AutoBrightnessDecisionKind.PausedManualOverride, pausedEval.Decision, "Manual override paused");
            Assert(pausedEval.PauseRemainingSeconds >= 899, "Pause remaining ~900s");

            now = now.AddMinutes(10);
            var stillPaused = engine.EvaluateLux(2000);
            AssertEqual(AutoBrightnessDecisionKind.PausedManualOverride, stillPaused.Decision, "Still paused at 10m");
            Assert(stillPaused.PauseRemainingSeconds <= 300 && stillPaused.PauseRemainingSeconds >= 299, "Remaining ~300s");

            now = now.AddMinutes(6);
            var resumed = engine.EvaluateLux(2000);
            AssertEqual(AutoBrightnessDecisionKind.Applied, resumed.Decision, "Auto-resumed after 15m");
            AssertEqual(92, resumed.AppliedBrightness.Value, "Applied after expiry");
        }

        private static void Test_EngineManualPauseAndResume()
        {
            var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
            var cfg = new AutoBrightnessSettings { Enabled = true, EmaAlpha = 1.0, CooldownSeconds = 0.0 };
            var engine = new AutoBrightnessEngine(cfg, () => now);

            engine.NotifyManualOverride(30);
            engine.SetManualPause(true);
            var p1 = engine.EvaluateLux(2000);
            AssertEqual(AutoBrightnessDecisionKind.PausedIndefinitely, p1.Decision, "Manual pause takes precedence");

            engine.ResumeAll();
            var r1 = engine.EvaluateLux(2000);
            AssertEqual(AutoBrightnessDecisionKind.Applied, r1.Decision, "Resume clears both pauses");
            AssertEqual(92, r1.AppliedBrightness.Value, "Applied immediately on resume");
        }

        private static void Test_EngineInvalidInputs()
        {
            var cfg = new AutoBrightnessSettings { Enabled = true };
            var engine = new AutoBrightnessEngine(cfg);

            AssertEqual(AutoBrightnessDecisionKind.InvalidInput, engine.EvaluateLux(-1).Decision, "Negative lux");
            AssertEqual(AutoBrightnessDecisionKind.InvalidInput, engine.EvaluateLux(double.NaN).Decision, "NaN lux");
            AssertEqual(AutoBrightnessDecisionKind.InvalidInput, engine.EvaluateLux(double.PositiveInfinity).Decision, "Inf lux");
        }

        private static void Test_TailscaleDetection()
        {
            Assert(TailscaleNetworkHelper.IsTailscaleIpv4(IPAddress.Parse("100.64.0.1")), "100.64.0.1 is Tailscale");
            Assert(TailscaleNetworkHelper.IsTailscaleIpv4(IPAddress.Parse("100.100.55.12")), "100.100.55.12 is Tailscale");
            Assert(TailscaleNetworkHelper.IsTailscaleIpv4(IPAddress.Parse("100.127.255.254")), "100.127.255.254 is Tailscale");
            Assert(!TailscaleNetworkHelper.IsTailscaleIpv4(IPAddress.Parse("100.63.255.255")), "100.63.x is not Tailscale");
            Assert(!TailscaleNetworkHelper.IsTailscaleIpv4(IPAddress.Parse("100.128.0.1")), "100.128.x is not Tailscale");
            Assert(!TailscaleNetworkHelper.IsTailscaleIpv4(IPAddress.Parse("192.168.1.50")), "LAN IP is not Tailscale");
            Assert(!TailscaleNetworkHelper.IsTailscaleIpv4(IPAddress.IPv6Loopback), "IPv6 is not Tailscale IPv4");
        }

        private static void Test_TailscaleBindModes()
        {
            var fakeTs = new[] { IPAddress.Parse("100.88.1.9"), IPAddress.Parse("192.168.1.2") };

            var tsAndLocal = TailscaleNetworkHelper.ResolveBindAddresses(AutoBrightnessSettings.BindModeTailscaleAndLocalhost, fakeTs);
            AssertEqual(2, tsAndLocal.Count, "TailscaleAndLocalhost count");
            Assert(tsAndLocal.Contains(IPAddress.Loopback), "Contains loopback");
            Assert(tsAndLocal.Contains(IPAddress.Parse("100.88.1.9")), "Contains Tailscale IP");

            var localOnly = TailscaleNetworkHelper.ResolveBindAddresses(AutoBrightnessSettings.BindModeLocalhostOnly, fakeTs);
            AssertEqual(1, localOnly.Count, "LocalhostOnly count");
            AssertEqual(IPAddress.Loopback, localOnly[0], "Loopback only");

            var all = TailscaleNetworkHelper.ResolveBindAddresses(AutoBrightnessSettings.BindModeAllInterfaces, fakeTs);
            AssertEqual(1, all.Count, "AllInterfaces count");
            AssertEqual(IPAddress.Any, all[0], "0.0.0.0");
        }

        private static void Test_FixedTimeEquals()
        {
            Assert(AutoBrightnessHttpServer.FixedTimeEquals("abc-123_XYZ", "abc-123_XYZ"), "Exact match");
            Assert(!AutoBrightnessHttpServer.FixedTimeEquals("abc-123_XYZ", "abc-123_XYz"), "Case mismatch");
            Assert(!AutoBrightnessHttpServer.FixedTimeEquals("abc", "abcd"), "Length mismatch");
            Assert(!AutoBrightnessHttpServer.FixedTimeEquals("abc", ""), "Empty supplied");
        }

        private static async Task Test_HttpServerEndToEnd()
        {
            var now = new DateTimeOffset(2026, 12, 22, 14, 0, 0, TimeSpan.Zero);
            var settings = new AutoBrightnessSettings
            {
                Enabled = true,
                SharedToken = "test-secret-token-1234567890",
                EmaAlpha = 1.0,
                DeadbandPercent = 3,
                CooldownSeconds = 0.0,
            };
            var engine = new AutoBrightnessEngine(settings, () => now);
            var appliedHistory = new List<int>();

            using (var server = new AutoBrightnessHttpServer(
                getToken: () => engine.GetSettingsSnapshot().SharedToken,
                onLuxReceived: lux =>
                {
                    var eval = engine.EvaluateLux(lux);
                    if (eval.ShouldApply && eval.AppliedBrightness.HasValue)
                        appliedHistory.Add(eval.AppliedBrightness.Value);
                    return eval;
                },
                getStatus: () => engine.GetStatus(),
                getSettings: () => engine.GetSettingsSnapshot(),
                onSettingsUpdated: incoming =>
                {
                    incoming.EnsureValid();
                    engine.UpdateSettings(incoming);
                    return engine.GetSettingsSnapshot();
                },
                onPauseChanged: p => engine.SetManualPause(p),
                getMonitors: () => new List<MonitorStatusInfo> { new MonitorStatusInfo { Name = "MockMonitor", Brightness = 50 } },
                log: _ => { }))
            {
                server.Start(new[] { IPAddress.Loopback }, 0);
                Assert(server.IsRunning && server.BoundEndPoints.Count == 1, "Server bound to ephemeral loopback port");
                int port = server.BoundEndPoints[0].Port;
                string baseUrl = $"http://127.0.0.1:{port}";

                using (var handler = new HttpClientHandler { UseProxy = false })
                using (var http = new HttpClient(handler))
                {
                    // 1. Unauthenticated /health (must NOT leak boundEndpoints or IP addresses)
                    var healthResp = await http.GetAsync(baseUrl + "/health").ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.OK, healthResp.StatusCode, "GET /health");
                    var healthBody = await healthResp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var healthJson = JObject.Parse(healthBody);
                    AssertEqual("ok", healthJson["status"].Value<string>(), "/health status");
                    AssertEqual("win10-brightness-slider", healthJson["service"].Value<string>(), "/health service");
                    AssertEqual(true, healthJson["autoBrightnessEnabled"].Value<bool>(), "/health autoBrightnessEnabled");
                    Assert(healthJson["boundEndpoints"] == null, "Unauthenticated /health must not include boundEndpoints");
                    Assert(!healthBody.Contains("boundEndpoints"), "Unauthenticated /health body must not reference boundEndpoints");
                    Assert(!healthBody.Contains("127.0.0.1"), "Unauthenticated /health body must not leak bound IP addresses");

                    // 2. Unauthenticated / serves Web UI HTML and scrubs #token from URL hash
                    var uiResp = await http.GetAsync(baseUrl + "/").ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.OK, uiResp.StatusCode, "GET /");
                    var uiBody = await uiResp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    Assert(uiBody.Contains("Auto Brightness"), "Web UI HTML returned");
                    Assert(uiBody.Contains("sessionStorage.setItem('ab_token', authToken)"), "Web UI stores token in sessionStorage");
                    Assert(
                        uiBody.Contains("history.replaceState(null, \"\", window.location.pathname + window.location.search)"),
                        "Web UI scrubs #token from window.location.hash via history.replaceState");

                    // 3. Unauthorized /lux rejected with 401
                    var unauthResp = await http.PostAsync(
                        baseUrl + "/lux",
                        new StringContent("{\"lux\":200}", Encoding.UTF8, "application/json")).ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.Unauthorized, unauthResp.StatusCode, "Unauth POST /lux");

                    // 4. Authorized POST /lux via Bearer token
                    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", settings.SharedToken);
                    var luxResp = await http.PostAsync(
                        baseUrl + "/lux",
                        new StringContent("{\"lux\":200}", Encoding.UTF8, "application/json")).ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.OK, luxResp.StatusCode, "Auth POST /lux");
                    var luxJson = JObject.Parse(await luxResp.Content.ReadAsStringAsync().ConfigureAwait(false));
                    AssertEqual("applied", luxJson["decision"].Value<string>(), "POST /lux decision");
                    AssertEqual(58, luxJson["appliedBrightness"].Value<int>(), "POST /lux appliedBrightness");
                    AssertEqual(1, appliedHistory.Count, "Monitor apply callback fired");

                    // 5. Malformed POST /lux returns 400
                    var badResp = await http.PostAsync(
                        baseUrl + "/lux",
                        new StringContent("{\"lux\":-5}", Encoding.UTF8, "application/json")).ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.BadRequest, badResp.StatusCode, "Negative lux returns 400");

                    // 6. POST /pause & verify /lux returns paused
                    var pauseResp = await http.PostAsync(baseUrl + "/pause", new StringContent("")).ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.OK, pauseResp.StatusCode, "POST /pause");
                    var pausedLuxResp = await http.PostAsync(
                        baseUrl + "/lux",
                        new StringContent("{\"lux\":5000}", Encoding.UTF8, "application/json")).ConfigureAwait(false);
                    var pausedLuxJson = JObject.Parse(await pausedLuxResp.Content.ReadAsStringAsync().ConfigureAwait(false));
                    AssertEqual("paused", pausedLuxJson["decision"].Value<string>(), "Paused decision");

                    // 7. POST /resume & GET /status
                    var resumeResp = await http.PostAsync(baseUrl + "/resume", new StringContent("")).ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.OK, resumeResp.StatusCode, "POST /resume");
                    var statusResp = await http.GetAsync(baseUrl + "/status").ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.OK, statusResp.StatusCode, "GET /status");
                    var statusJson = JObject.Parse(await statusResp.Content.ReadAsStringAsync().ConfigureAwait(false));
                    AssertEqual(false, statusJson["manuallyPaused"].Value<bool>(), "Resumed manuallyPaused=false");
                    AssertEqual("MockMonitor", statusJson["monitors"][0]["name"].Value<string>(), "Monitors in status");
                    var boundEndpoints = statusJson["boundEndpoints"] as JArray;
                    Assert(boundEndpoints != null && boundEndpoints.Count == 1, "Authenticated /status includes boundEndpoints");
                    AssertEqual(baseUrl, boundEndpoints[0].Value<string>(), "Authenticated /status boundEndpoints[0]");

                    // 8. POST /settings updates deadband
                    var updatedCfg = engine.GetSettingsSnapshot();
                    updatedCfg.DeadbandPercent = 9;
                    var postSettingsResp = await http.PostAsync(
                        baseUrl + "/settings",
                        new StringContent(Newtonsoft.Json.JsonConvert.SerializeObject(updatedCfg), Encoding.UTF8, "application/json")).ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.OK, postSettingsResp.StatusCode, "POST /settings");
                    AssertEqual(9, engine.GetSettingsSnapshot().DeadbandPercent, "Deadband persisted to engine");

                    // 9. X-Auth-Token header also works
                    using (var xHandler = new HttpClientHandler { UseProxy = false })
                    using (var xClient = new HttpClient(xHandler))
                    {
                        xClient.DefaultRequestHeaders.Add("X-Auth-Token", settings.SharedToken);
                        var xStatus = await xClient.GetAsync(baseUrl + "/status").ConfigureAwait(false);
                        AssertEqual(HttpStatusCode.OK, xStatus.StatusCode, "X-Auth-Token accepted");
                    }
                }
            }
        }

        private static void Test_SettingsEnsureValidCurveAndIdempotency()
        {
            var cfg = new AutoBrightnessSettings
            {
                SharedToken = "valid-token-12345678901234567890",
            };
            Assert(!cfg.EnsureValid(), "Already-valid default settings should report changed=false");

            // NaN / Infinity in EmaAlpha and CooldownSeconds reset to defaults
            cfg.EmaAlpha = double.NaN;
            cfg.CooldownSeconds = double.PositiveInfinity;
            Assert(cfg.EnsureValid(), "NaN/Inf fields should report changed=true");
            AssertEqual(0.35, cfg.EmaAlpha, "EmaAlpha default restored from NaN");
            AssertEqual(3.0, cfg.CooldownSeconds, "CooldownSeconds default restored from +Inf");

            cfg.EmaAlpha = double.NegativeInfinity;
            cfg.CooldownSeconds = double.NaN;
            Assert(cfg.EnsureValid(), "-Inf/NaN fields should report changed=true");
            AssertEqual(0.35, cfg.EmaAlpha, "EmaAlpha default restored from -Inf");
            AssertEqual(3.0, cfg.CooldownSeconds, "CooldownSeconds default restored from NaN");
            Assert(!cfg.EnsureValid(), "Second EnsureValid should be idempotent");

            // Out-of-range / unsorted / null curve points should be repaired AND report changed=true
            cfg.CurvePoints = new List<LuxCurvePoint>
            {
                new LuxCurvePoint(200000, 150),
                null,
                new LuxCurvePoint(double.NaN, 50),
                new LuxCurvePoint(-25, -10),
            };
            Assert(cfg.EnsureValid(), "Dirty curve points should report changed=true");
            AssertEqual(2, cfg.CurvePoints.Count, "Invalid curve entries dropped");
            AssertEqual(0.0, cfg.CurvePoints[0].Lux, "Negative lux clamped to 0");
            AssertEqual(0, cfg.CurvePoints[0].Brightness, "Negative brightness clamped to 0");
            AssertEqual(100000.0, cfg.CurvePoints[1].Lux, "Huge lux clamped to 100000");
            AssertEqual(100, cfg.CurvePoints[1].Brightness, "Brightness > 100 clamped to 100");
            Assert(!cfg.EnsureValid(), "Repaired curve should now be idempotent");
        }

        private static void Test_SettingsJsonSerialization()
        {
            // Fresh instance defaults
            var fresh = new AutoBrightnessSettings();
            AssertEqual(false, fresh.Enabled, "Default Enabled");
            AssertEqual(8766, fresh.Port, "Default Port");
            AssertEqual(AutoBrightnessSettings.BindModeTailscaleAndLocalhost, fresh.BindMode, "Default BindMode");
            AssertEqual(10, fresh.MinBrightness, "Default MinBrightness");
            AssertEqual(100, fresh.MaxBrightness, "Default MaxBrightness");
            AssertEqual(0.35, fresh.EmaAlpha, "Default EmaAlpha");
            AssertEqual(4, fresh.DeadbandPercent, "Default DeadbandPercent");
            AssertEqual(3.0, fresh.CooldownSeconds, "Default CooldownSeconds");
            AssertEqual(0, fresh.ManualOverridePauseMinutes, "Default ManualOverridePauseMinutes");
            AssertEqual("All", fresh.TargetMonitors, "Default TargetMonitors");
            AssertEqual(7, fresh.CurvePoints.Count, "Default CurvePoints count");

            // Empty JSON object keeps defaults and generates token on EnsureValid
            var fromEmpty = Newtonsoft.Json.JsonConvert.DeserializeObject<AutoBrightnessSettings>("{}");
            AssertEqual(8766, fromEmpty.Port, "Empty JSON Port default");
            AssertEqual(7, fromEmpty.CurvePoints.Count, "Empty JSON CurvePoints default");
            Assert(fromEmpty.EnsureValid(), "Empty JSON generates missing token");
            Assert(!string.IsNullOrWhiteSpace(fromEmpty.SharedToken), "Generated token non-empty");

            // Partial JSON preserves unspecified defaults
            var fromPartial = Newtonsoft.Json.JsonConvert.DeserializeObject<AutoBrightnessSettings>(
                "{\"Enabled\":true,\"Port\":9001,\"DeadbandPercent\":7}");
            AssertEqual(true, fromPartial.Enabled, "Partial Enabled");
            AssertEqual(9001, fromPartial.Port, "Partial Port");
            AssertEqual(7, fromPartial.DeadbandPercent, "Partial DeadbandPercent");
            AssertEqual(0.35, fromPartial.EmaAlpha, "Partial keeps EmaAlpha default");
            AssertEqual(0, fromPartial.ManualOverridePauseMinutes, "Partial keeps Pause default");
            AssertEqual(7, fromPartial.CurvePoints.Count, "Partial keeps CurvePoints default");

            // Custom curvePoints in JSON must REPLACE default 7 points, not append to them
            var fromCustomCurve = Newtonsoft.Json.JsonConvert.DeserializeObject<AutoBrightnessSettings>(
                "{\"SharedToken\":\"tok-123456789012345678901234\",\"CurvePoints\":[{\"Lux\":0,\"Brightness\":15},{\"Lux\":1000,\"Brightness\":85}]}");
            AssertEqual(2, fromCustomCurve.CurvePoints.Count, "Custom curve replaces defaults (no append)");
            AssertEqual(0.0, fromCustomCurve.CurvePoints[0].Lux, "Custom curve[0] lux");
            AssertEqual(15, fromCustomCurve.CurvePoints[0].Brightness, "Custom curve[0] brightness");
            AssertEqual(1000.0, fromCustomCurve.CurvePoints[1].Lux, "Custom curve[1] lux");
            AssertEqual(85, fromCustomCurve.CurvePoints[1].Brightness, "Custom curve[1] brightness");

            // Round-trip serialization preserves exact point count
            string roundTripJson = Newtonsoft.Json.JsonConvert.SerializeObject(fromCustomCurve);
            var roundTripped = Newtonsoft.Json.JsonConvert.DeserializeObject<AutoBrightnessSettings>(roundTripJson);
            AssertEqual(2, roundTripped.CurvePoints.Count, "Round-trip curve count preserved");
        }

        private static void Test_SettingsClone()
        {
            var orig = new AutoBrightnessSettings { SharedToken = "orig-token-1234567890123456" };
            var clone = orig.Clone();
            clone.Port = 9999;
            clone.CurvePoints[0].Brightness = 77;
            clone.CurvePoints.Add(new LuxCurvePoint(9999, 99));

            AssertEqual(AutoBrightnessSettings.DefaultPort, orig.Port, "Original port unchanged");
            AssertEqual(10, orig.CurvePoints[0].Brightness, "Original curve point unchanged");
            AssertEqual(7, orig.CurvePoints.Count, "Original curve count unchanged");
        }

        private static void Test_LuxCurveMapperEdgeCases()
        {
            var cfg = new AutoBrightnessSettings();

            // Negative, NaN, and Infinity lux clamp safely without throwing
            AssertEqual(10.0, Math.Round(LuxCurveMapper.MapLuxToBrightness(0.0, cfg)), "0 lux");
            AssertEqual(10.0, Math.Round(LuxCurveMapper.MapLuxToBrightness(-1.0, cfg)), "-1 lux clamped to 0");
            AssertEqual(10.0, Math.Round(LuxCurveMapper.MapLuxToBrightness(-99999.0, cfg)), "-99999 lux clamped to 0");
            AssertEqual(10.0, Math.Round(LuxCurveMapper.MapLuxToBrightness(double.NaN, cfg)), "NaN lux");
            AssertEqual(10.0, Math.Round(LuxCurveMapper.MapLuxToBrightness(double.PositiveInfinity, cfg)), "+Inf lux");
            AssertEqual(10.0, Math.Round(LuxCurveMapper.MapLuxToBrightness(double.NegativeInfinity, cfg)), "-Inf lux");

            // Huge lux clamps to max curve point (100%)
            AssertEqual(100.0, Math.Round(LuxCurveMapper.MapLuxToBrightness(100000.0, cfg)), "100000 lux");
            AssertEqual(100.0, Math.Round(LuxCurveMapper.MapLuxToBrightness(1e9, cfg)), "1e9 lux");
            AssertEqual(100.0, Math.Round(LuxCurveMapper.MapLuxToBrightness(double.MaxValue, cfg)), "MaxValue lux");

            // Null settings falls back to defaults
            AssertEqual(58.0, Math.Round(LuxCurveMapper.MapLuxToBrightness(200.0, null)), "Null settings fallback");

            // Strict monotonicity across sample lux values
            double[] samples = { 0, 1, 5, 10, 25, 50, 100, 200, 400, 600, 1000, 2000, 5000, 10000, 100000 };
            double prev = -1.0;
            foreach (double s in samples)
            {
                double val = LuxCurveMapper.MapLuxToBrightness(s, cfg);
                Assert(val >= prev, $"Expected monotonic curve at {s} lux: {val} < {prev}");
                Assert(val >= cfg.MinBrightness && val <= cfg.MaxBrightness, $"Out of bounds at {s} lux: {val}");
                prev = val;
            }

            // Swapped Min/Max bounds & equal Min==Max bounds
            var swapped = new AutoBrightnessSettings { MinBrightness = 75, MaxBrightness = 35 };
            AssertEqual(35.0, LuxCurveMapper.MapLuxToBrightness(0, swapped), "Swapped min clamp");
            AssertEqual(75.0, LuxCurveMapper.MapLuxToBrightness(5000, swapped), "Swapped max clamp");

            var flat = new AutoBrightnessSettings { MinBrightness = 42, MaxBrightness = 42 };
            AssertEqual(42.0, LuxCurveMapper.MapLuxToBrightness(0, flat), "Flat min==max at 0 lux");
            AssertEqual(42.0, LuxCurveMapper.MapLuxToBrightness(5000, flat), "Flat min==max at 5000 lux");

            // Degenerate curves: single point, all-invalid points
            var singlePt = new AutoBrightnessSettings
            {
                MinBrightness = 10,
                MaxBrightness = 90,
                CurvePoints = new List<LuxCurvePoint> { new LuxCurvePoint(100, 65) },
            };
            AssertEqual(65.0, LuxCurveMapper.MapLuxToBrightness(0, singlePt), "Single point at 0 lux");
            AssertEqual(65.0, LuxCurveMapper.MapLuxToBrightness(5000, singlePt), "Single point at 5000 lux");

            var allInvalid = new AutoBrightnessSettings
            {
                MinBrightness = 20,
                MaxBrightness = 80,
                CurvePoints = new List<LuxCurvePoint> { null, new LuxCurvePoint(double.NaN, 90), new LuxCurvePoint(double.PositiveInfinity, 10) },
            };
            AssertEqual(50.0, LuxCurveMapper.MapLuxToBrightness(200, allInvalid), "All-invalid curve falls back to 50%");
        }

        private static void Test_EngineCooldownExactBoundary()
        {
            var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
            var cfg = new AutoBrightnessSettings
            {
                Enabled = true,
                EmaAlpha = 0.5,
                DeadbandPercent = 1,
                CooldownSeconds = 5.0,
            };
            var engine = new AutoBrightnessEngine(cfg, () => now);

            var e1 = engine.EvaluateLux(0); // 10%
            AssertEqual(AutoBrightnessDecisionKind.Applied, e1.Decision, "Initial apply");
            AssertEqual(10, e1.AppliedBrightness.Value, "Initial 10%");
            AssertEqual(1L, engine.GetStatus().UpdatesApplied, "UpdatesApplied=1");

            // Just before cooldown expires (4.999s): ignored, but EMA still tracks target
            now = now.AddMilliseconds(4999);
            var e2 = engine.EvaluateLux(5000); // raw 100, smoothed = 0.5*100 + 0.5*10 = 55
            AssertEqual(AutoBrightnessDecisionKind.IgnoredCooldown, e2.Decision, "4.999s still in cooldown");
            AssertEqual(55, e2.SmoothedTargetBrightness, "EMA updated during cooldown");
            AssertEqual(1L, engine.GetStatus().UpdatesApplied, "UpdatesApplied unchanged during cooldown");
            AssertEqual(2L, engine.GetStatus().ReadingsReceived, "ReadingsReceived incremented during cooldown");

            // Exactly at 5.000s: cooldown elapsed -> applies
            now = now.AddMilliseconds(1);
            var e3 = engine.EvaluateLux(5000); // smoothed = 0.5*100 + 0.5*55 = 77.5 -> 78
            AssertEqual(AutoBrightnessDecisionKind.Applied, e3.Decision, "Exact 5.0s cooldown elapsed");
            AssertEqual(78, e3.AppliedBrightness.Value, "Applied uses EMA tracked through cooldown");
            AssertEqual(2L, engine.GetStatus().UpdatesApplied, "UpdatesApplied=2");
        }

        private static void Test_EngineDeadbandExactBoundary()
        {
            var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
            var cfg = new AutoBrightnessSettings
            {
                Enabled = true,
                EmaAlpha = 1.0,
                DeadbandPercent = 5,
                CooldownSeconds = 0.0,
                CurvePoints = new List<LuxCurvePoint>
                {
                    new LuxCurvePoint(0, 50),
                    new LuxCurvePoint(10, 54),   // +4 (below deadband 5)
                    new LuxCurvePoint(20, 55),   // +5 (exact deadband 5 -> apply)
                    new LuxCurvePoint(30, 51),   // -4 from 55 (below deadband 5)
                    new LuxCurvePoint(40, 50),   // -5 from 55 (exact deadband 5 -> apply)
                },
            };
            var engine = new AutoBrightnessEngine(cfg, () => now);

            var e1 = engine.EvaluateLux(0);
            AssertEqual(AutoBrightnessDecisionKind.Applied, e1.Decision, "Seed at 50%");

            var e2 = engine.EvaluateLux(10); // 54% -> delta +4 < 5
            AssertEqual(AutoBrightnessDecisionKind.IgnoredDeadband, e2.Decision, "+4 ignored by deadband 5");

            var e3 = engine.EvaluateLux(20); // 55% -> delta +5 >= 5
            AssertEqual(AutoBrightnessDecisionKind.Applied, e3.Decision, "+5 crosses deadband 5");
            AssertEqual(55, e3.AppliedBrightness.Value, "Applied 55%");

            var e4 = engine.EvaluateLux(30); // 51% -> delta -4 < 5
            AssertEqual(AutoBrightnessDecisionKind.IgnoredDeadband, e4.Decision, "-4 ignored by deadband 5");

            var e5 = engine.EvaluateLux(40); // 50% -> delta -5 >= 5
            AssertEqual(AutoBrightnessDecisionKind.Applied, e5.Decision, "-5 crosses deadband 5");
            AssertEqual(50, e5.AppliedBrightness.Value, "Applied 50%");

            // Deadband 0 applies even on 0 delta
            var zeroCfg = cfg.Clone();
            zeroCfg.DeadbandPercent = 0;
            engine.UpdateSettings(zeroCfg);
            var e6 = engine.EvaluateLux(40); // 50% -> delta 0
            AssertEqual(AutoBrightnessDecisionKind.Applied, e6.Decision, "Deadband 0 applies on 0 delta");
        }

        private static void Test_EngineManualOverrideEdgeCases()
        {
            var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

            // ManualOverridePauseMinutes == 0 disables auto-pause but updates baseline brightness
            var noPauseCfg = new AutoBrightnessSettings
            {
                Enabled = true,
                EmaAlpha = 1.0,
                DeadbandPercent = 5,
                CooldownSeconds = 0.0,
                ManualOverridePauseMinutes = 0,
            };
            var noPauseEngine = new AutoBrightnessEngine(noPauseCfg, () => now);
            noPauseEngine.NotifyManualOverride(58);
            var st0 = noPauseEngine.GetStatus();
            Assert(!st0.OverridePaused, "PauseMinutes=0 must not pause");
            AssertEqual(58, st0.LastAppliedBrightness.Value, "Baseline updated to manual brightness");
            var evalSame = noPauseEngine.EvaluateLux(200); // 58% -> within deadband of manual 58%
            AssertEqual(AutoBrightnessDecisionKind.IgnoredDeadband, evalSame.Decision, "Deadband uses manual baseline");

            // Exact expiry boundary & pause extension
            var cfg = new AutoBrightnessSettings
            {
                Enabled = true,
                EmaAlpha = 1.0,
                DeadbandPercent = 2,
                CooldownSeconds = 0.0,
                ManualOverridePauseMinutes = 10,
            };
            var engine = new AutoBrightnessEngine(cfg, () => now);
            engine.NotifyManualOverride(150); // clamped to 100
            AssertEqual(100, engine.GetStatus().LastAppliedBrightness.Value, "Manual brightness clamped to 100");

            // Advance 5 min and trigger a second manual override with null brightness (extends pause by 10 min from now)
            now = now.AddMinutes(5);
            engine.NotifyManualOverride(null);
            AssertEqual(100, engine.GetStatus().LastAppliedBrightness.Value, "Null brightness keeps previous baseline");

            // 9m 59.999s after second override -> still paused with 1s remaining
            now = now.AddMinutes(10).AddMilliseconds(-1);
            var justBefore = engine.EvaluateLux(0);
            AssertEqual(AutoBrightnessDecisionKind.PausedManualOverride, justBefore.Decision, "1ms before expiry still paused");
            AssertEqual(1, justBefore.PauseRemainingSeconds, "Ceiling of 1ms is 1s remaining");

            // Exact expiry timestamp -> resumed & applied
            now = now.AddMilliseconds(1);
            var atExpiry = engine.EvaluateLux(0);
            AssertEqual(AutoBrightnessDecisionKind.Applied, atExpiry.Decision, "Exact expiry timestamp resumes");
            AssertEqual(10, atExpiry.AppliedBrightness.Value, "Applied 10% after expiry");
            Assert(!engine.GetStatus().OverridePaused, "OverridePaused cleared after expiry");
        }

        private static void Test_EngineUpdateSettingsResetsSmoothing()
        {
            var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
            var cfg = new AutoBrightnessSettings
            {
                Enabled = true,
                EmaAlpha = 0.2,
                DeadbandPercent = 1,
                CooldownSeconds = 0.0,
            };
            var engine = new AutoBrightnessEngine(cfg, () => now);

            var e1 = engine.EvaluateLux(0); // seeds smoothed = 10
            AssertEqual(10, e1.AppliedBrightness.Value, "Seeded at 10%");

            // Disable -> resets smoothing state
            var disabledCfg = cfg.Clone();
            disabledCfg.Enabled = false;
            engine.UpdateSettings(disabledCfg);
            Assert(engine.GetStatus().SmoothedTargetBrightness == null, "Disabling resets smoothed target");

            // Re-enable -> first reading seeds directly at 100% (no leftover EMA lag from 10%)
            engine.UpdateSettings(cfg);
            var e2 = engine.EvaluateLux(5000);
            AssertEqual(AutoBrightnessDecisionKind.Applied, e2.Decision, "Re-enabled applies immediately");
            AssertEqual(100, e2.AppliedBrightness.Value, "Fresh EMA seed at 100%");
        }

        private static async Task Test_HttpServerAuthAndValidationEdgeCases()
        {
            var now = new DateTimeOffset(2026, 12, 22, 14, 0, 0, TimeSpan.Zero);
            var settings = new AutoBrightnessSettings
            {
                Enabled = true,
                SharedToken = "edge-secret-token-9876543210",
                EmaAlpha = 1.0,
                DeadbandPercent = 0,
                CooldownSeconds = 0.0,
            };
            var engine = new AutoBrightnessEngine(settings, () => now);

            using (var server = new AutoBrightnessHttpServer(
                getToken: () => engine.GetSettingsSnapshot().SharedToken,
                onLuxReceived: lux => engine.EvaluateLux(lux),
                getStatus: () => engine.GetStatus(),
                getSettings: () => engine.GetSettingsSnapshot(),
                onSettingsUpdated: incoming =>
                {
                    incoming.EnsureValid();
                    engine.UpdateSettings(incoming);
                    return engine.GetSettingsSnapshot();
                },
                onPauseChanged: p => engine.SetManualPause(p),
                getMonitors: () => new List<MonitorStatusInfo>(),
                log: _ => { }))
            {
                server.Start(new[] { IPAddress.Loopback }, 0);
                int port = server.BoundEndPoints[0].Port;
                string baseUrl = $"http://127.0.0.1:{port}";

                using (var handler = new HttpClientHandler { UseProxy = false })
                using (var http = new HttpClient(handler))
                {
                    // 1. OPTIONS returns 204 without auth
                    var optReq = new HttpRequestMessage(HttpMethod.Options, baseUrl + "/lux");
                    var optResp = await http.SendAsync(optReq).ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.NoContent, optResp.StatusCode, "OPTIONS /lux -> 204");

                    // 2. Security headers present on /health
                    var healthResp = await http.GetAsync(baseUrl + "/health").ConfigureAwait(false);
                    AssertEqual("nosniff", string.Join(",", healthResp.Headers.GetValues("X-Content-Type-Options")), "X-Content-Type-Options");
                    AssertEqual("no-referrer", string.Join(",", healthResp.Headers.GetValues("Referrer-Policy")), "Referrer-Policy");
                    Assert(healthResp.Headers.CacheControl != null && healthResp.Headers.CacheControl.NoStore, "Cache-Control: no-store");

                    // 3. Auth edge cases
                    // Wrong Bearer token -> 401
                    var wrongBearer = new HttpRequestMessage(HttpMethod.Post, baseUrl + "/lux")
                    {
                        Content = new StringContent("{\"lux\":100}", Encoding.UTF8, "application/json"),
                    };
                    wrongBearer.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "wrong-token");
                    AssertEqual(HttpStatusCode.Unauthorized, (await http.SendAsync(wrongBearer).ConfigureAwait(false)).StatusCode, "Wrong Bearer -> 401");

                    // Wrong scheme (Basic) -> 401
                    var basicAuth = new HttpRequestMessage(HttpMethod.Get, baseUrl + "/status");
                    basicAuth.Headers.Authorization = new AuthenticationHeaderValue("Basic", settings.SharedToken);
                    AssertEqual(HttpStatusCode.Unauthorized, (await http.SendAsync(basicAuth).ConfigureAwait(false)).StatusCode, "Basic auth -> 401");

                    // Wrong Bearer + valid X-Auth-Token -> still 401 (failed Bearer does not fall through)
                    var mixedAuth = new HttpRequestMessage(HttpMethod.Get, baseUrl + "/status");
                    mixedAuth.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "wrong-token");
                    mixedAuth.Headers.Add("X-Auth-Token", settings.SharedToken);
                    AssertEqual(HttpStatusCode.Unauthorized, (await http.SendAsync(mixedAuth).ConfigureAwait(false)).StatusCode, "Invalid Bearer + valid X-Auth-Token -> 401");

                    // Lowercase 'bearer' scheme -> 200
                    var lowerBearer = new HttpRequestMessage(HttpMethod.Get, baseUrl + "/status");
                    lowerBearer.Headers.TryAddWithoutValidation("Authorization", "bearer " + settings.SharedToken);
                    AssertEqual(HttpStatusCode.OK, (await http.SendAsync(lowerBearer).ConfigureAwait(false)).StatusCode, "Lowercase bearer -> 200");

                    // Unknown route unauthenticated -> 401
                    AssertEqual(HttpStatusCode.Unauthorized, (await http.GetAsync(baseUrl + "/does-not-exist").ConfigureAwait(false)).StatusCode, "Unknown route unauth -> 401");

                    // Set valid auth for remaining validation checks
                    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", settings.SharedToken);

                    // Unknown route / wrong method authenticated -> 404
                    AssertEqual(HttpStatusCode.NotFound, (await http.GetAsync(baseUrl + "/does-not-exist").ConfigureAwait(false)).StatusCode, "Unknown route auth -> 404");
                    AssertEqual(HttpStatusCode.NotFound, (await http.GetAsync(baseUrl + "/lux").ConfigureAwait(false)).StatusCode, "GET /lux -> 404");

                    // 4. POST /lux malformed / invalid payloads -> 400
                    string[] badPayloads =
                    {
                        "",
                        "   ",
                        "{not-json",
                        "[1,2,3]",
                        "{}",
                        "{\"lux\":null}",
                        "{\"lux\":\"abc\"}",
                        "{\"lux\":true}",
                        "{\"lux\":[]}",
                        "{\"lux\":-0.01}",
                        "{\"lux\":\"-5\"}",
                        "{\"lux\":\"NaN\"}",
                        "{\"lux\":\"Infinity\"}",
                        "{\"lux\":\"-Infinity\"}",
                        "{\"lux\":NaN}",
                        "{\"lux\":Infinity}",
                    };
                    foreach (string payload in badPayloads)
                    {
                        var resp = await http.PostAsync(
                            baseUrl + "/lux",
                            new StringContent(payload, Encoding.UTF8, "application/json")).ConfigureAwait(false);
                        AssertEqual(HttpStatusCode.BadRequest, resp.StatusCode, $"Bad /lux payload <{payload}> -> 400");
                    }

                    // 5. Valid /lux edge cases: 0 lux, stringified lux, PascalCase Lux, huge lux, query string
                    var zeroResp = await http.PostAsync(
                        baseUrl + "/lux?source=phone",
                        new StringContent("{\"lux\":0}", Encoding.UTF8, "application/json")).ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.OK, zeroResp.StatusCode, "0 lux with query string -> 200");
                    var zeroJson = JObject.Parse(await zeroResp.Content.ReadAsStringAsync().ConfigureAwait(false));
                    AssertEqual(10, zeroJson["appliedBrightness"].Value<int>(), "0 lux -> 10%");

                    var strResp = await http.PostAsync(
                        baseUrl + "/lux",
                        new StringContent("{\"Lux\":\"200\"}", Encoding.UTF8, "application/json")).ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.OK, strResp.StatusCode, "PascalCase stringified Lux -> 200");
                    var strJson = JObject.Parse(await strResp.Content.ReadAsStringAsync().ConfigureAwait(false));
                    AssertEqual(58, strJson["appliedBrightness"].Value<int>(), "200 lux -> 58%");

                    var hugeResp = await http.PostAsync(
                        baseUrl + "/lux",
                        new StringContent("{\"lux\":250000}", Encoding.UTF8, "application/json")).ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.OK, hugeResp.StatusCode, "Huge lux -> 200");
                    var hugeJson = JObject.Parse(await hugeResp.Content.ReadAsStringAsync().ConfigureAwait(false));
                    AssertEqual(100000.0, hugeJson["lux"].Value<double>(), "Huge lux clamped to 100000");
                    AssertEqual(100, hugeJson["appliedBrightness"].Value<int>(), "Huge lux -> 100%");

                    // 6. POST /settings invalid JSON & custom curve replacement
                    var badSettingsResp = await http.PostAsync(
                        baseUrl + "/settings",
                        new StringContent("{broken", Encoding.UTF8, "application/json")).ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.BadRequest, badSettingsResp.StatusCode, "Invalid settings JSON -> 400");

                    var emptySettingsResp = await http.PostAsync(
                        baseUrl + "/settings",
                        new StringContent("", Encoding.UTF8, "application/json")).ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.BadRequest, emptySettingsResp.StatusCode, "Empty settings body -> 400");

                    var customCurveSettings = engine.GetSettingsSnapshot();
                    customCurveSettings.CurvePoints = new List<LuxCurvePoint>
                    {
                        new LuxCurvePoint(0, 12),
                        new LuxCurvePoint(1000, 88),
                    };
                    var postCurveResp = await http.PostAsync(
                        baseUrl + "/settings",
                        new StringContent(Newtonsoft.Json.JsonConvert.SerializeObject(customCurveSettings), Encoding.UTF8, "application/json")).ConfigureAwait(false);
                    AssertEqual(HttpStatusCode.OK, postCurveResp.StatusCode, "POST /settings custom 2-point curve -> 200");
                    var savedCurveJson = JObject.Parse(await postCurveResp.Content.ReadAsStringAsync().ConfigureAwait(false));
                    var savedPoints = savedCurveJson["curvePoints"] as JArray;
                    AssertEqual(2, savedPoints.Count, "POST /settings replaces curvePoints instead of appending defaults");
                    AssertEqual(2, engine.GetSettingsSnapshot().CurvePoints.Count, "Engine stores exact 2 curve points");
                }
            }
        }
    }
}
