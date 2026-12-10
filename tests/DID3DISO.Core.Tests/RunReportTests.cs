using DID3DISO.Core;

namespace DID3DISO.Core.Tests;

public class RunReportTests
{
    [Fact]
    public void Summary_CountsAndLists()
    {
        var r = new RunReport();
        r.Add(new RoomResult("101 Kamar", ResultKind.Created, ViewId: 42));
        r.Add(new RoomResult("102 Dapur", ResultKind.Skipped, "Room is not enclosed"));
        Assert.Equal(2, r.Items.Count);
        Assert.Equal(
            "Created 1, updated 0, skipped 1, failed 0.\n- 102 Dapur: Room is not enclosed",
            r.Summary());
    }

    [Fact]
    public void Summary_Cancelled_AppendsFlag_AndListsFailed()
    {
        var r = new RunReport { Cancelled = true };
        r.Add(new RoomResult("A", ResultKind.Updated));
        r.Add(new RoomResult("B", ResultKind.Failed, "boom"));
        Assert.Equal("Created 0, updated 1, skipped 0, failed 1. Cancelled.\n- B: boom", r.Summary());
    }
}
