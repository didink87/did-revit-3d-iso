# Revit API spike notes (Revit 2026.3)

Observed by `tests/DID3DISO.Revit.Tests/SpikeTests.cs` (6/6 passed, 2026-12-10). All lengths in feet. Every spec assumption held; no assertion had to be changed.

- **DefaultIsometric_ForwardIsSE** — `View3D.CreateIsometric` gives Forward = (-0.57735, +0.57735, -0.57735) = normalize(-1, +1, -1), Up = (-0.40825, +0.40825, +0.81650). So the default isometric already looks from the SE (eye at +X, -Y, +Z).
- **RotatedSectionBox_RoundTrips** — `SetSectionBox` with a Transform rotated 30° about Z (origin (10,5,0), Min (-3,-2,-1), Max (3,2,4)) round-trips exactly: `GetSectionBox()` returns the same origin, basis and local Min/Max (1e-6), and `IsSectionBoxActive` is true. Revit keeps the rotated box; no re-axis to world.
- **CreateViaOffset_ArcLoop_Works** — for a **counter-clockwise** loop (seen from +Z) with normal `XYZ.BasisZ`, a **positive** distance offsets **outward**: area 89.27 -> 128.55 sq ft at +1.0, 57.14 at -1.0. The result keeps 4 curves and the arc stays an `Arc`. Make loops CCW before offsetting (or flip the sign for CW loops).
- **HideGroupMember_Allowed** — a member of a model group (`doc.Create.NewGroup`) has `CanBeHidden(view)` true; `view.HideElements([memberId])` succeeds and hides only that member (the other member stays visible).
- **DuplicatedView_KeepsEntity** — **yes**: `View.Duplicate(ViewDuplicateOption.Duplicate)` copies the Extensible Storage entity (value "hello" read back on the copy). Later tasks must treat a duplicated DID view as carrying a copied record. `FindViews`/Refresh should not assume one view per room key; a copy shares its source's room key.
- **ClosedShell_ZRange** — `RectRoom` 0..20 x 0..15 on Level 1 (elev 0), with no upper level and the default limit offset of 8 ft (2438.4 mm): `ClosedShell` bbox Z = 0.0 .. 8.0. So min Z = level elevation and max Z = elevation + LimitOffset. XY = 0.328..19.672 x 0.328..14.672: the shell follows the walls' interior faces (walls sit on the rectangle centreline, half thickness 0.328 ft = 100 mm).

Test-run note: ricaun's Revit writes `Path.GetTempPath()` under a per-process temp subfolder (e.g. `%TEMP%\<guid>\did3diso-spike.log`), not `%TEMP%` itself.
