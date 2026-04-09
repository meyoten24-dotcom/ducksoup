using System;
using System.Collections.Generic;
using System.Linq;
using API.Database.DuckSoup;

namespace API.Database;

public static class DatabaseHelper
{
    public static string GetSettingOrDefault(string key, string defaultValue)
    {
        using Context.DuckSoup context = new Context.DuckSoup();
        GlobalSetting? setting = context.GlobalSettings.FirstOrDefault(o => o.key == key);

        if (setting != null) return setting.value;

        context.GlobalSettings.Add(new GlobalSetting
        {
            key = key,
            value = defaultValue
        });
        context.SaveChanges();
        return defaultValue;
    }

    public static Dictionary<string, string> GetSettings(IEnumerable<string> keys)
    {
        HashSet<string> keySet = keys.ToHashSet(StringComparer.OrdinalIgnoreCase);

        using Context.DuckSoup context = new Context.DuckSoup();
        return context.GlobalSettings
            .Where(s => keySet.Contains(s.key))
            .ToDictionary(k => k.key, v => v.value);
    }

    public static void SetSetting(string key, string value)
    {
        using Context.DuckSoup context = new Context.DuckSoup();
        GlobalSetting? setting = context.GlobalSettings.FirstOrDefault(o => o.key == key);

        if (setting == null)
        {
            context.GlobalSettings.Add(new GlobalSetting
            {
                key = key,
                value = value
            });
        }
        else
        {
            setting.value = value;
        }

        context.SaveChanges();
    }
}
