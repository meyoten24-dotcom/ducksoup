#region

using System.IO;
using API.ServiceFactory;
using API.Settings;
using Newtonsoft.Json;
using Serilog;

#endregion

namespace DuckSoup.Library.Settings;

public class SettingsManager : ISettingsManager
{
    public SettingsManager()
    {
        ServiceFactory.Register<ISettingsManager>(typeof(ISettingsManager), this);

        if (!File.Exists(@"./Settings.json"))
        {
            Settings = new Settings().Init();
            File.WriteAllText(@"./Settings.json",
                JsonConvert.SerializeObject(Settings, Formatting.Indented));
            Log.Warning("Settings.json created. Please stop the Proxy and configure the file.");
        }

        // if a config file exists deserialize and initialize it
        Settings = JsonConvert.DeserializeObject<Settings>(File.ReadAllText(@"./Settings.json")) ?? new Settings();
        NormalizeAndPersistSettings();
    }

    public ISettings Settings { get; private set; }

    public void Dispose()
    {
        Settings = null;
    }

    private void NormalizeAndPersistSettings()
    {
        bool updated = false;

        if (string.IsNullOrWhiteSpace(Settings.WebCookieSameSite))
        {
            Settings.WebCookieSameSite = "Lax";
            updated = true;
        }

        if (updated)
        {
            File.WriteAllText(@"./Settings.json", JsonConvert.SerializeObject(Settings, Formatting.Indented));
            Log.Information("Settings.json was normalized with missing defaults.");
        }
    }
}
