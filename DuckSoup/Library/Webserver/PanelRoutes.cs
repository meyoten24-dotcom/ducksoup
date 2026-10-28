using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using API;
using API.Database;
using API.Database.Context;
using API.Database.DuckSoup;
using API.Enums;
using API.Server;
using API.ServiceFactory;
using API.Webserver;
using Microsoft.EntityFrameworkCore;
using WatsonWebserver.Core;

namespace DuckSoup.Library.Webserver;

public class PanelRoutes
{
    private static readonly DateTimeOffset StartedAt = DateTimeOffset.UtcNow;
    private readonly IServerManager _serverManager;
    private readonly ISharedObjects _sharedObjects;

    public PanelRoutes(IWebserverManager webserverManager)
    {
        _sharedObjects = ServiceFactory.Load<ISharedObjects>(typeof(ISharedObjects));
        _serverManager = ServiceFactory.Load<IServerManager>(typeof(IServerManager));

        webserverManager.addStaticRoute(HttpMethod.GET, "/panel", PanelRoute);
        webserverManager.addStaticRoute(HttpMethod.GET, "/api/v1/panel/bootstrap", BootstrapRoute);
        webserverManager.addStaticRoute(HttpMethod.GET, "/api/v1/panel/overview", OverviewRoute);
        webserverManager.addStaticRoute(HttpMethod.GET, "/api/v1/panel/global-settings", GetGlobalSettingsRoute);
        webserverManager.addStaticRoute(HttpMethod.PUT, "/api/v1/panel/global-settings", UpdateGlobalSettingsRoute);
        webserverManager.addParameterRoute(HttpMethod.POST, "/api/v1/panel/services/{name}/start", StartServiceRoute);
        webserverManager.addParameterRoute(HttpMethod.POST, "/api/v1/panel/services/{name}/stop", StopServiceRoute);

        webserverManager.addProtectedPrefix("/api/v1/panel", new[]
        {
            UserRole.Authenticated
        });
        webserverManager.addProtectedPrefix("/panel", new[]
        {
            UserRole.Anyone
        });
    }

    private async Task BootstrapRoute(HttpContextBase ctx)
    {
        ctx.Response.ContentType = "application/json";
        ctx.Response.StatusCode = 200;

        var payload = new
        {
            overview = GetOverviewPayload(),
            globalSettings = GetManagedGlobalSettings(),
            services = GetServiceList()
        };

        await ctx.Response.Send(JsonSerializer.Serialize(payload));
    }

    private async Task OverviewRoute(HttpContextBase ctx)
    {
        ctx.Response.ContentType = "application/json";
        ctx.Response.StatusCode = 200;
        await ctx.Response.Send(JsonSerializer.Serialize(GetOverviewPayload()));
    }

    private async Task GetGlobalSettingsRoute(HttpContextBase ctx)
    {
        ctx.Response.ContentType = "application/json";
        ctx.Response.StatusCode = 200;
        await ctx.Response.Send(JsonSerializer.Serialize(GetManagedGlobalSettings()));
    }

    private async Task UpdateGlobalSettingsRoute(HttpContextBase ctx)
    {
        ctx.Response.ContentType = "application/json";

        Dictionary<string, string>? req = JsonSerializer.Deserialize<Dictionary<string, string>>(ctx.Request.DataAsString);
        if (req == null)
        {
            ctx.Response.StatusCode = 400;
            await ctx.Response.Send("{ \"error\": \"invalid payload\" }");
            return;
        }

        string[] allowedKeys =
        {
            "Name", "DebugLevel", "WebserverHost", "WebserverPort"
        };

        foreach (string key in req.Keys)
        {
            if (!allowedKeys.Contains(key))
            {
                ctx.Response.StatusCode = 400;
                await ctx.Response.Send("{ \"error\": \"invalid key: " + key + "\" }");
                return;
            }
        }

        foreach (KeyValuePair<string, string> item in req) DatabaseHelper.SetSetting(item.Key, item.Value);

        ctx.Response.StatusCode = 200;
        await ctx.Response.Send(JsonSerializer.Serialize(new
        {
            status = "ok",
            updated = req.Keys.ToArray(),
            settings = GetManagedGlobalSettings()
        }));
    }

    private async Task StartServiceRoute(HttpContextBase ctx)
    {
        string? name = ctx.Request.Url.Parameters["name"]?.ToString();
        if (string.IsNullOrWhiteSpace(name))
        {
            ctx.Response.StatusCode = 400;
            await ctx.Response.Send("{ \"error\": \"service name missing\" }");
            return;
        }

        _serverManager.Start(name);
        ctx.Response.StatusCode = 200;
        await ctx.Response.Send(JsonSerializer.Serialize(new
        {
            status = "ok",
            action = "start",
            service = name,
            services = GetServiceList()
        }));
    }

    private async Task StopServiceRoute(HttpContextBase ctx)
    {
        string? name = ctx.Request.Url.Parameters["name"]?.ToString();
        if (string.IsNullOrWhiteSpace(name))
        {
            ctx.Response.StatusCode = 400;
            await ctx.Response.Send("{ \"error\": \"service name missing\" }");
            return;
        }

        _serverManager.Stop(name);
        ctx.Response.StatusCode = 200;
        await ctx.Response.Send(JsonSerializer.Serialize(new
        {
            status = "ok",
            action = "stop",
            service = name,
            services = GetServiceList()
        }));
    }

    private object GetOverviewPayload()
    {
        return new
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
            version = FileVersionInfo.GetVersionInfo(Assembly.GetExecutingAssembly().Location).ProductVersion
        };
    }

    private Dictionary<string, string> GetManagedGlobalSettings()
    {
        return DatabaseHelper.GetSettings(new[]
        {
            "Name", "DebugLevel", "WebserverHost", "WebserverPort"
        });
    }

    private List<object> GetServiceList()
    {
        HashSet<string> running = _serverManager.Servers
            .Select(s => s.Service.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        using API.Database.Context.DuckSoup context = new API.Database.Context.DuckSoup();
        return context.Services
            .Include(s => s.LocalMachine_Machine)
            .Include(s => s.RemoteMachine_Machine)
            .Select(s => new
            {
                s.Name,
                s.BindPort,
                s.RemotePort,
                s.AutoStart,
                s.ServerType,
                s.SecurityType,
                running = running.Contains(s.Name),
                local = s.LocalMachine_Machine.Address,
                remote = s.RemoteMachine_Machine.Address
            })
            .ToList<object>();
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
<title>DuckSoup Vanguard-style Panel</title>
<style>
body { font-family: Inter, Segoe UI, Arial, sans-serif; margin: 0; background:#070d1a; color:#e5e7eb; }
.wrap { max-width: 1180px; margin: 24px auto; padding: 0 16px; }
.card { background:#0f172a; border:1px solid #1e293b; border-radius:12px; padding:16px; margin-bottom:12px; }
.grid { display:grid; grid-template-columns: repeat(auto-fit, minmax(140px,1fr)); gap:10px; }
.metric { background:#111827; border:1px solid #374151; border-radius:10px; padding:10px; }
input,button { border-radius:8px; border:1px solid #334155; background:#0b1220; color:#e5e7eb; padding:10px; }
button { background:#2563eb; border:none; cursor:pointer; }
button.danger { background:#b91c1c; }
button.secondary { background:#334155; }
.small { color:#94a3b8; font-size:12px; }
.table { width:100%; border-collapse: collapse; }
.table th,.table td { border-bottom:1px solid #1f2937; padding:10px; text-align:left; font-size:14px; }
.row { display:flex; gap:8px; flex-wrap:wrap; }
textarea { width:100%; min-height:120px; background:#0b1220; color:#e5e7eb; border:1px solid #334155; border-radius:8px; padding:10px; }
</style>
</head>
<body>
<div class="wrap">
  <div class="card">
    <h2 style="margin-top:0">DuckSoup Control Panel</h2>
    <div class="row">
      <input id="user" placeholder="username" />
      <input id="pass" type="password" placeholder="password" />
      <button id="loginBtn">Login</button>
      <button id="refreshBtn" class="secondary">Refresh</button>
    </div>
    <p class="small">لوحة تشغيل مباشرة: sessions + services + global settings.</p>
  </div>

  <div class="card">
    <h3 style="margin-top:0">Overview</h3>
    <div id="overview" class="grid"></div>
  </div>

  <div class="card">
    <h3 style="margin-top:0">Service Control</h3>
    <table class="table">
      <thead><tr><th>Name</th><th>Type</th><th>Ports</th><th>State</th><th>Actions</th></tr></thead>
      <tbody id="servicesBody"></tbody>
    </table>
  </div>

  <div class="card">
    <h3 style="margin-top:0">Global Settings (JSON)</h3>
    <textarea id="settingsJson"></textarea>
    <div class="row" style="margin-top:8px;"><button id="saveSettingsBtn">Save Settings</button></div>
  </div>
</div>
<script>
let accessToken = null;
const overview = document.getElementById('overview');

function metric(label, value) {
  return `<div class="metric"><div class="small">${label}</div><div>${value}</div></div>`;
}

async function api(path, opts = {}) {
  const headers = Object.assign({}, opts.headers || {}, accessToken ? { Authorization: 'Bearer ' + accessToken } : {});
  const response = await fetch(path, Object.assign({}, opts, { headers }));
  return response;
}

function renderOverview(data) {
  overview.innerHTML = [
    metric('Server', data.serverName),
    metric('Version', data.version),
    metric('Uptime (s)', data.uptimeSeconds),
    metric('Gateway Sessions', data.sessions.gateway),
    metric('Download Sessions', data.sessions.download),
    metric('Agent Sessions', data.sessions.agent),
    metric('Total Sessions', data.sessions.total)
  ].join('');
}

function renderServices(services) {
  const tbody = document.getElementById('servicesBody');
  tbody.innerHTML = services.map(s => `
    <tr>
      <td>${s.Name}</td>
      <td>${s.ServerType}/${s.SecurityType}</td>
      <td>${s.BindPort} -> ${s.remote}:${s.RemotePort}</td>
      <td>${s.running ? 'Running' : 'Stopped'}</td>
      <td>
        <button onclick="serviceAction('${s.Name}','start')">Start</button>
        <button class="danger" onclick="serviceAction('${s.Name}','stop')">Stop</button>
      </td>
    </tr>
  `).join('');
}

async function serviceAction(name, action) {
  if (!accessToken) return;
  await api(`/api/v1/panel/services/${encodeURIComponent(name)}/${action}`, { method: 'POST' });
  await refreshAll();
}

async function refreshAll() {
  if (!accessToken) return;
  const res = await api('/api/v1/panel/bootstrap');
  if (!res.ok) {
    overview.innerHTML = metric('status', 'Unauthorized or expired token');
    return;
  }
  const data = await res.json();
  renderOverview(data.overview);
  renderServices(data.services);
  document.getElementById('settingsJson').value = JSON.stringify(data.globalSettings, null, 2);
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
  await refreshAll();
}

async function saveSettings() {
  if (!accessToken) return;
  const raw = document.getElementById('settingsJson').value;
  let payload = {};
  try {
    payload = JSON.parse(raw);
  } catch {
    alert('Invalid JSON');
    return;
  }
  const res = await api('/api/v1/panel/global-settings', {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload)
  });
  if (!res.ok) {
    alert('Save failed');
    return;
  }
  await refreshAll();
}

document.getElementById('loginBtn').addEventListener('click', login);
document.getElementById('refreshBtn').addEventListener('click', refreshAll);
document.getElementById('saveSettingsBtn').addEventListener('click', saveSettings);
setInterval(refreshAll, 5000);
</script>
</body>
</html>
""");
    }
}
