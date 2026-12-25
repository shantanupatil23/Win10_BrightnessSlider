namespace Win10_BrightnessSlider
{
    internal static class AutoBrightnessWebUi
    {
        public static string RenderHtml()
        {
            return @"<!DOCTYPE html>
<html lang=""en"">
<head>
<meta charset=""utf-8"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1"">
<title>Auto Brightness — Win10 Brightness Slider</title>
<style>
  :root {
    --bg: #F6F4EF;
    --surface: #FFFFFF;
    --surface-subtle: #FAF9F6;
    --pill-bg: #F0EDE6;
    --border: #E7E3DA;
    --text: #1F2328;
    --muted: #6B7280;
    --btn-bg: #1F2328;
    --btn-text: #FFFFFF;
    --sage: #2F855A;
    --sage-bg: rgba(47,133,90,0.12);
    --terra: #C05621;
    --terra-bg: rgba(192,86,33,0.12);
    --track: #EBE7DE;
  }
  @media (prefers-color-scheme: dark) {
    :root {
      --bg: #161513;
      --surface: #201E1B;
      --surface-subtle: #1B1916;
      --pill-bg: #2A2723;
      --border: #2F2C27;
      --text: #ECEAE4;
      --muted: #9E978C;
      --btn-bg: #ECEAE4;
      --btn-text: #161513;
      --sage: #4ADE80;
      --sage-bg: rgba(74,222,128,0.15);
      --terra: #F59E0B;
      --terra-bg: rgba(245,158,11,0.15);
      --track: #2F2C27;
    }
  }
  * { box-sizing: border-box; }
  body {
    margin: 0;
    font-family: 'Segoe UI', system-ui, -apple-system, sans-serif;
    background: var(--bg);
    color: var(--text);
    line-height: 1.45;
  }
  .wrap { max-width: 780px; margin: 0 auto; padding: 24px 18px 48px; }
  .header { display: flex; align-items: center; justify-content: space-between; gap: 12px; margin-bottom: 18px; }
  .title { font-size: 22px; font-weight: 700; margin: 0; }
  .subtitle { font-size: 13px; color: var(--muted); margin-top: 2px; }
  .pill {
    display: inline-flex; align-items: center; gap: 6px;
    padding: 5px 12px; border-radius: 999px; font-size: 12px; font-weight: 700;
    background: var(--pill-bg); color: var(--muted); white-space: nowrap;
  }
  .pill.sage { background: var(--sage-bg); color: var(--sage); }
  .pill.terra { background: var(--terra-bg); color: var(--terra); }
  .card {
    background: var(--surface); border: 1px solid var(--border);
    border-radius: 16px; padding: 18px; margin-top: 14px;
  }
  .kicker { font-size: 11px; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; color: var(--muted); }
  .grid2 { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px; margin-top: 12px; }
  .grid3 { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px; margin-top: 12px; }
  @media (max-width: 600px) { .grid2, .grid3 { grid-template-columns: 1fr; } }
  .stat { background: var(--surface-subtle); border: 1px solid var(--border); border-radius: 12px; padding: 12px; }
  .stat-label { font-size: 11px; color: var(--muted); font-weight: 600; }
  .stat-val { font-size: 20px; font-weight: 700; margin-top: 3px; }
  label { display: block; font-size: 12px; font-weight: 600; color: var(--muted); margin-bottom: 4px; }
  input[type=text], input[type=number], input[type=password], select {
    width: 100%; height: 40px; padding: 0 11px;
    background: var(--surface-subtle); color: var(--text);
    border: 1px solid var(--border); border-radius: 10px; font-size: 14px;
  }
  .row { display: flex; gap: 8px; align-items: center; flex-wrap: wrap; }
  button {
    height: 40px; padding: 0 16px; border-radius: 999px; font-size: 13px; font-weight: 700;
    cursor: pointer; border: 1px solid var(--border); background: var(--surface); color: var(--text);
  }
  button.primary { background: var(--btn-bg); color: var(--btn-text); border-color: transparent; }
  button.terra { background: var(--terra-bg); color: var(--terra); border-color: transparent; }
  button:disabled { opacity: 0.55; cursor: not-allowed; }
  table { width: 100%; border-collapse: collapse; margin-top: 10px; }
  th, td { text-align: left; padding: 6px; border-bottom: 1px solid var(--border); font-size: 13px; }
  th { color: var(--muted); font-size: 11px; text-transform: uppercase; letter-spacing: 0.05em; }
  .mono { font-family: Consolas, 'Cascadia Mono', monospace; font-size: 12px; color: var(--muted); white-space: pre-wrap; }
  .toggle-row { display: flex; align-items: center; gap: 10px; margin-top: 10px; }
  .toggle-row input { width: 18px; height: 18px; accent-color: var(--sage); }
  .toast { margin-top: 10px; font-size: 13px; font-weight: 600; color: var(--sage); min-height: 20px; }
  .toast.err { color: var(--terra); }
</style>
</head>
<body>
<div class=""wrap"">
  <div class=""header"">
    <div>
      <h1 class=""title"">Auto Brightness</h1>
      <div class=""subtitle"">Phone ambient light receiver over Tailscale &amp; localhost</div>
    </div>
    <span id=""statusPill"" class=""pill"">Connecting...</span>
  </div>

  <div id=""authCard"" class=""card"" style=""display:none"">
    <div class=""kicker"">Authentication Required</div>
    <p style=""font-size:13px;color:var(--muted);margin:8px 0 10px"">Paste your shared bearer token from the tray menu (Copy Auth Token) or <code>settings.json</code>.</p>
    <div class=""row"">
      <input id=""authTokenInput"" type=""password"" placeholder=""Shared bearer token"" style=""flex:1"">
      <button class=""primary"" onclick=""saveManualToken()"">Unlock</button>
    </div>
  </div>

  <div id=""mainContent"" style=""display:none"">
    <div class=""card"">
      <div class=""kicker"">Live Status</div>
      <div class=""grid3"">
        <div class=""stat""><div class=""stat-label"">Last Ambient Light</div><div id=""stLux"" class=""stat-val"">—</div></div>
        <div class=""stat""><div class=""stat-label"">Smoothed Target</div><div id=""stTarget"" class=""stat-val"">—</div></div>
        <div class=""stat""><div class=""stat-label"">Last Applied</div><div id=""stApplied"" class=""stat-val"">—</div></div>
      </div>
      <div class=""row"" style=""margin-top:14px"">
        <button id=""btnPause"" class=""primary"" onclick=""togglePause()"">Pause</button>
        <button onclick=""refreshAll()"">Refresh</button>
        <button onclick=""copyEndpoint()"">Copy Tailscale URL</button>
        <button onclick=""copyToken()"">Copy Token</button>
      </div>
      <div class=""row"" style=""margin-top:12px"">
        <input id=""testLuxInput"" type=""number"" min=""0"" max=""100000"" step=""10"" value=""180"" style=""width:130px"">
        <button onclick=""sendTestLux()"">Simulate POST /lux</button>
        <span id=""testLuxResult"" class=""mono""></span>
      </div>
      <div id=""diagBox"" class=""mono"" style=""margin-top:12px""></div>
    </div>

    <div class=""card"">
      <div class=""kicker"">Receiver &amp; Smoothing Settings</div>
      <div class=""toggle-row"">
        <input id=""cfgEnabled"" type=""checkbox"">
        <label for=""cfgEnabled"" style=""margin:0;color:var(--text);font-size:14px"">Enable HTTP receiver &amp; auto brightness</label>
      </div>

      <div class=""grid2"">
        <div>
          <label for=""cfgPort"">Port</label>
          <input id=""cfgPort"" type=""number"" min=""1024"" max=""65535"">
        </div>
        <div>
          <label for=""cfgBindMode"">Bind Mode</label>
          <select id=""cfgBindMode"">
            <option value=""TailscaleAndLocalhost"">Tailscale + Localhost (Recommended)</option>
            <option value=""LocalhostOnly"">Localhost Only</option>
            <option value=""AllInterfaces"">All Interfaces (0.0.0.0)</option>
          </select>
        </div>
      </div>

      <div style=""margin-top:12px"">
        <label for=""cfgToken"">Shared Bearer Token</label>
        <div class=""row"">
          <input id=""cfgToken"" type=""password"" style=""flex:1"">
          <button onclick=""toggleTokenVis()"">Show</button>
          <button onclick=""regenerateToken()"">Regenerate</button>
        </div>
      </div>

      <div class=""grid3"">
        <div>
          <label for=""cfgMinBri"">Min Brightness (%)</label>
          <input id=""cfgMinBri"" type=""number"" min=""0"" max=""100"">
        </div>
        <div>
          <label for=""cfgMaxBri"">Max Brightness (%)</label>
          <input id=""cfgMaxBri"" type=""number"" min=""0"" max=""100"">
        </div>
        <div>
          <label for=""cfgTargetMon"">Target Monitors</label>
          <select id=""cfgTargetMon"">
            <option value=""All"">All Monitors</option>
            <option value=""Primary"">Primary Only</option>
            <option value=""Secondary"">Secondary Only</option>
          </select>
        </div>
      </div>

      <div class=""grid2"">
        <div>
          <label for=""cfgDeadband"">Deadband / Hysteresis (%)</label>
          <input id=""cfgDeadband"" type=""number"" min=""0"" max=""50"">
        </div>
        <div>
          <label for=""cfgCooldown"">Cooldown (seconds)</label>
          <input id=""cfgCooldown"" type=""number"" min=""0"" max=""300"" step=""0.5"">
        </div>
      </div>

      <div class=""grid2"">
        <div>
          <label for=""cfgAlpha"">Smoothing EMA Alpha (0.05 – 1.0)</label>
          <input id=""cfgAlpha"" type=""number"" min=""0.05"" max=""1.0"" step=""0.05"">
        </div>
        <div>
          <label for=""cfgPauseMin"">Manual Override Pause (minutes)</label>
          <input id=""cfgPauseMin"" type=""number"" min=""0"" max=""720"">
        </div>
      </div>

      <div style=""margin-top:16px"">
        <div class=""row"" style=""justify-content:space-between"">
          <span class=""kicker"">Lux-to-Brightness Curve (log-interpolated)</span>
          <div class=""row"">
            <button onclick=""addCurveRow()"">+ Point</button>
            <button onclick=""resetDefaultCurve()"">Defaults</button>
          </div>
        </div>
        <table>
          <thead><tr><th>Ambient Lux</th><th>Brightness (%)</th><th></th></tr></thead>
          <tbody id=""curveBody""></tbody>
        </table>
      </div>

      <div class=""row"" style=""margin-top:16px"">
        <button class=""primary"" onclick=""saveSettings()"">Save Settings</button>
      </div>
      <div id=""saveToast"" class=""toast""></div>
    </div>
  </div>
</div>

<script>
const DEFAULT_CURVE = [
  { lux: 0, brightness: 10 },
  { lux: 10, brightness: 22 },
  { lux: 50, brightness: 38 },
  { lux: 200, brightness: 58 },
  { lux: 600, brightness: 76 },
  { lux: 2000, brightness: 92 },
  { lux: 5000, brightness: 100 }
];
let authToken = '';
let lastStatus = null;
let currentCurve = [];

function initToken() {
  const hash = window.location.hash || '';
  const m = hash.match(/(?:^#|&)token=([^&]+)/);
  if (m) {
    try { authToken = decodeURIComponent(m[1]); } catch { authToken = m[1]; }
    try { sessionStorage.setItem('ab_token', authToken); } catch {}
    history.replaceState(null, """", window.location.pathname + window.location.search);
  } else {
    try { authToken = sessionStorage.getItem('ab_token') || ''; } catch { authToken = ''; }
  }
}

function saveManualToken() {
  authToken = document.getElementById('authTokenInput').value.trim();
  sessionStorage.setItem('ab_token', authToken);
  refreshAll();
}

async function api(path, method = 'GET', body = null) {
  const opts = { method, headers: { 'Authorization': 'Bearer ' + authToken } };
  if (body !== null) {
    opts.headers['Content-Type'] = 'application/json';
    opts.body = JSON.stringify(body);
  }
  const res = await fetch(path, opts);
  if (res.status === 401) {
    document.getElementById('authCard').style.display = 'block';
    document.getElementById('mainContent').style.display = 'none';
    setPill('Unauthorized', 'terra');
    throw new Error('Unauthorized');
  }
  const text = await res.text();
  let data = {};
  try { data = JSON.parse(text); } catch {}
  if (!res.ok) throw new Error(data.error || ('HTTP ' + res.status));
  return data;
}

function setPill(text, cls) {
  const el = document.getElementById('statusPill');
  el.textContent = text;
  el.className = 'pill' + (cls ? ' ' + cls : '');
}

function renderCurve() {
  const tbody = document.getElementById('curveBody');
  tbody.innerHTML = '';
  currentCurve.forEach((pt, idx) => {
    const tr = document.createElement('tr');
    tr.innerHTML = `
      <td><input type=""number"" min=""0"" max=""100000"" step=""1"" value=""${pt.lux}"" onchange=""currentCurve[${idx}].lux=Number(this.value)""></td>
      <td><input type=""number"" min=""0"" max=""100"" step=""1"" value=""${pt.brightness}"" onchange=""currentCurve[${idx}].brightness=Number(this.value)""></td>
      <td><button onclick=""removeCurveRow(${idx})"">×</button></td>`;
    tbody.appendChild(tr);
  });
}

function addCurveRow() {
  const last = currentCurve.length ? currentCurve[currentCurve.length - 1] : { lux: 0, brightness: 10 };
  currentCurve.push({ lux: Math.min(100000, Math.round((last.lux || 10) * 2)), brightness: Math.min(100, last.brightness + 10) });
  renderCurve();
}

function removeCurveRow(idx) {
  if (currentCurve.length <= 2) return;
  currentCurve.splice(idx, 1);
  renderCurve();
}

function resetDefaultCurve() {
  currentCurve = DEFAULT_CURVE.map(p => ({ ...p }));
  renderCurve();
}

function populateSettings(cfg) {
  document.getElementById('cfgEnabled').checked = !!cfg.enabled;
  document.getElementById('cfgPort').value = cfg.port;
  document.getElementById('cfgBindMode').value = cfg.bindMode || 'TailscaleAndLocalhost';
  document.getElementById('cfgToken').value = cfg.sharedToken || '';
  document.getElementById('cfgMinBri').value = cfg.minBrightness;
  document.getElementById('cfgMaxBri').value = cfg.maxBrightness;
  document.getElementById('cfgTargetMon').value = cfg.targetMonitors || 'All';
  document.getElementById('cfgDeadband').value = cfg.deadbandPercent;
  document.getElementById('cfgCooldown').value = cfg.cooldownSeconds;
  document.getElementById('cfgAlpha').value = cfg.emaAlpha;
  document.getElementById('cfgPauseMin').value = cfg.manualOverridePauseMinutes;
  currentCurve = (cfg.curvePoints || DEFAULT_CURVE).map(p => ({ lux: p.lux, brightness: p.brightness }));
  renderCurve();
}

function renderStatus(st) {
  lastStatus = st;
  document.getElementById('stLux').textContent = st.lastLux != null ? `${Number(st.lastLux).toFixed(1)} lux` : '—';
  document.getElementById('stTarget').textContent = st.smoothedTargetBrightness != null ? `${st.smoothedTargetBrightness}%` : '—';
  document.getElementById('stApplied').textContent = st.lastAppliedBrightness != null ? `${st.lastAppliedBrightness}%` : '—';

  const paused = st.manuallyPaused || st.overridePaused;
  const btnPause = document.getElementById('btnPause');
  btnPause.textContent = paused ? 'Resume Auto Brightness' : 'Pause Auto Brightness';
  btnPause.className = paused ? 'terra' : 'primary';

  if (!st.enabled) {
    setPill('● Disabled', '');
  } else if (st.manuallyPaused) {
    setPill('● Paused', 'terra');
  } else if (st.overridePaused) {
    const mins = Math.ceil(st.pauseRemainingSeconds / 60);
    setPill(`● Manual Pause (${mins}m)`, 'terra');
  } else {
    setPill('● Active', 'sage');
  }

  const tsUrls = (st.tailscaleUrls || []).join(', ') || 'none detected';
  const monitors = (st.monitors || []).map(m => `${m.name}: ${m.brightness}%`).join(', ') || 'none';
  document.getElementById('diagBox').textContent =
    `listening    : ${(st.boundEndpoints || []).join(', ') || 'stopped'}\n` +
    `tailscale_url: ${tsUrls}\n` +
    `monitors     : ${monitors}\n` +
    `readings     : ${st.readingsReceived} received / ${st.updatesApplied} applied\n` +
    `last_reading : ${st.lastReadingUtc || 'never'}`;
}

async function refreshStatusOnly() {
  const st = await api('/status');
  document.getElementById('authCard').style.display = 'none';
  document.getElementById('mainContent').style.display = 'block';
  renderStatus(st);
}

async function refreshAll() {
  try {
    const [st, cfg] = await Promise.all([api('/status'), api('/settings')]);
    document.getElementById('authCard').style.display = 'none';
    document.getElementById('mainContent').style.display = 'block';
    renderStatus(st);
    populateSettings(cfg);
  } catch (e) {
    if (e.message !== 'Unauthorized') {
      showToast(e.message, true);
    }
  }
}

async function togglePause() {
  const paused = lastStatus && (lastStatus.manuallyPaused || lastStatus.overridePaused);
  await api(paused ? '/resume' : '/pause', 'POST');
  await refreshStatusOnly();
}

async function sendTestLux() {
  const lux = Number(document.getElementById('testLuxInput').value);
  try {
    const res = await api('/lux', 'POST', { lux });
    document.getElementById('testLuxResult').textContent = `${res.decision} (target ${res.smoothedTargetBrightness}%)`;
    await refreshStatusOnly();
  } catch (e) {
    document.getElementById('testLuxResult').textContent = e.message;
  }
}

async function saveSettings() {
  const payload = {
    enabled: document.getElementById('cfgEnabled').checked,
    port: Number(document.getElementById('cfgPort').value),
    bindMode: document.getElementById('cfgBindMode').value,
    sharedToken: document.getElementById('cfgToken').value.trim(),
    minBrightness: Number(document.getElementById('cfgMinBri').value),
    maxBrightness: Number(document.getElementById('cfgMaxBri').value),
    targetMonitors: document.getElementById('cfgTargetMon').value,
    deadbandPercent: Number(document.getElementById('cfgDeadband').value),
    cooldownSeconds: Number(document.getElementById('cfgCooldown').value),
    emaAlpha: Number(document.getElementById('cfgAlpha').value),
    manualOverridePauseMinutes: Number(document.getElementById('cfgPauseMin').value),
    curvePoints: currentCurve
  };
  try {
    const saved = await api('/settings', 'POST', payload);
    if (saved.sharedToken) {
      authToken = saved.sharedToken;
      sessionStorage.setItem('ab_token', authToken);
    }
    populateSettings(saved);
    showToast('Saved to settings.json', false);
    setTimeout(refreshStatusOnly, 400);
  } catch (e) {
    showToast(e.message, true);
  }
}

function toggleTokenVis() {
  const el = document.getElementById('cfgToken');
  el.type = el.type === 'password' ? 'text' : 'password';
}

function regenerateToken() {
  const arr = new Uint8Array(24);
  crypto.getRandomValues(arr);
  const b64 = btoa(String.fromCharCode(...arr)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
  document.getElementById('cfgToken').value = b64;
  showToast('Generated new token — click Save Settings to apply', false);
}

function copyToken() {
  navigator.clipboard?.writeText(authToken);
  showToast('Token copied to clipboard', false);
}

function copyEndpoint() {
  const url = (lastStatus && lastStatus.tailscaleUrls && lastStatus.tailscaleUrls[0]) || window.location.origin;
  navigator.clipboard?.writeText(url);
  showToast('Copied: ' + url, false);
}

function showToast(msg, isErr) {
  const el = document.getElementById('saveToast');
  el.textContent = msg;
  el.className = 'toast' + (isErr ? ' err' : '');
}

initToken();
refreshAll();
setInterval(() => { if (authToken) refreshStatusOnly().catch(() => {}); }, 3000);
</script>
</body>
</html>";
        }
    }
}
