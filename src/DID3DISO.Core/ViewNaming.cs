using System.Text;

namespace DID3DISO.Core;

public static class ViewNaming
{
    public const string Fallback = "3D ISO";

    // Characters Revit rejects in view names.
    private const string Forbidden = "\\:{}[]|;<>?`~";

    /// <summary>Replaces {Number}/{Name}, strips forbidden chars, collapses double spaces, trims; empty → "3D ISO".</summary>
    public static string Format(string pattern, string number, string name)
    {
        string raw = (pattern ?? string.Empty)
            .Replace("{Number}", number ?? string.Empty)
            .Replace("{Name}", name ?? string.Empty);

        var sb = new StringBuilder(raw.Length);
        foreach (char c in raw)
        {
            if (Forbidden.IndexOf(c) >= 0) continue;
            if (c == ' ' && sb.Length > 0 && sb[^1] == ' ') continue;
            sb.Append(c);
        }

        string result = sb.ToString().Trim();
        return result.Length == 0 ? Fallback : result;
    }

    /// <summary>Returns <paramref name="baseName"/>, or "baseName (n)" with the lowest n ≥ 2 not in <paramref name="existing"/> (case-insensitive).</summary>
    public static string MakeUnique(string baseName, ISet<string> existing)
    {
        var taken = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(baseName)) return baseName;
        for (int n = 2; ; n++)
        {
            string candidate = $"{baseName} ({n})";
            if (!taken.Contains(candidate)) return candidate;
        }
    }
}
