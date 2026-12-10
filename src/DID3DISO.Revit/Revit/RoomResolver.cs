using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using DID3DISO.Core;

namespace DID3DISO.Revit;

/// <summary>A room to process. Room lives in the host or in a linked document; ToHost maps its coordinates to the host.</summary>
public sealed record RoomTarget(Room Room, RevitLinkInstance? Link, Transform ToHost, string Key, string Label);

public static class RoomResolver
{
    public const string NotPlaced = "Room is not placed";
    public const string NotEnclosed = "Room is not enclosed";
    public const string TagNoRoom = "Tag has no room";

    /// <summary>Turns selected room tags and rooms into targets (dedup by Key). Other elements are ignored silently.
    /// Unusable rooms/tags are reported as Skipped.</summary>
    public static IReadOnlyList<RoomTarget> Resolve(Document doc, IEnumerable<ElementId> ids, RunReport report)
    {
        var result = new List<RoomTarget>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var id in ids)
        {
            var e = doc.GetElement(id);
            Room? room;
            RevitLinkInstance? link = null;

            if (e is RoomTag tag)
            {
                (room, link) = RoomOfTag(doc, tag);
                if (room is null)
                {
                    if (seen.Add("tag|" + tag.UniqueId))
                        report.Add(new RoomResult($"Room tag {tag.Id.Value}", ResultKind.Skipped, TagNoRoom));
                    continue;
                }
            }
            else if (e is Room r) room = r;
            else continue;

            var target = Make(room, link);
            if (!seen.Add(target.Key)) continue;

            if (room.Location is null) report.Add(new RoomResult(target.Label, ResultKind.Skipped, NotPlaced));
            else if (room.Area <= 0) report.Add(new RoomResult(target.Label, ResultKind.Skipped, NotEnclosed));
            else result.Add(target);
        }
        return result;
    }

    /// <summary>Rebuilds a target from its Key (host "roomUid" or "linkUid|roomUid"); null when it no longer resolves.</summary>
    public static RoomTarget? FromKey(Document doc, string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        int bar = key.IndexOf('|');
        if (bar < 0)
            return doc.GetElement(key) is Room r ? Make(r, null) : null;

        if (doc.GetElement(key[..bar]) is not RevitLinkInstance link) return null;
        var linkDoc = link.GetLinkDocument();
        if (linkDoc?.GetElement(key[(bar + 1)..]) is not Room lr) return null;
        return Make(lr, link);
    }

    private static (Room? Room, RevitLinkInstance? Link) RoomOfTag(Document doc, RoomTag tag)
    {
        if (!tag.IsTaggingLink)
            return (doc.GetElement(tag.TaggedLocalRoomId) as Room, null);

        var lid = tag.TaggedRoomId;
        if (lid is null || doc.GetElement(lid.LinkInstanceId) is not RevitLinkInstance link) return (null, null);
        var room = link.GetLinkDocument()?.GetElement(lid.LinkedElementId) as Room;
        return room is null ? (null, null) : (room, link);
    }

    private static RoomTarget Make(Room room, RevitLinkInstance? link)
    {
        string key = link is null ? room.UniqueId : link.UniqueId + "|" + room.UniqueId;
        var toHost = link?.GetTotalTransform() ?? Transform.Identity;
        return new RoomTarget(room, link, toHost, key, Label(room));
    }

    private static string Label(Room room)
    {
        string name = room.get_Parameter(BuiltInParameter.ROOM_NAME)?.AsString() ?? "";
        return $"{room.Number} {name}".Trim();
    }
}
