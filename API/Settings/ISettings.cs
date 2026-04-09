namespace API.Settings;

public interface ISettings : IDisposable
{
    string Address { get; set; }
    int? Port { get; set; }
    string Username { get; set; }
    string Password { get; set; }
    string SharDb { get; set; }
    string LogDb { get; set; }
    string AccountDb { get; set; }
    string ProxyDb { get; set; }
    int MaximumPool { get; set; }
    int MinimumPool { get; set; }
    int ConnectionLifetime { get; set; }
    bool WebSecureCookies { get; set; }
    string WebCookieSameSite { get; set; }

    ISettings Init();
}
