using DID3DISO.Core;

namespace DID3DISO.Core.Tests;

public class ViewNamingTests
{
    [Fact]
    public void Format_ReplacesTokens_AndStripsForbidden()
    {
        Assert.Equal("3D ISO - 101 Kamar Utama",
            ViewNaming.Format("3D ISO - {Number} {Name}", "101", "Kamar [Utama]"));
    }

    [Fact]
    public void Format_StripsAllForbiddenChars()
    {
        Assert.Equal("ab", ViewNaming.Format("{Name}", "", "a\\:{}[]|;<>?`~b"));
    }

    [Fact]
    public void Format_EmptyResult_Fallback()
    {
        Assert.Equal("3D ISO", ViewNaming.Format("{Number} {Name}", "", ""));
        Assert.Equal("3D ISO", ViewNaming.Format("  [] ", "1", "x"));
    }

    [Fact]
    public void MakeUnique_AppendsCounter()
    {
        var existing = new HashSet<string> { "3D ISO - 101 Kamar", "3d iso - 101 kamar (2)" };
        Assert.Equal("3D ISO - 101 Kamar (3)", ViewNaming.MakeUnique("3D ISO - 101 Kamar", existing));
    }

    [Fact]
    public void MakeUnique_FreeName_Unchanged()
    {
        var existing = new HashSet<string> { "Other" };
        Assert.Equal("3D ISO - 101 Kamar", ViewNaming.MakeUnique("3D ISO - 101 Kamar", existing));
    }
}
