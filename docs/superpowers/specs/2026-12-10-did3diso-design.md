# DID3DISO — Design

Date: 2026-12-10 · Target: Revit 2026 (.NET 8) · Repo: `D:\Library\AI\Plugin Revit\DID3DISO`
Status: draft, waiting for user approval.

## 1. Intent & why

The user wants a Revit add-in that, from a **room tag**, automatically creates an **isometric 3D
view of that room**. The view's limits must follow the room's real shape and height —
rectangular, L/U-shaped, rotated, curved, sloped ceiling, double height.

Use: **DED (Detail Engineering Design) drawings, presentations, etc.** So the result must be a
normal, live Revit view (updates with the model, takes annotations / view template / scale,
can be placed on a sheet) — not an image. For presentation it must look clean: only the chosen
room, not pieces of the neighbouring rooms.

## 2. Decided by the user

- **Approach B** (chosen 2026-12-10): rotated section box fitted to the room **plus hiding of
  host-model elements outside the room**, with a "refresh" command to recompute later.
- Project name: **DID3DISO**.
- Plan executed by Sonnet subagents (subagent-driven), then published to GitHub `didink87`.

## 3. Approaches considered

| | Approach | Trade-off | Verdict |
|---|---|---|---|
| A | Rotated section box only (room footprint + margin, real room height) | Simplest, 100% live; L/U rooms show parts of neighbours | Kept as an option ("Box only") |
| **B** | A + hide host elements that do not touch the (enlarged) room volume | Clean for any shape; hidden set is static → needs a Refresh command | **Chosen** |
| C | Split L/U rooms into several rectangles, one view each | Exact native clipping; 2–3 views per room, complex, poor on sheets | Rejected |

Why B: the section box in Revit is always a rectangular box (no L-shaped boxes, confirmed in
Revit Ideas / API docs), so only hiding makes non-rectangular rooms look clean, while keeping
a single live view per room.

## 4. Goals / non-goals / anti-goals

**Goals (v1)**
- From one or many selected room tags (or rooms) → one isometric 3D view per room.
- Box rotated to the room's own orientation; height from the room's real 3D volume.
- Works for rectangular, L/U/T, polygonal, curved-edge, rotated rooms, rooms with holes,
  sloped/irregular upper limit, multi-storey rooms.
- Hide host elements outside the room (mode B, default) or box only (mode A).
- Refresh command: recompute box + hidden set for existing DID3DISO views (selected or all).
- Re-running on the same room updates its existing view instead of creating a duplicate.
- Batch with a summary report (created / updated / skipped + reason).

**Non-goals (v1)**
- Placing views on sheets (Sheet Studio already does this).
- Perspective / camera views, renders, image export.
- Automatic re-hiding when the model changes (no DocumentChanged watcher — "agar tidak berat");
  the user runs Refresh.
- Hiding individual elements **inside linked models** (Revit API cannot hide single linked
  elements in a host view; linked content is only clipped by the box).
- MEP Spaces, Areas.

**Anti-goals (a failure even if it "works")**
- Un-hiding elements the user hid by hand, or touching any view not created by DID3DISO.
- Changing model elements (only views are created/edited).
- A section box that cuts through the room itself (room content must never be clipped).
- Slow / hanging Revit on big projects (batch of 50 rooms must stay usable, with progress and cancel).

## 5. Workflow

1. User selects one or more **room tags** (or rooms) in a plan, or runs the command with nothing
   selected → pick room tags/rooms with a selection filter (Finish button).
2. Ribbon **DID › View › 3D Iso Room** opens a small dialog (remembers last values):
   - **Mode**: `Isolate room` (B, default) / `Box only` (A)
   - **Viewpoint**: SE (default) / SW / NW / NE — relative to the **room's own axes**
   - **Side margin** (mm, default 300) — how far the box goes past the room boundary
     (shows wall thickness)
   - **Bottom offset** (mm, default 150 below the room's lowest point — shows the floor slab)
   - **Top offset** (mm, default −50 = just below the room's highest point → ceiling/slab above is
     cut away so you see inside from above). Positive values include the ceiling.
   - **View template** (list of 3D view templates, default `<None>`)
   - **Name pattern** default `3D ISO - {Number} {Name}`
3. **Create** → one view per room, opened (the last one) at the end, summary dialog.
4. Ribbon **DID › View › Refresh 3D Iso**: on the selected DID3DISO views in the Project Browser
   (or the active view), or "all DID3DISO views" → recompute with each view's stored settings.

## 6. Technical design (decided by Claude, correctable)

### 6.1 Room resolution
- `RoomTag.TaggedLocalRoomId` for host rooms; `RoomTag.IsTaggingLink` + `TaggedRoomId`
  (LinkElementId) for rooms in a linked model → get the `RevitLinkInstance`, its total transform,
  and work in host coordinates.
- Skip (with reason): unplaced room, unenclosed/redundant room (Area = 0), tag without room.
- Duplicate tags of the same room → one view.

### 6.2 Room geometry
- Footprint: `Room.GetBoundarySegments(SpatialElementBoundaryOptions { Location = Finish })`.
  First loop = outer, others = holes. Arcs/splines tessellated for the 2D math (Core works on
  polygons in XY), but the real curves are kept for building solids.
- Height: bounding Z of `Room.ClosedShell` (handles sloped/irregular tops, multi-storey).
  Fallback if ClosedShell is empty: level elevation + base offset → upper limit + limit offset.

### 6.3 Box (orientation + extents) — pure math in Core
- Orientation = **minimum-area enclosing rectangle** of the convex hull of the outer polygon
  (rotating calipers). If the angle is within 0.5° of the project X/Y axes, snap to 0° so normal
  rooms get a non-rotated box. Ties → prefer the angle of the longest boundary edge.
- Extents in the box's local frame: rectangle + side margin; Z = [minZ − bottom, maxZ + top].
- Revit: `BoundingBoxXYZ { Transform = rotation about Z + origin, Min, Max }` →
  `View3D.SetSectionBox`. Linked room: multiply by the link transform.

### 6.4 Isometric orientation
- `View3D.CreateIsometric(doc, 3D ViewFamilyType)`.
- Eye direction for SE in the room frame: from (+X, −Y, +Z) looking at the centre, i.e.
  forward = (−1, +1, −1) normalised in room axes, rotated to world; SW/NW/NE = rotate 90° steps.
  Up vector = perpendicular to forward in the vertical plane. `SetOrientation(new ViewOrientation3D(eye, up, forward))`
  with eye placed outside the box. (Exact sign convention to be confirmed in the spike, Task 1.)
- Crop region off; Detail level Fine unless a template is chosen.

### 6.5 Isolation (mode B)
- **Keep set** = host elements that intersect the **room prism**: room footprint (outer + holes)
  offset outward by the side margin (`CurveLoop.CreateViaOffset`), extruded over the box Z range
  (`GeometryCreationUtilities.CreateExtrusionGeometry`), tested with `ElementIntersectsSolidFilter`
  pre-filtered by `BoundingBoxIntersectsFilter` on the box outline (fast filter first).
  Plus: the room's boundary elements (from boundary segments) and elements hosted in them that
  touch the prism (doors/windows), always kept.
- Fallback if the offset fails (self-intersecting loops): use the unoffset footprint prism.
- **Hide set** = elements whose bounding box intersects the section box, that are not in the keep
  set, `CanBeHidden(view)`, and are model categories (annotation, levels, grids, scope boxes,
  rooms excluded — rooms/annotation are handled by the template/user).
- Elements in linked models: not hidden (see non-goals).
- `view.HideElements(hideSet)`.

### 6.6 Storage & refresh
- Extensible Storage schema on the **view**: room UniqueId (+ link instance UniqueId if linked),
  settings (mode, viewpoint, margins, name pattern), and the list of element ids **DID3DISO hid**.
- Refresh: `UnhideElements(storedHiddenIds that still exist)` → recompute → hide → store.
  Never unhides anything not in the stored list (user's manual hides stay).
- Room deleted → Refresh reports it and leaves the view as is.
- Re-run on a room that already has a DID3DISO view → update that view (new settings) instead of
  duplicating. View name unique: append ` (2)` etc. if the name is taken by another view.

### 6.7 Transactions & performance
- One `TransactionGroup` per batch ("DID3DISO: Create 3D Iso"), one `Transaction` per room so a
  failing room is rolled back and reported, others continue. Assimilate at the end → one Undo.
- Progress + cancel in the dialog for batches; target < 2 s per room on a mid-size model.

### 6.8 Projects & conventions (same as View Range Section / Sheet Studio)
- `DID3DISO.sln`, `src/DID3DISO.Core` (net8.0, no Revit: polygon, hull, min-area rect, offsets,
  orientation vectors, naming, settings), `src/DID3DISO.Revit` (net8.0-windows, WPF, Nice3point
  Revit API 2026 packages, opt-in `-p:InstallAddin=true`), `tests/DID3DISO.Core.Tests` (xUnit),
  `tests/DID3DISO.Revit.Tests` (NUnit + ricaun.RevitTest, `NUnit.Open/Close=true` → launches and
  closes its own Revit; never touches the user's open Revit instances).
- Ribbon: shared tab **DID**, panel **View** (create if missing), buttons `3D Iso Room` and
  `Refresh 3D Iso`. Settings remembered in `%AppData%\DID3DISO\settings.json`.
- UI language: **English** (as Sheet Studio v1.1 / public DID add-ins). README in English.
- Directory.Build.props: LangVersion 12, Nullable, TreatWarningsAsErrors.

## 7. Risks to verify early (spike, Task 1)
1. Isometric eye/forward sign convention for SE/SW/NW/NE with a rotated section box.
2. `CurveLoop.CreateViaOffset` on rooms with arcs and holes.
3. `ElementIntersectsSolidFilter` speed with ~10k elements; floors/roofs spanning the whole level
   (they intersect → kept, then clipped by the box: expected and fine).
4. ClosedShell Z for rooms bounded by sloped roofs/ceilings.
5. Linked room transform for the box.

## 8. Left to the builder
- Class/file layout inside Core/Revit, test case selection, dialog layout details, icons
  (placeholder PNG 16/32 allowed), exact log format.
- Spike outcomes may adjust 6.3–6.5 details; record them in `docs/spike-notes.md`.

## 8b. Calls made after the builder check (Claude's calls, correctable)
1. **Groups / nested families:** candidates are evaluated per element, including **group
   members** individually (a group instance is hidden only when none of its members is kept).
   Nested shared components follow their parent family instance. In-place families are normal
   elements. Design options / phases are left to the view (phase filter, design option settings).
2. **Linked rooms:** fully supported for the **box** (link total transform, no shared-coordinate
   assumption). Isolation still runs on **host** elements against the prism in host coordinates;
   "boundary elements always kept" applies only to host rooms. Linked content is clipped only.
3. **Cancel:** the whole batch runs inside the external command (a TransactionGroup cannot span
   several ExternalEvent calls, and one Undo is wanted). A small progress window is shown and its
   dispatcher is pumped **between rooms**, so Cancel is seen between rooms only (one room is never
   interrupted). No ExternalEvent queue is needed.
4. **View identity:** the schema stays on duplicates (Revit copies it). Refresh handles every
   DID3DISO view with its own stored settings. Re-running *Create* on a room updates **the oldest**
   DID3DISO view of that room (lowest ElementId); duplicates are touched only by Refresh.
5. **View template:** applied first (`ViewTemplateId` cleared after `ApplyViewTemplateParameters`,
   i.e. applied once, not linked, so it cannot fight the section box). Element hides are per-view
   and not controlled by templates. Section box and orientation are set after the template.
6. **Top cut:** with the default −50 mm, a ceiling whose underside is the room's top lies above
   the box and disappears; nothing extra is hidden. Sloped tops use the room's highest point,
   the user changes Top offset if the roof should be cut lower.
7. **Distribution:** Revit 2026 only; source on GitHub `didink87/did-revit-3d-iso` + Release zip
   with `setup/Setup.bat` installer (Sheet Studio pattern). Visibility asked at publish time.

## 9. Testing
- Core (xUnit): hull, min-area rectangle (axis-aligned, rotated 30°, L-shape, U-shape, circle
  tessellation, room with hole), snapping, margins, orientation vectors per viewpoint, naming
  uniqueness, settings round-trip.
- Revit (ricaun, synchronous tests, own Revit process): build small models in a new document —
  rectangle room, rotated L room, room with hole, double-height room — then assert section box
  contains the room solid, isolation hides a neighbour's furniture but keeps the room's walls,
  doors and furniture, refresh restores only DID-hidden elements, rerun updates instead of
  duplicating.
- Manual checklist for the user in the user's own project (repit).
