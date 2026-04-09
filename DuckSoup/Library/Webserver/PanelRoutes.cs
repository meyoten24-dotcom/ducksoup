using System;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using API;
using API.Enums;
using API.ServiceFactory;
using API.Webserver;
using DuckSoup.Library.Settings;
using WatsonWebserver.Core;

namespace DuckSoup.Library.Webserver;

public class PanelRoutes
{
    private static readonly DateTimeOffset StartedAt = DateTimeOffset.UtcNow;
    private readonly ISharedObjects _sharedObjects;

    public PanelRoutes(IWebserverManager webserverManager)
    {
        _sharedObjects = ServiceFactory.Load<ISharedObjects>(typeof(ISharedObjects));

        webserverManager.addStaticRoute(HttpMethod.GET, "/panel", PanelRoute);
        webserverManager.addStaticRoute(HttpMethod.GET, "/api/v1/panel/overview", OverviewRoute);

        webserverManager.addProtectedPrefix("/api/v1/panel", new[]
        {
            UserRole.Authenticated
        });
        webserverManager.addProtectedPrefix("/panel", new[]
        {
            UserRole.Anyone
        });
    }

    private async Task OverviewRoute(HttpContextBase ctx)
    {
        ctx.Response.ContentType = "application/json";
        ctx.Response.StatusCode = 200;

        var payload = new
        {
            serverName = SharedObjects.ServerName,
            utcNow = DateTimeOffset.UtcNow,
            startedAtUtc = StartedAt,
            uptimeSeconds = (long)(DateTimeOffset.UtcNow - StartedAt).TotalSeconds,
            sessions = new
            {
                gateway = _sharedObjects.GatewaySessions.Count,
                download = _sharedObjects.DownloadSessions.Count,
                agent = _sharedObjects.AgentSessions.Count,
                total = _sharedObjects.AgentSessions.Count + _sharedObjects.DownloadSessions.Count + _sharedObjects.GatewaySessions.Count
            },
            version = FileVersionInfo.GetVersionInfo(Assembly.GetExecutingAssembly().Location).ProductVersion,
            productionHints = new
            {
                secureCookies = ServiceFactory.Load<API.Settings.ISettingsManager>(typeof(API.Settings.ISettingsManager)).Settings.WebSecureCookies,
                sameSite = ServiceFactory.Load<API.Settings.ISettingsManager>(typeof(API.Settings.ISettingsManager)).Settings.WebCookieSameSite
            }
        };

        await ctx.Response.Send(JsonSerializer.Serialize(payload));
    }

    private async Task PanelRoute(HttpContextBase ctx)
    {
        ctx.Response.ContentType = "text/html; charset=utf-8";
        ctx.Response.StatusCode = 200;

        await ctx.Response.Send("""
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>DuckSoup Panel</title>
<style>
body { font-family: Inter, Segoe UI, Arial, sans-serif; margin: 0; background:#0b1220; color:#e5e7eb; }
.wrap { max-width: 960px; margin: 24px auto; padding: 0 16px; }
.card { background:#111827; border:1px solid #1f2937; border-radius:12px; padding:16px; margin-bottom:12px; }
.grid { display:grid; grid-template-columns: repeat(auto-fit, minmax(160px,1fr)); gap:10px; }
.metric { background:#0f172a; border:1px solid #1e293b; border-radius:10px; padding:10px; }
input,button { border-radius:8px; border:1px solid #334155; background:#0b1220; color:#e5e7eb; padding:10px; }
button { background:#2563eb; border:none; cursor:pointer; }
.small { color:#94a3b8; font-size:12px; }
</style>
</head>
<body>
<div class="wrap">
  <div class="card">
    <h2 style="margin-top:0">DuckSoup Production Panel</h2>
    <div style="display:flex; gap:8px; flex-wrap:wrap;">
      <input id="user" placeholder="username" />
      <input id="pass" type="password" placeholder="password" />
      <button id="loginBtn">Login</button>
    </div>
    <p class="small">Login is required before loading /api/v1/panel/overview.</p>
  </div>
  <div class="card">
    <h3 style="margin-top:0">Overview</h3>
    <div id="overview" class="grid"></div>
  </div>
</div>
<script>
let accessToken = null;
const overview = document.getElementById('overview');

function metric(label, value) {
  return `<div class="metric"><div class="small">${label}</div><div>${value}</div></div>`;
}

async function loadOverview() {
  if (!accessToken) return;
  const res = await fetch('/api/v1/panel/overview', {
    headers: { Authorization: 'Bearer ' + accessToken }
  });
  if (!res.ok) {
    overview.innerHTML = metric('status', 'Unauthorized or expired token');
    return;
  }
  const data = await res.json();
  overview.innerHTML = [
    metric('Server', data.serverName),
    metric('Version', data.version),
    metric('Uptime (s)', data.uptimeSeconds),
    metric('Gateway Sessions', data.sessions.gateway),
    metric('Download Sessions', data.sessions.download),
    metric('Agent Sessions', data.sessions.agent),
    metric('Total Sessions', data.sessions.total),
    metric('Secure Cookies', data.productionHints.secureCookies),
    metric('SameSite', data.productionHints.sameSite)
  ].join('');
}

async function login() {
  const username = document.getElementById('user').value;
  const password = document.getElementById('pass').value;
  const res = await fetch('/api/v1/auth/login', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ username, password })
  });
  if (!res.ok) {
    overview.innerHTML = metric('login', 'failed');
    return;
  }
  const data = await res.json();
  accessToken = data.access_token;
  await loadOverview();
}

document.getElementById('loginBtn').addEventListener('click', login);
setInterval(loadOverview, 5000);
</script>
</body>
</html>
""");
    }
}
