using System.Text.Json;
using System.Text.Json.Serialization;

namespace DID3DISO.Core;

/// <summary>IsolateRoom hides every host element outside the room; BoxOnly only applies the section box.</summary>
public enum IsoMode { IsolateRoom, BoxOnly }

/// <summary>User settings (lengths in mm). Defaults per Global Constraints.</summary>
public sealed record IsoSettings
{
    public const string DefaultNamePattern = "3D ISO - {Number} {Name}";

    public IsoMode Mode { get; init; } = IsoMode.IsolateRoom;
    public Viewpoint Viewpoint { get; init; } = Viewpoint.SE;
    public double SideMarginMm { get; init; } = 300;
    /// <summary>Distance below the room's min Z.</summary>
    public double BottomOffsetMm { get; init; } = 150;
    /// <summary>Added to the room's max Z.</summary>
    public double TopOffsetMm { get; init; } = -50;
    public string? ViewTemplateName { get; init; }
    public string NamePattern { get; init; } = DefaultNamePattern;
}

public static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DID3DISO", "settings.json");

    /// <summary>Reads settings; a missing, unreadable or corrupt file yields defaults. Never throws.</summary>
    public static IsoSettings Load(string path)
    {
        try
        {
            return File.Exists(path) ? FromJson(File.ReadAllText(path)) : new IsoSettings();
        }
        catch (Exception)
        {
            return new IsoSettings();
        }
    }

    /// <summary>Writes settings as JSON, creating the directory if needed.</summary>
    public static void Save(string path, IsoSettings s)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, ToJson(s));
    }

    public static string ToJson(IsoSettings s) => JsonSerializer.Serialize(s, Options);

    /// <summary>
    /// Parses JSON. Never throws: null, empty, malformed or wrong-typed input, unknown or integer enum
    /// values all yield defaults. Missing keys keep their defaults.
    /// </summary>
    public static IsoSettings FromJson(string json) => TryFromJson(json, out var s) ? s : new IsoSettings();

    /// <summary>
    /// Parses JSON. Never throws. False (and defaults in <paramref name="s"/>) for null, empty, malformed or
    /// wrong-typed input and unknown or integer enum values. Missing keys keep their defaults (still true).
    /// </summary>
    public static bool TryFromJson(string json, out IsoSettings s)
    {
        s = new IsoSettings();
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            var parsed = JsonSerializer.Deserialize<IsoSettings>(json, Options);
            if (parsed is null || !Enum.IsDefined(parsed.Mode) || !Enum.IsDefined(parsed.Viewpoint)) return false;
            // An explicit "NamePattern": null would violate the non-nullable contract.
            s = parsed.NamePattern is null ? parsed with { NamePattern = IsoSettings.DefaultNamePattern } : parsed;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
