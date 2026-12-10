# DID3DISO manual checklist (Revit 2026, project `repit`)

Run this in your own project after installing. Work on a copy of the project, or use Undo after each
check. Default settings unless stated: Isolate room, SE, side 300, bottom 150, top -50, `<None>`,
`3D ISO - {Number} {Name}`.

For every created view, check that the room's own content is **never cut** by the section box.

Mark each item `[x]` pass or write what you saw.

## A. Room shapes

- [ ] **1. Rectangular room.** Select its tag, then 3D Iso Room > Create.
  Expected: an unrotated box just outside the walls (about 300 mm), viewed from SE. Floor slab visible
  below, ceiling or slab above cut away. Neighbouring rooms' furniture hidden. The view opens and the
  summary says `Created 1`.
- [ ] **2. Rotated room** (walls not parallel to the project axes). Expected: the box is rotated to
  the room's walls, and SE is relative to the room, not the project.
- [ ] **3. L- or U-shaped room.** Expected: a rectangular box around the whole room. Elements in the
  box but outside the L/U (the neighbour's furniture and walls not touching the room) are hidden.
  Re-run in **Box only** mode: nothing is hidden, only the box is applied.
- [ ] **4. Curved room** (an arc wall). Expected: the arc wall is fully kept and not clipped, and the
  box encloses the whole arc.
- [ ] **5. Room with a column hole** (a column or shaft inside the room boundary). Expected: the view
  is created, the column inside is visible, and the room content is not clipped.
- [ ] **6. Double-height room.** Expected: the box covers the full height. The upper level slab or
  gallery inside the room stays, and the top is cut just below the highest point.
- [ ] **7. Sloped-roof room.** Expected: the box top follows the highest point of the room (top offset
  -50). The roof is cut away near the ridge only. Change Top offset to a positive value and re-run:
  the roof is included and the summary says `updated 1`.
- [ ] **8. Linked room tag** (a tag in the host that tags a room in a linked model). Expected: the box
  is placed correctly on the linked room (link transform applied). Linked elements are clipped but
  not hidden. Host elements outside the room are hidden.

## B. Selection and batch

- [ ] **9. Esc during pick.** Clear the selection, click 3D Iso Room, then press Esc in pick mode.
  Expected: the command ends quietly. No dialog, no view, nothing in Undo.
- [ ] **10. One room, no progress window.** Select 1 tag and Create. Expected: no progress window, the
  view opens, and a summary appears.
- [ ] **11. Batch of 10 with Cancel.** Select 10 tags and Create, then click **Cancel** in the progress
  window after 2 or 3 rooms. Expected: it stops after the current room. The summary shows the
  created count plus `Cancelled.`, and the rooms finished before Cancel keep their views.
- [ ] **12. Batch of 10, full run.** Expected: the progress window counts up, Revit stays responsive
  enough to watch it, and the **last** created view opens at the end.
- [ ] **13. Undo once.** After a batch, press Ctrl+Z once. Expected: every view of the batch is
  removed in one step (a single Undo entry, "DID3DISO: Create 3D Iso").
- [ ] **14. Undocked Project Browser clicked during a long batch.** Undock the Project Browser, start
  a batch of 10 or more, and click in the Project Browser while it runs. Expected: no crash, no
  partial room, and Cancel still works. Note anything odd.
- [ ] **15. Mixed selection.** Select tags plus walls/furniture, then Create. Expected: only the
  rooms are processed. Two tags of the same room give one view.

## C. Refresh

- [ ] **16. Refresh after moving furniture.** Move a chair from the neighbour room into the room, and
  one from the room out. Run Refresh 3D Iso on that view. Expected: the moved-in chair is now visible
  and the moved-out chair is hidden.
- [ ] **17. Hand-hidden element survives Refresh.** In a DID view, hide an element inside the room by
  hand (Hide in View > Elements). Refresh. Expected: it stays hidden.
- [ ] **18. Refresh: selected views.** Select 2 DID views in the Project Browser and Refresh.
  Expected: only those 2 are refreshed (`updated 2`).
- [ ] **19. Refresh: active view.** Nothing selected, a DID view active, Refresh. Expected: only the
  active view is refreshed.
- [ ] **20. Refresh: all views.** Nothing selected, a plan view active, Refresh. Expected: the dialog
  "Refresh all N DID3DISO views?" appears. **No** does nothing and **Yes** refreshes all of them.
- [ ] **21. Refresh with no DID views.** In a project with no DID views, Refresh. Expected: the
  message "No DID3DISO views in this project."
- [ ] **22. Duplicated DID view, then Refresh.** Duplicate a DID view (Duplicate View > Duplicate),
  hide something by hand in the copy, then Refresh both. Expected: both are refreshed, nothing
  breaks, and the hand-hidden element in the copy stays hidden. Re-running Create on that room updates
  the **original** (oldest) view, not the copy.
- [ ] **23. Room deleted, then Refresh.** Delete a room that has a DID view, then Refresh that view.
  Expected: skipped with a reason, and the view is left as it is.
- [ ] **23b. Locked DID view, tag, then Refresh.** In a DID view, lock it (Lock the 3D View > Save
  Orientation and Lock View) and place a tag. Refresh that view. Expected: `updated 1` with the reason
  "View is locked; camera kept", the camera and tag stay where they were, and the section box and
  hidden elements are updated.
- [ ] **23c. Door and window in the room's walls, side margin 0.** Create with Side margin 0 for a room
  with a door and a window in its walls. Expected: the door and window are visible (not hidden).

## D. Settings, templates and names

- [ ] **24. View template applied.** Choose a 3D view template in the dialog and Create. Expected: the
  template's graphics are applied, the view is **not** bound to the template (View Template = None
  in Properties), and the section box and orientation are still correct.
- [ ] **25. Name collision.** Rename some other view to the name DID3DISO would use (for example
  `3D ISO - 101 Office`), then Create for room 101. Expected: the new view is named
  `3D ISO - 101 Office (2)`, with no error.
- [ ] **26. Settings remembered.** Change the values, Create, then open the dialog again. Expected:
  the last values are shown. Invalid input (a letter in a margin, a negative side margin, an empty
  name pattern) shows a red error and disables Create.

## E. Groups, families and documents

- [ ] **27. Group with members inside and outside the room.** A model group with one member in the
  room and one outside. Expected: the inside member is visible, the outside member is hidden, and
  the group is not hidden as a whole.
- [ ] **28. Nested shared family at the room edge** (for example desk + chair, the chair being a
  nested shared component, with the desk inside the room and the chair crossing the boundary).
  Expected: the chair follows the desk (kept with it) and is not hidden on its own.
- [ ] **29. Buttons greyed in a family document.** Open or edit a family. Expected: 3D Iso Room and
  Refresh 3D Iso are disabled. They are enabled again in the project.
- [ ] **30. Model untouched.** After everything above, check that no model element changed (only views
  were created or edited). For example, Undo history only shows DID3DISO entries.

## Notes

Write timings (seconds per room on repit), anything clipped wrongly, and any error text here.
