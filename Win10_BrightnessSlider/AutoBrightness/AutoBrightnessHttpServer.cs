using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace Win10_BrightnessSlider
{
    public class MonitorStatusInfo
    {
        public string Name { get; set; }
        public int Brightness { get; set; }
    }

    public sealed class AutoBrightnessHttpServer : IDisposable
    {
        private const int MaxHeaderBytes = 8192;
        private const int MaxBodyBytes = 32768;
        private const int SocketTimeoutMs = 5000;

        private static readonly JsonSerializerSettings CamelJson = new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            Formatting = Formatting.None,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
        };

        private readonly Func<string> _getToken;
        private readonly Func<double, AutoBrightnessEvaluation> _onLuxReceived;
        private readonly Func<AutoBrightnessStatus> _getStatus;
        private readonly Func<AutoBrightnessSettings> _getSettings;
        private readonly Func<AutoBrightnessSettings, AutoBrightnessSettings> _onSettingsUpdated;
        private readonly Action<bool> _onPauseChanged;
        private readonly Func<List<MonitorStatusInfo>> _getMonitors;
        private readonly Action<string> _log;

        private readonly object _stateLock = new object();
        private readonly List<TcpListener> _listeners = new List<TcpListener>();
        private readonly List<IPEndPoint> _boundEndPoints = new List<IPEndPoint>();
        private CancellationTokenSource _cts;
        private bool _disposed;

        public AutoBrightnessHttpServer(
            Func<string> getToken,
            Func<double, AutoBrightnessEvaluation> onLuxReceived,
            Func<AutoBrightnessStatus> getStatus,
            Func<AutoBrightnessSettings> getSettings,
            Func<AutoBrightnessSettings, AutoBrightnessSettings> onSettingsUpdated,
            Action<bool> onPauseChanged,
            Func<List<MonitorStatusInfo>> getMonitors = null,
            Action<string> log = null)
        {
            _getToken = getToken ?? throw new ArgumentNullException(nameof(getToken));
            _onLuxReceived = onLuxReceived ?? throw new ArgumentNullException(nameof(onLuxReceived));
            _getStatus = getStatus ?? throw new ArgumentNullException(nameof(getStatus));
            _getSettings = getSettings ?? throw new ArgumentNullException(nameof(getSettings));
            _onSettingsUpdated = onSettingsUpdated ?? throw new ArgumentNullException(nameof(onSettingsUpdated));
            _onPauseChanged = onPauseChanged ?? throw new ArgumentNullException(nameof(onPauseChanged));
            _getMonitors = getMonitors ?? (() => new List<MonitorStatusInfo>());
            _log = log ?? (msg => RamLogger.Log("[AutoBrightnessHttp] " + msg));
        }

        public bool IsRunning
        {
            get
            {
                lock (_stateLock)
                {
                    return _listeners.Count > 0;
                }
            }
        }

        public List<IPEndPoint> BoundEndPoints
        {
            get
            {
                lock (_stateLock)
                {
                    return _boundEndPoints.ToList();
                }
            }
        }

        public void Start(IEnumerable<IPAddress> bindAddresses, int port)
        {
            Stop();

            lock (_stateLock)
            {
                if (_disposed)
                    throw new ObjectDisposedException(nameof(AutoBrightnessHttpServer));

                _cts = new CancellationTokenSource();
                var token = _cts.Token;
                var addresses = (bindAddresses ?? new[] { IPAddress.Loopback }).Distinct().ToList();
                if (addresses.Count == 0)
                    addresses.Add(IPAddress.Loopback);

                foreach (var addr in addresses)
                {
                    try
                    {
                        var listener = new TcpListener(addr, port);
                        listener.Start(16);
                        var ep = (IPEndPoint)listener.LocalEndpoint;
                        _listeners.Add(listener);
                        _boundEndPoints.Add(ep);
                        _log($"Listening on http://{ep.Address}:{ep.Port}");
                        Task.Run(() => AcceptLoopAsync(listener, token), token);
                    }
                    catch (Exception ex)
                    {
                        _log($"Could not bind {addr}:{port} - {ex.Message}");
                    }
                }
            }
        }

        public void Stop()
        {
            lock (_stateLock)
            {
                if (_cts != null)
                {
                    try { _cts.Cancel(); } catch { }
                    try { _cts.Dispose(); } catch { }
                    _cts = null;
                }

                foreach (var listener in _listeners)
                {
                    try { listener.Stop(); } catch { }
                }
                _listeners.Clear();
                _boundEndPoints.Clear();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Stop();
        }

        private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client = null;
                try
                {
                    client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException)
                {
                    if (ct.IsCancellationRequested)
                        break;
                    continue;
                }
                catch (Exception ex)
                {
                    if (ct.IsCancellationRequested)
                        break;
                    _log("Accept error: " + ex.Message);
                    continue;
                }

                var capturedClient = client;
                _ = Task.Run(() => HandleClientAsync(capturedClient, ct), ct);
            }
        }

        private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = SocketTimeoutMs;
                    client.SendTimeout = SocketTimeoutMs;
                    using (var stream = client.GetStream())
                    {
                        var req = await ReadHttpRequestAsync(stream, ct).ConfigureAwait(false);
                        if (req == null)
                            return;

                        var response = RouteRequest(req);
                        await WriteHttpResponseAsync(stream, response, ct).ConfigureAwait(false);
                    }
                }
                catch (Exception ex)
                {
                    if (!ct.IsCancellationRequested)
                        _log("Client error: " + ex.Message);
                }
            }
        }

        private HttpResponse RouteRequest(HttpRequest req)
        {
            if (req.Method == "OPTIONS")
            {
                return new HttpResponse(204, "No Content", "text/plain", "");
            }

            if (req.Method == "GET" && (req.Path == "/" || req.Path == "/index.html"))
            {
                return new HttpResponse(200, "OK", "text/html; charset=utf-8", AutoBrightnessWebUi.RenderHtml());
            }

            if (req.Method == "GET" && req.Path == "/health")
            {
                var status = _getStatus();
                var payload = new
                {
                    status = "ok",
                    service = "win10-brightness-slider",
                    autoBrightnessEnabled = status.Enabled,
                };
                return JsonResponse(200, "OK", payload);
            }

            // All remaining endpoints require bearer / header token auth.
            if (!IsAuthorized(req))
            {
                return JsonResponse(401, "Unauthorized", new { error = "unauthorized" });
            }

            if (req.Method == "POST" && req.Path == "/lux")
            {
                if (!TryParseLux(req.Body, out double lux, out string parseError))
                {
                    return JsonResponse(400, "Bad Request", new { error = parseError });
                }

                var eval = _onLuxReceived(lux);
                if (eval.Decision == AutoBrightnessDecisionKind.InvalidInput)
                {
                    return JsonResponse(400, "Bad Request", new { error = "lux must be a finite non-negative number" });
                }

                return JsonResponse(200, "OK", new
                {
                    decision = eval.DecisionCode,
                    applied = eval.ShouldApply,
                    lux = eval.Lux,
                    rawTargetBrightness = eval.RawTargetBrightness,
                    smoothedTargetBrightness = eval.SmoothedTargetBrightness,
                    appliedBrightness = eval.AppliedBrightness,
                    pauseRemainingSeconds = eval.PauseRemainingSeconds,
                });
            }

            if (req.Method == "GET" && req.Path == "/status")
            {
                var st = _getStatus();
                var endpoints = BoundEndPoints;
                var tailscaleUrls = endpoints
                    .Where(ep => TailscaleNetworkHelper.IsTailscaleIpv4(ep.Address))
                    .Select(ep => $"http://{ep.Address}:{ep.Port}")
                    .ToList();

                return JsonResponse(200, "OK", new
                {
                    enabled = st.Enabled,
                    manuallyPaused = st.ManuallyPaused,
                    overridePaused = st.OverridePaused,
                    pauseRemainingSeconds = st.PauseRemainingSeconds,
                    lastLux = st.LastLux,
                    lastReadingUtc = st.LastReadingUtc?.ToString("o"),
                    lastRawTargetBrightness = st.LastRawTargetBrightness,
                    smoothedTargetBrightness = st.SmoothedTargetBrightness,
                    lastAppliedBrightness = st.LastAppliedBrightness,
                    lastAppliedUtc = st.LastAppliedUtc?.ToString("o"),
                    readingsReceived = st.ReadingsReceived,
                    updatesApplied = st.UpdatesApplied,
                    boundEndpoints = endpoints.Select(ep => $"http://{ep.Address}:{ep.Port}").ToList(),
                    tailscaleUrls,
                    monitors = _getMonitors(),
                });
            }

            if (req.Method == "GET" && req.Path == "/settings")
            {
                return JsonResponse(200, "OK", _getSettings());
            }

            if (req.Method == "POST" && req.Path == "/settings")
            {
                AutoBrightnessSettings incoming;
                try
                {
                    incoming = JsonConvert.DeserializeObject<AutoBrightnessSettings>(req.Body, CamelJson);
                }
                catch (Exception ex)
                {
                    return JsonResponse(400, "Bad Request", new { error = "invalid settings json: " + ex.Message });
                }

                if (incoming == null)
                {
                    return JsonResponse(400, "Bad Request", new { error = "empty settings body" });
                }

                var saved = _onSettingsUpdated(incoming);
                return JsonResponse(200, "OK", saved);
            }

            if (req.Method == "POST" && req.Path == "/pause")
            {
                _onPauseChanged(true);
                return JsonResponse(200, "OK", new { paused = true });
            }

            if (req.Method == "POST" && req.Path == "/resume")
            {
                _onPauseChanged(false);
                return JsonResponse(200, "OK", new { paused = false });
            }

            return JsonResponse(404, "Not Found", new { error = "not_found" });
        }

        private bool IsAuthorized(HttpRequest req)
        {
            string expected = _getToken();
            if (string.IsNullOrEmpty(expected))
                return false;

            string supplied = null;
            if (req.Headers.TryGetValue("authorization", out string authHeader) &&
                !string.IsNullOrWhiteSpace(authHeader))
            {
                const string prefix = "Bearer ";
                if (authHeader.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    supplied = authHeader.Substring(prefix.Length).Trim();
                }
            }

            if (string.IsNullOrEmpty(supplied) &&
                req.Headers.TryGetValue("x-auth-token", out string xToken) &&
                !string.IsNullOrWhiteSpace(xToken))
            {
                supplied = xToken.Trim();
            }

            return FixedTimeEquals(expected, supplied);
        }

        public static bool FixedTimeEquals(string expected, string supplied)
        {
            if (string.IsNullOrEmpty(expected) || string.IsNullOrEmpty(supplied))
                return false;

            var a = Encoding.UTF8.GetBytes(expected);
            var b = Encoding.UTF8.GetBytes(supplied);
            int diff = a.Length ^ b.Length;
            int minLen = Math.Min(a.Length, b.Length);
            for (int i = 0; i < minLen; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }

        private static bool TryParseLux(string body, out double lux, out string error)
        {
            lux = 0;
            error = null;

            if (string.IsNullOrWhiteSpace(body))
            {
                error = "missing request body";
                return false;
            }

            try
            {
                var obj = JObject.Parse(body);
                var tok = obj["lux"] ?? obj["Lux"];
                if (tok == null || tok.Type == JTokenType.Null)
                {
                    error = "missing 'lux' field";
                    return false;
                }

                if (tok.Type == JTokenType.Integer || tok.Type == JTokenType.Float)
                {
                    lux = tok.Value<double>();
                }
                else if (tok.Type == JTokenType.String &&
                         double.TryParse(tok.Value<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
                {
                    lux = parsed;
                }
                else
                {
                    error = "'lux' must be a number";
                    return false;
                }

                if (double.IsNaN(lux) || double.IsInfinity(lux) || lux < 0.0)
                {
                    error = "'lux' must be a finite non-negative number";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = "invalid json: " + ex.Message;
                return false;
            }
        }

        private static HttpResponse JsonResponse(int statusCode, string reason, object payload)
        {
            string json = JsonConvert.SerializeObject(payload, CamelJson);
            return new HttpResponse(statusCode, reason, "application/json; charset=utf-8", json);
        }

        private static async Task<HttpRequest> ReadHttpRequestAsync(NetworkStream stream, CancellationToken ct)
        {
            var headerBuf = new MemoryStream();
            var chunk = new byte[1024];
            int headerEndIndex = -1;

            while (headerEndIndex < 0)
            {
                int read = await stream.ReadAsync(chunk, 0, chunk.Length, ct).ConfigureAwait(false);
                if (read <= 0)
                    return null;

                headerBuf.Write(chunk, 0, read);
                if (headerBuf.Length > MaxHeaderBytes + MaxBodyBytes)
                    return null;

                headerEndIndex = FindHeaderTerminator(headerBuf.GetBuffer(), (int)headerBuf.Length);
                if (headerEndIndex < 0 && headerBuf.Length > MaxHeaderBytes)
                    return null;
            }

            var allBytes = headerBuf.GetBuffer();
            int totalRead = (int)headerBuf.Length;
            string headerText = Encoding.ASCII.GetString(allBytes, 0, headerEndIndex);
            var lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length == 0)
                return null;

            var reqLine = lines[0].Split(' ');
            if (reqLine.Length < 2)
                return null;

            string method = reqLine[0].Trim().ToUpperInvariant();
            string rawTarget = reqLine[1].Trim();
            int qIdx = rawTarget.IndexOf('?');
            string path = qIdx >= 0 ? rawTarget.Substring(0, qIdx) : rawTarget;

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon > 0)
                {
                    string key = lines[i].Substring(0, colon).Trim().ToLowerInvariant();
                    string val = lines[i].Substring(colon + 1).Trim();
                    headers[key] = val;
                }
            }

            int contentLength = 0;
            if (headers.TryGetValue("content-length", out string clStr))
            {
                int.TryParse(clStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out contentLength);
                if (contentLength < 0 || contentLength > MaxBodyBytes)
                    return null;
            }

            int bodyStart = headerEndIndex + 4;
            int bodyAlreadyRead = Math.Max(0, totalRead - bodyStart);
            string body = "";

            if (contentLength > 0)
            {
                var bodyBytes = new byte[contentLength];
                int copied = Math.Min(bodyAlreadyRead, contentLength);
                if (copied > 0)
                    Buffer.BlockCopy(allBytes, bodyStart, bodyBytes, 0, copied);

                int offset = copied;
                while (offset < contentLength)
                {
                    int read = await stream.ReadAsync(bodyBytes, offset, contentLength - offset, ct).ConfigureAwait(false);
                    if (read <= 0)
                        break;
                    offset += read;
                }
                body = Encoding.UTF8.GetString(bodyBytes, 0, offset);
            }

            return new HttpRequest
            {
                Method = method,
                Path = path,
                Headers = headers,
                Body = body,
            };
        }

        private static int FindHeaderTerminator(byte[] buf, int length)
        {
            for (int i = 0; i <= length - 4; i++)
            {
                if (buf[i] == '\r' && buf[i + 1] == '\n' && buf[i + 2] == '\r' && buf[i + 3] == '\n')
                    return i;
            }
            return -1;
        }

        private static async Task WriteHttpResponseAsync(NetworkStream stream, HttpResponse resp, CancellationToken ct)
        {
            byte[] bodyBytes = Encoding.UTF8.GetBytes(resp.Body ?? "");
            string header =
                $"HTTP/1.1 {resp.StatusCode} {resp.ReasonPhrase}\r\n" +
                $"Content-Type: {resp.ContentType}\r\n" +
                $"Content-Length: {bodyBytes.Length}\r\n" +
                "Cache-Control: no-store\r\n" +
                "X-Content-Type-Options: nosniff\r\n" +
                "Referrer-Policy: no-referrer\r\n" +
                "Connection: close\r\n" +
                "\r\n";

            byte[] headerBytes = Encoding.ASCII.GetBytes(header);
            await stream.WriteAsync(headerBytes, 0, headerBytes.Length, ct).ConfigureAwait(false);
            if (bodyBytes.Length > 0)
                await stream.WriteAsync(bodyBytes, 0, bodyBytes.Length, ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);
        }

        private class HttpRequest
        {
            public string Method { get; set; }
            public string Path { get; set; }
            public Dictionary<string, string> Headers { get; set; }
            public string Body { get; set; }
        }

        private class HttpResponse
        {
            public int StatusCode { get; }
            public string ReasonPhrase { get; }
            public string ContentType { get; }
            public string Body { get; }

            public HttpResponse(int statusCode, string reasonPhrase, string contentType, string body)
            {
                StatusCode = statusCode;
                ReasonPhrase = reasonPhrase;
                ContentType = contentType;
                Body = body;
            }
        }
    }
}
