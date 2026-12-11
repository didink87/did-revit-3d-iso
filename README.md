# DID3DISO

A Revit 2026 add-in that turns room tags (or rooms) into **live isometric 3D views**, one view per room.
Each view gets a section box that is rotated and sized to the room, and by default every host-model
element outside the room is hidden, so L-, U- and other non-rectangular rooms look clean too.

The result is a normal Revit 3D view: it updates with the model and accepts annotations, view
templates, scale and placement on sheets. It is not an image.

> Screenshots: _to be added._

## Features

- One or many room tags or rooms in, one isometric 3D view per room out.
- Section box follows the room's own orientation (minimum-area rectangle of the room outline). Rooms
  within 0.5° of the project axes get an unrotated box.
- Box height follows the room's real 3D volume, so sloped ceilings, double-height and multi-storey rooms work.
- **Isolate room** mode hides host elements that do not touch the room. **Box only** mode just applies the section box.
- Rooms in linked models are supported through their tags. The box uses the link's transform.
- Running it again on the same room updates the room's existing view instead of making a duplicate.
- **Refresh 3D Iso** recomputes the box and hidden elements after the model changes.
- A batch is a single Undo step. Progress and Cancel are shown when there is more than one room.

## Install

Revit 2026 only. Close Revit before installing.

### From the release zip (Setup.bat)

1. Download `DID3DISO-x.y.z-Revit2026.zip` from the [Releases page](https://github.com/didink87/did-revit-3d-iso/releases/latest) and extract the **whole** zip into one folder.
2. Double-click `Setup.bat` and choose **[1] Install / update**.
3. Start Revit 2026. If an add-in security dialog appears, choose **Always Load**.

This copies the add-in to `%AppData%\Autodesk\Revit\Addins\2026\DID3DISO\` and writes the manifest
`%AppData%\Autodesk\Revit\Addins\2026\DID3DISO.addin`. To remove it, run `Setup.bat` again and choose
**[2] Uninstall**. Your settings in `%AppData%\DID3DISO\` are kept.

### From source

With Revit closed:

```
dotnet build src/DID3DISO.Revit -c Release -p:InstallAddin=true
```

This builds the add-in and writes `%AppData%\Autodesk\Revit\Addins\2026\DID3DISO.addin` pointing at
`src\DID3DISO.Revit\bin\Release\DID3DISO.Revit.dll` in your checkout. No files are copied. Both
install methods write the same manifest file, so the one run last wins, and Setup.bat's Uninstall
also removes a source install's manifest.

To build a release zip: `powershell -File setup/Build-Release.ps1 -Version x.y.z` creates
`dist\DID3DISO-x.y.z-Revit2026.zip`.

## Usage

Both buttons are on the **DID** tab, **View** panel. They are greyed out in family documents.

### 3D Iso Room

1. In a plan, select one or more **room tags** or **rooms**. Anything else in the selection is ignored.
   If nothing usable is selected, Revit asks you to *"Select room tags or rooms, then Finish"*. Press
   **Esc** to cancel.
2. The **3D Iso Room** dialog opens with your last-used values (see below). Click **Create**.
   If an input is invalid, an error appears in red and **Create** stays disabled.
3. One view is created (or updated) per room. With more than one room, a progress window lets you
   **Cancel**. Cancel takes effect between rooms, so a room is never interrupted halfway.
4. At the end, the last created or updated view opens and a summary appears:
   `Created N, updated N, skipped N, failed N.` followed by the reason for each skipped or failed room.

The whole batch is one Undo step. Several tags of the same room produce a single view.

Running it again on a room that already has a DID3DISO view updates that view (the oldest one if
the view was duplicated) with the new settings. If the generated name is already used by another
view, ` (2)`, ` (3)`, ... is appended.

### Dialog fields

| Field | Default | Meaning |
|---|---|---|
| Mode | Isolate room | **Isolate room** hides host elements outside the room. **Box only** applies the section box only. |
| Viewpoint | SE | SE, SW, NW or NE, relative to the **room's own axes** (not project north). |
| Side margin (mm) | 300 | How far the box extends past the room boundary, for example to show wall thickness. 0 or more. |
| Bottom offset (mm) | 150 | Distance below the room's lowest point, to show the floor slab. |
| Top offset (mm) | -50 | Added to the room's highest point. A negative value cuts the ceiling or slab above away so you look into the room from above. A positive value includes it. |
| View template | `<None>` | 3D view templates in the project. The template's settings are applied to the view (it is not bound to the template) when the view is created, and again on each Update or Refresh using the view's stored settings. Because the view is not bound, the template cannot override the section box. A locked 3D view keeps its camera; its box, template and hidden elements are still updated. |
| Name pattern | `3D ISO - {Number} {Name}` | `{Number}` and `{Name}` are replaced by the room number and name. |

Settings are saved to `%AppData%\DID3DISO\settings.json` when you click **Create**. Each view also
stores its own settings, which **Refresh 3D Iso** reuses.

### Refresh 3D Iso

Recomputes the section box and hidden elements of DID3DISO views, using **each view's stored
settings** (not the dialog's). It works on:

1. the DID3DISO views selected in the Project Browser, or else
2. the active view, if it is a DID3DISO view, or else
3. all DID3DISO views in the project, after a Yes/No confirmation. If there are none, it shows
   "No DID3DISO views in this project."

Refresh only unhides elements that DID3DISO hid itself. Elements you hid by hand stay hidden. If a
view's room was deleted, the view is left as it is and reported as skipped. Duplicated DID3DISO
views carry their own copy of the settings and are refreshed like any other.

## Limits

- **The section box is always a rectangular box** (a Revit limit). For L/U-shaped rooms the clean
  look comes from hiding elements, which requires **Isolate room** mode.
- **Linked elements are only clipped** by the section box. The Revit API cannot hide individual
  elements of a linked model in a host view. Isolation only hides host-model elements.
- **The hidden set does not update itself.** After moving furniture, walls or rooms, run
  **Refresh 3D Iso**.
- Unplaced rooms, unenclosed or redundant rooms (area 0), and tags without a room are skipped and
  reported in the summary.
- Elements are kept when they touch the room volume, which is the room footprint grown by the side
  margin. The room's bounding walls are always kept, along with the doors and windows in them.
  Elements of a group are tested one by one. Nested shared families follow their parent.
- Model elements are never changed. Only views are created and edited.
- Revit 2026 only.

## Building and tests

```
dotnet build DID3DISO.sln -c Release
dotnet test tests/DID3DISO.Core.Tests
```

`tests/DID3DISO.Revit.Tests` (NUnit + ricaun.RevitTest) starts and closes its own Revit 2026
process. If an unsigned `DID3DISO.addin` is installed, rename it to `.addin.disabled` while these tests run.

The manual test checklist is in [`docs/manual-checklist.md`](docs/manual-checklist.md).

## License

MIT. See [LICENSE](LICENSE).
