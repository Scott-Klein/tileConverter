using System;
using System.IO;
using System.Text.Json;

namespace TmpConverterUI
{
  public class UserSettings
  {
    public string InputFolder { get; set; }
    public string OutputFolder { get; set; }
    public string PalettePath { get; set; }

    private static string SettingsPath => Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
      "tileConverter", "settings.json");

    public static UserSettings Load()
    {
      try
      {
        var path = SettingsPath;
        if (File.Exists(path))
        {
          var json = File.ReadAllText(path);
          return JsonSerializer.Deserialize<UserSettings>(json) ?? new UserSettings();
        }
      }
      catch { }
      return new UserSettings();
    }

    public static void Save(UserSettings settings)
    {
      try
      {
        var path = SettingsPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
      }
      catch { }
    }
  }
}
