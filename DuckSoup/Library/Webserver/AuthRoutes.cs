using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using API.Database.DuckSoup;
using API.Enums;
using API.ServiceFactory;
using API.Services;
using API.Settings;
using API.Webserver;
using Newtonsoft.Json;
using WatsonWebserver.Core;
using JsonSerializer = System.Text.Json.JsonSerializer;

namespace DuckSoup.Library.Webserver;

public class AuthRoutes
{
    private readonly IAuthService _authService;
    private readonly ISettings _settings;
    private readonly IUserService _userService;

    public AuthRoutes(IWebserverManager webserverManager)
    {
        _authService = ServiceFactory.Load<IAuthService>(typeof(IAuthService));
        _userService = ServiceFactory.Load<IUserService>(typeof(IUserService));
        _settings = ServiceFactory.Load<ISettingsManager>(typeof(ISettingsManager)).Settings;

        webserverManager.addStaticRoute(HttpMethod.POST, "/api/v1/auth/login", LoginRoute);
        webserverManager.addStaticRoute(HttpMethod.POST, "/api/v1/auth/logout", LogoutRoute);
        webserverManager.addStaticRoute(HttpMethod.GET, "/api/v1/auth/invalidate", InvalidateRoute);
        webserverManager.addStaticRoute(HttpMethod.GET, "/api/v1/auth/refresh", RefreshRoute);
        webserverManager.addStaticRoute(HttpMethod.GET, "/api/v1/auth/me", UserInfoRoute);

        webserverManager.addProtectedPrefix("/api/v1/auth/login", new[]
        {
            UserRole.Anonymous
        });
        webserverManager.addProtectedPrefix("/api/v1/auth/logout", new[]
        {
            UserRole.Authenticated
        });
        webserverManager.addProtectedPrefix("/api/v1/auth/invalidate", new[]
        {
            UserRole.Authenticated
        });
        webserverManager.addProtectedPrefix("/api/v1/auth/refresh", new[]
        {
            UserRole.Anyone
        });
        webserverManager.addProtectedPrefix("/api/v1/auth/me", new[]
        {
            UserRole.Authenticated
        });
    }

    private async Task UserInfoRoute(HttpContextBase ctx)
    {
        ctx.Response.ContentType = "application/json";

        if (ctx.Metadata is not User user)
        {
            ctx.Response.StatusCode = 401;
            await ctx.Response.Send();
            return;
        }

        ctx.Response.StatusCode = 200;
        await ctx.Response.Send(JsonSerializer.Serialize(user));
    }

    private async Task RefreshRoute(HttpContextBase ctx)
    {
        ctx.Response.ContentType = "application/json";

        bool hasCookie = ctx.Request.HeaderExists("Cookie");
        if (!hasCookie)
        {
            ctx.Response.StatusCode = 401;
            await ctx.Response.Send();
            return;
        }

        string[] cookies = ctx.Request.Headers["Cookie"].Split(";");
        string refreshToken = null;
        foreach (string cookie in cookies)
        {
            string[] split = cookie.Split("=");
            if (split.Length != 2) continue;

            if (!split[0].Trim().Equals("refresh_token")) continue;

            refreshToken = split[1].Trim();
            break;
        }

        if (refreshToken == null)
        {
            ctx.Response.StatusCode = 401;
            await ctx.Response.Send();
            return;
        }

        IAuthPayload? refreshPayload = _authService.CheckRefreshToken(refreshToken);
        if (refreshPayload == null)
        {
            ctx.Response.StatusCode = 401;
            await ctx.Response.Send();
            return;
        }

        User? user = _userService.GetUser(refreshPayload.aud);
        if (user == null || user.tokenVersion != refreshPayload.version)
        {
            ctx.Response.StatusCode = 401;
            await ctx.Response.Send();
            return;
        }

        string accessToken = _authService.GenerateAccessToken(user);

        ctx.Response.StatusCode = 200;
        await ctx.Response.Send("{ \"access_token\": \"" + accessToken + "\"}");
    }

    private async Task InvalidateRoute(HttpContextBase ctx)
    {
        ctx.Response.ContentType = "application/json";

        if (ctx.Metadata is not User user)
        {
            ctx.Response.StatusCode = 401;
            await ctx.Response.Send();
            return;
        }

        user.tokenVersion += 1;
        _userService.AddUser(user);

        string accessToken = _authService.GenerateAccessToken(user);
        string refreshToken = _authService.GenerateRefreshToken(user);

        ctx.Response.Headers["Set-Cookie"] = BuildRefreshCookie(refreshToken, false);
        ctx.Response.StatusCode = 200;
        await ctx.Response.Send("{ \"access_token\": \"" + accessToken + "\"}");
    }

    private async Task LogoutRoute(HttpContextBase ctx)
    {
        ctx.Response.ContentType = "application/json";

        if (ctx.Metadata is not User)
        {
            ctx.Response.StatusCode = 401;
            await ctx.Response.Send();
            return;
        }

        ctx.Response.Headers["Set-Cookie"] = BuildRefreshCookie("deleted", true);
        ctx.Response.StatusCode = 200;
        await ctx.Response.Send("{ \"status\": \"ok\"}");
    }

    private async Task LoginRoute(HttpContextBase ctx)
    {
        ctx.Response.ContentType = "application/json";

        LoginRequest? req;
        try
        {
            req = JsonConvert.DeserializeObject<LoginRequest>(ctx.Request.DataAsString);

            if (req == null || req.Username == null || req.Password == null ||
                req.Username.Replace(" ", "").Length == 0 ||
                req.Password.Replace(" ", "").Length == 0)
            {
                ctx.Response.StatusCode = 400;
                await ctx.Response.Send();
                return;
            }
        }
        catch (Exception)
        {
            ctx.Response.StatusCode = 400;
            await ctx.Response.Send();
            return;
        }

        User? user = _userService.GetUser(req.Username);
        if (user == null)
        {
            ctx.Response.StatusCode = 400;
            await ctx.Response.Send();
            return;
        }

        if (!_userService.VerifyPassword(req.Password, user.passwordHash, user.passwordSalt))
        {
            ctx.Response.StatusCode = 400;
            await ctx.Response.Send();
            return;
        }

        string accessToken = _authService.GenerateAccessToken(user);
        string refreshToken = _authService.GenerateRefreshToken(user);

        ctx.Response.Headers["Set-Cookie"] = BuildRefreshCookie(refreshToken, false);
        ctx.Response.StatusCode = 200;
        await ctx.Response.Send("{ \"access_token\": \"" + accessToken + "\"}");
    }

    private string BuildRefreshCookie(string token, bool expire)
    {
        List<string> options = new List<string>
        {
            $"refresh_token={token}",
            "HttpOnly",
            "Path=/",
            $"SameSite={_settings.WebCookieSameSite}"
        };

        if (_settings.WebSecureCookies) options.Add("Secure");

        if (expire) options.Add("expires=Thu, 01 Jan 1970 00:00:00 GMT");

        return string.Join("; ", options);
    }
}

// do not make an abstract class - it will crash the serialization
internal class LoginRequest
{
    public LoginRequest(string username, string password)
    {
        Username = username;
        Password = password;
    }

    public string Username { get; }
    public string Password { get; }
}
