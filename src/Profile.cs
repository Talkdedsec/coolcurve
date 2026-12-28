using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml;
using System.Xml.Linq;

namespace CoolCurve;

enum WriteMode { Set, And, Or }

record SpeedOverride(double Percent, int Value, bool ForRead, bool ForWrite);

record FanSpec(string Name, int ReadRegister, int WriteRegister, int Min, int Max, int ReadMin, int ReadMax,
    int? ResetValue, List<SpeedOverride> Overrides)
{
    // Min may be above Max: some controllers count down.
    public int ToRaw(double percent) =>
        Overrides.FirstOrDefault(o => o.ForWrite && o.Percent == percent)?.Value
        ?? (int)Math.Round(Min + (Max - Min) * percent / 100);

    public int ToPercent(int raw) =>
        (int)Math.Round(Overrides.FirstOrDefault(o => o.ForRead && o.Value == raw)?.Percent
        ?? Math.Clamp(100.0 * (raw - ReadMin) / (ReadMax - ReadMin), 0, 100));
}

record RegisterWrite(int Register, int Value, WriteMode Mode, bool EverySpeedWrite, int? ResetValue, WriteMode ResetMode);

// Tells which EC registers drive the fans of one laptop model.
record FanProfile(string Model, bool Words, int CriticalTemp, List<FanSpec> Fans, List<RegisterWrite> Writes)
{
    static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    // Accepts our own JSON and the FanControlConfigV2 XML layout that NBFC users already have.
    public static FanProfile Parse(string text)
    {
        FanProfile profile;
        try
        {
            profile = text.TrimStart('\uFEFF', ' ', '\r', '\n', '\t').StartsWith('<')
                ? FromXml(text)
                : JsonSerializer.Deserialize<FanProfile>(text, Options) ?? throw new JsonException();
        }
        catch (Exception e) when (e is JsonException or XmlException or FormatException or OverflowException or ArgumentException)
        {
            throw new InvalidDataException(L.T("Profil dosyası okunamadı.", "The profile file could not be read."), e);
        }
        profile.Validate();
        return profile;
    }

    void Validate()
    {
        static void Need(bool ok) { if (!ok) throw new InvalidDataException(L.T("Profil dosyasında geçersiz değer var.", "The profile file has invalid values.")); }
        var (lastRegister, maxValue) = Words ? (254, 65535) : (255, 255);
        bool Register(int r) => r >= 0 && r <= lastRegister;
        bool Value(int v) => v >= 0 && v <= maxValue;
        Need(Fans.Count is > 0 and <= 8 && CriticalTemp is >= 40 and <= 110);
        foreach (var f in Fans)
        {
            Need(Register(f.ReadRegister) && Register(f.WriteRegister));
            Need(Value(f.Min) && Value(f.Max) && f.Min != f.Max && Value(f.ReadMin) && Value(f.ReadMax) && f.ReadMin != f.ReadMax);
            Need(f.ResetValue is not { } r || Value(r));
            Need(f.Overrides.All(o => Value(o.Value) && o.Percent is >= 0 and <= 100));
        }
        Need(Writes.All(w => w.Register is >= 0 and <= 255 && w.Value is >= 0 and <= 255 && w.ResetValue is null or (>= 0 and <= 255)));
    }

    static FanProfile FromXml(string text)
    {
        using var reader = XmlReader.Create(new StringReader(text), new() { DtdProcessing = DtdProcessing.Prohibit });
        var root = XDocument.Load(reader).Root!;
        if (root.Name.LocalName != "FanControlConfigV2") throw new FormatException();

        static string? Str(XElement e, string name) => e.Element(name)?.Value.Trim() is { Length: > 0 } s ? s : null;
        static int Int(XElement e, string name, int fallback = 0) => Str(e, name) is { } s ? int.Parse(s, CultureInfo.InvariantCulture) : fallback;
        static bool Bool(XElement e, string name) => Str(e, name) is { } s && XmlConvert.ToBoolean(s);
        static WriteMode Mode(XElement e, string name) => Str(e, name) is { } s ? Enum.Parse<WriteMode>(s) : WriteMode.Set;

        var fans = root.Elements("FanConfigurations").Elements("FanConfiguration").Select((f, i) =>
        {
            var (min, max) = (Int(f, "MinSpeedValue"), Int(f, "MaxSpeedValue"));
            var split = Bool(f, "IndependentReadMinMaxValues");
            return new FanSpec(
                Str(f, "FanDisplayName") ?? $"Fan {i + 1}", Int(f, "ReadRegister"), Int(f, "WriteRegister"), min, max,
                split ? Int(f, "MinSpeedValueRead") : min, split ? Int(f, "MaxSpeedValueRead") : max,
                Bool(f, "ResetRequired") ? Int(f, "FanSpeedResetValue") : null,
                [.. f.Elements("FanSpeedPercentageOverrides").Elements("FanSpeedPercentageOverride").Select(o =>
                {
                    var target = Str(o, "TargetOperation") ?? "ReadWrite";
                    return new SpeedOverride(double.Parse(Str(o, "FanSpeedPercentage") ?? "0", CultureInfo.InvariantCulture),
                        Int(o, "FanSpeedValue"), target != "Write", target != "Read");
                })]);
        });
        var writes = root.Elements("RegisterWriteConfigurations").Elements("RegisterWriteConfiguration").Select(w => new RegisterWrite(
            Int(w, "Register"), Int(w, "Value"), Mode(w, "WriteMode"), Str(w, "WriteOccasion") == "OnWriteFanSpeed",
            Bool(w, "ResetRequired") ? Int(w, "ResetValue") : null, Mode(w, "ResetWriteMode")));
        return new(Str(root, "NotebookModel") ?? "?", Bool(root, "ReadWriteWords"), Int(root, "CriticalTemperature", 75), [.. fans], [.. writes]);
    }
}
