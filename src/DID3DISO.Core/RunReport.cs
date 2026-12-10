using System.Text;

namespace DID3DISO.Core;

public enum ResultKind { Created, Updated, Skipped, Failed }

public sealed record RoomResult(string Label, ResultKind Kind, string? Reason = null, long? ViewId = null);

public sealed class RunReport
{
    private readonly List<RoomResult> _items = new();

    public IReadOnlyList<RoomResult> Items => _items;

    public bool Cancelled { get; set; }

    public void Add(RoomResult r) => _items.Add(r);

    /// <summary>First line: counts (+ " Cancelled."); then "- {Label}: {Reason}" for each Skipped/Failed. Lines joined with "\n".</summary>
    public string Summary()
    {
        int Count(ResultKind k) => _items.Count(i => i.Kind == k);

        var sb = new StringBuilder();
        sb.Append($"Created {Count(ResultKind.Created)}, updated {Count(ResultKind.Updated)}, " +
                  $"skipped {Count(ResultKind.Skipped)}, failed {Count(ResultKind.Failed)}.");
        if (Cancelled) sb.Append(" Cancelled.");
        foreach (var i in _items.Where(i => i.Kind is ResultKind.Skipped or ResultKind.Failed))
            sb.Append('\n').Append($"- {i.Label}: {i.Reason}");
        return sb.ToString();
    }
}
