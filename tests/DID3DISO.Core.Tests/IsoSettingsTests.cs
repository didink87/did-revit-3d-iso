using DID3DISO.Core;

namespace DID3DISO.Core.Tests;

public class IsoSettingsTests
{
    [Fact]
    public void Defaults_MatchSpec()
    {
        var s = new IsoSettings();
        Assert.Equal(IsoMode.IsolateRoom, s.Mode);
        Assert.Equal(Viewpoint.SE, s.Viewpoint);
        Assert.Equal(300, s.SideMarginMm);
        Assert.Equal(150, s.BottomOffsetMm);
        Assert.Equal(-50, s.TopOffsetMm);
        Assert.Null(s.ViewTemplateName);
        Assert.Equal("3D ISO - {Number} {Name}", s.NamePattern);
    }

    [Fact]
    public void Json_RoundTrip_PreservesAll()
    {
        var s = new IsoSettings
        {
            Mode = IsoMode.BoxOnly,
            Viewpoint = Viewpoint.NW,
            SideMarginMm = 450.5,
            BottomOffsetMm = 0,
            TopOffsetMm = 120,
            ViewTemplateName = "DID Iso",
            NamePattern = "ISO {Name} ({Number})",
        };
        string json = SettingsStore.ToJson(s);
        Assert.Contains("\"BoxOnly\"", json);
        Assert.Contains("\"NW\"", json);
        Assert.Equal(s, SettingsStore.FromJson(json));
    }

    [Fact]
    public void Load_MissingOrCorruptFile_ReturnsDefaults()
    {
        string dir = Path.Combine(Path.GetTempPath(), "DID3DISO.Tests." + Guid.NewGuid().ToString("N"));
        try
        {
            string missing = Path.Combine(dir, "nope", "settings.json");
            Assert.Equal(new IsoSettings(), SettingsStore.Load(missing));

            Directory.CreateDirectory(dir);
            string corrupt = Path.Combine(dir, "corrupt.json");
            File.WriteAllText(corrupt, "{ not json !!");
            Assert.Equal(new IsoSettings(), SettingsStore.Load(corrupt));

            string empty = Path.Combine(dir, "empty.json");
            File.WriteAllText(empty, "");
            Assert.Equal(new IsoSettings(), SettingsStore.Load(empty));

            string nullJson = Path.Combine(dir, "null.json");
            File.WriteAllText(nullJson, "null");
            Assert.Equal(new IsoSettings(), SettingsStore.Load(nullJson));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void SaveThenLoad_CreatesDirectory_AndRoundTrips()
    {
        string dir = Path.Combine(Path.GetTempPath(), "DID3DISO.Tests." + Guid.NewGuid().ToString("N"));
        try
        {
            string path = Path.Combine(dir, "sub", "settings.json");
            var s = new IsoSettings { Viewpoint = Viewpoint.NE, TopOffsetMm = 10 };
            SettingsStore.Save(path, s);
            Assert.True(File.Exists(path));
            Assert.Equal(s, SettingsStore.Load(path));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void DefaultPath_IsUnderAppData()
    {
        string expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DID3DISO", "settings.json");
        Assert.Equal(expected, SettingsStore.DefaultPath);
    }
    [Fact]
    public void FromJson_PartialJson_KeepsDefaults()
    {
        Assert.Equal(new IsoSettings { Mode = IsoMode.BoxOnly }, SettingsStore.FromJson("{\"Mode\":\"BoxOnly\"}"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("null")]
    [InlineData("{ not json !!")]
    [InlineData("[1,2]")]
    [InlineData("{\"SideMarginMm\":\"abc\"}")]
    [InlineData("{\"Viewpoint\":\"XX\"}")]
    public void FromJson_InvalidInput_ReturnsDefaults(string? json)
    {
        Assert.Equal(new IsoSettings(), SettingsStore.FromJson(json!));
    }

    [Theory]
    [InlineData("{\"Mode\":7}")]
    [InlineData("{\"Viewpoint\":99}")]
    [InlineData("{\"Viewpoint\":1}")]
    public void FromJson_IntegerEnums_Rejected_ReturnsDefaults(string json)
    {
        var s = SettingsStore.FromJson(json);
        Assert.Equal(new IsoSettings(), s);
        Assert.True(Enum.IsDefined(s.Mode));
        Assert.True(Enum.IsDefined(s.Viewpoint));
    }
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("null")]
    [InlineData("{ not json !!")]
    [InlineData("[1,2]")]
    [InlineData("{\"SideMarginMm\":\"abc\"}")]
    [InlineData("{\"Viewpoint\":\"XX\"}")]
    [InlineData("{\"Mode\":7}")]
    [InlineData("{\"Viewpoint\":1}")]
    public void TryFromJson_InvalidInput_ReturnsFalseAndDefaults(string? json)
    {
        Assert.False(SettingsStore.TryFromJson(json!, out var s));
        Assert.Equal(new IsoSettings(), s);
    }

    [Fact]
    public void TryFromJson_Valid_ReturnsTrue()
    {
        var expected = new IsoSettings { Mode = IsoMode.BoxOnly, Viewpoint = Viewpoint.NW, SideMarginMm = 120, ViewTemplateName = "T" };
        Assert.True(SettingsStore.TryFromJson(SettingsStore.ToJson(expected), out var s));
        Assert.Equal(expected, s);
        Assert.True(SettingsStore.TryFromJson("{\"Mode\":\"BoxOnly\"}", out var partial));
        Assert.Equal(new IsoSettings { Mode = IsoMode.BoxOnly }, partial);
        Assert.True(SettingsStore.TryFromJson("{\"NamePattern\":null}", out var np));
        Assert.Equal(IsoSettings.DefaultNamePattern, np.NamePattern);
    }
}
