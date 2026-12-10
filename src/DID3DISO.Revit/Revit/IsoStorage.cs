using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using DID3DISO.Core;

namespace DID3DISO.Revit;

/// <summary>DID3DISO state stored on a view: the room it shows, the settings used and the elements DID3DISO hid.
/// <see cref="SettingsValid"/> is false when the stored settings JSON could not be read (Settings then holds defaults).</summary>
public sealed record IsoRecord(string RoomKey, IsoSettings Settings, IList<ElementId> HiddenIds, bool SettingsValid = true);

/// <summary>Extensible Storage for <see cref="IsoRecord"/>. Note: View.Duplicate copies the entity (docs/spike-notes.md),
/// so several views can carry the same RoomKey.</summary>
public static class IsoStorage
{
    public static readonly Guid SchemaGuid = new("D3D150A1-7C2E-4B8F-9A61-3E5F2B7C9D10");
    public const string SchemaName = "DID3DISO_View";
    public const string Vendor = "DIDV";
    public const int Version = 1;

    private const string FVersion = "SchemaVersion";
    private const string FRoomKey = "RoomKey";
    private const string FSettings = "SettingsJson";
    private const string FHidden = "HiddenIds";

    private static readonly object Gate = new();

    /// <summary>The schema, created on first use (Lookup first, so it is built once per Revit process).</summary>
    private static Schema GetOrCreateSchema()
    {
        lock (Gate)
        {
            var existing = Schema.Lookup(SchemaGuid);
            if (existing is not null) return existing;

            var b = new SchemaBuilder(SchemaGuid);
            b.SetSchemaName(SchemaName);
            b.SetVendorId(Vendor);
            b.SetReadAccessLevel(AccessLevel.Public);
            b.SetWriteAccessLevel(AccessLevel.Public);
            b.AddSimpleField(FVersion, typeof(int));
            b.AddSimpleField(FRoomKey, typeof(string));
            b.AddSimpleField(FSettings, typeof(string));
            b.AddArrayField(FHidden, typeof(ElementId));
            return b.Finish();
        }
    }

    /// <summary>Writes (replaces) the record on the view. Call inside a transaction.</summary>
    public static void Write(View3D v, IsoRecord r)
    {
        var schema = GetOrCreateSchema();
        var e = new Entity(schema);
        e.Set(FVersion, Version);
        e.Set(FRoomKey, r.RoomKey);
        e.Set(FSettings, SettingsStore.ToJson(r.Settings));
        e.Set<IList<ElementId>>(FHidden, new List<ElementId>(r.HiddenIds));
        v.SetEntity(e);
    }

    /// <summary>The record on the view, or null when the view has none.</summary>
    public static IsoRecord? Read(View v)
    {
        var schema = Schema.Lookup(SchemaGuid);
        if (schema is null) return null;
        var e = v.GetEntity(schema);
        if (e is null || !e.IsValid()) return null;

        var key = e.Get<string>(FRoomKey) ?? "";
        bool valid = SettingsStore.TryFromJson(e.Get<string>(FSettings) ?? "", out var settings);
        var hidden = e.Get<IList<ElementId>>(FHidden) ?? new List<ElementId>();
        return new IsoRecord(key, settings, new List<ElementId>(hidden), valid);
    }

    /// <summary>All non-template 3D views carrying a record, ordered by ElementId ascending.</summary>
    public static IReadOnlyList<View3D> FindViews(Document doc)
    {
        if (Schema.Lookup(SchemaGuid) is null) return Array.Empty<View3D>();
        return new FilteredElementCollector(doc).OfClass(typeof(View3D)).Cast<View3D>()
            .Where(v => !v.IsTemplate && Read(v) is not null)
            .OrderBy(v => v.Id.Value)
            .ToList();
    }

    /// <summary>Views whose record has <paramref name="roomKey"/>, ordered by ElementId ascending.</summary>
    public static IReadOnlyList<View3D> FindViews(Document doc, string roomKey) =>
        FindViews(doc).Where(v => Read(v)?.RoomKey == roomKey).ToList();
}
