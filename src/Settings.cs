using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CoolCurve;

enum FanMode { Auto, Curve, Max }

static class L
{
    public static bool Turkish { get; set; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";
    public static string T(string tr, string en) => Turkish ? tr : en;
    public static string Percent(int value) => Turkish ? $"%{value}" : $"{value}%";
}

sealed class Settings
{
    public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "coolcurve");
    public static readonly string ProfilePath = Path.Combine(Dir, "profile.json");
    static readonly string FilePath = Path.Combine(Dir, "settings.json");
    // Version 0.1 was called tlk-fan.
    static readonly string OldPath = Path.Combine(Path.GetDirectoryName(Dir)!, "tlk-fan", "settings.json");
    static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public FanMode Mode { get; set; }
    public int[] Points { get; set; } = [];
    public int[]? Custom { get; set; } // the user's own curve, kept while a preset is on
    public bool HeatAlert { get; set; } = true;
    public bool QuietOnBattery { get; set; }
    public bool Hotkey { get; set; }
    // What to go back to when the charger returns; null when the battery rule is not at work.
    public Choice? BeforeBattery { get; set; }
    public bool? Turkish { get; set; }
    // True while the fans are ours. Still true at launch means the last run ended without handing them back.
    public bool Held { get; set; }

    [JsonIgnore]
    public bool InMemory { get; init; }

    public static Settings Load()
    {
        var path = File.Exists(FilePath) ? FilePath : OldPath;
        if (!File.Exists(path)) return new();
        try
        {
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Options) ?? new();
            if (s.Custom == null && Choices.Of(FanMode.Curve, FanCurve.Normalize(s.Points)) == Choice.Custom) s.Custom = s.Points;
            return s;
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            try { File.Copy(path, path + ".bad", true); } catch (IOException) { }
            return new() { Held = true }; // unknown state: hand the fans back to be safe
        }
    }

    public void Save()
    {
        if (InMemory) return;
        lock (this)
        {
            Directory.CreateDirectory(Dir);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Options));
            File.Move(tmp, FilePath, true);
        }
    }
}
