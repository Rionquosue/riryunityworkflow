# Controller Cleaner

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | RiryTools > Animator Tools > Controller Cleaner | |
| Right Click (hierarchy) | RiryTools > Animator Tools > Controller Cleaner | the controller of the selected Animator, or of the nearest one above (an override controller's base); else the controllers in the avatar's layers; greyed out without a controller |
| Main Menu | Animator Tools | Controller Cleaner |
| GUID Tools | Offered after Apply in the broken-reference window | |

## 2. Brief description

Finds and removes animator controller sub-assets that nothing in the controller's layers reaches any more.

## 3. What the tool can be used for

- Shrinking controllers that have built up leftover states, transitions, blend trees and behaviours while being edited.
- Clearing broken references that only live in those leftovers (GUID Tools offers it after a repair).

## 4. How the tool behaves

- Scans one controller, the controllers the open scenes use (any component that references one, with an override controller's base), or every controller file in the project's Assets (also several in one file). A prefab open in Prefab Mode counts as an open scene.
- Unused means no layer of a controller in the file reaches it: state machines, states, transitions, behaviours and blend trees. A behaviour used only by another file also counts as unused and is removed. A synced layer's own motions and behaviours count as used. Clips, masks, materials and behaviours with a missing script inside a controller aren't looked at.
- An unused blend tree that another controller plays is first copied into that controller, which then plays its own copy. Any other file with a blend tree that holds the unused one gets the copy in the same way. The question names those files.
- Ctrl+Z and redo refresh the rows that were cleaned; after changing a controller yourself, scan again.
- Rows with unused parts come first; a row's tooltip names the first 10. Each row shows the unused count with a **Clean** button; **Clean all** cleans every listed controller.
- Controllers that are write-protected or in a package are skipped with a warning, and so is one whose blend trees such a file plays.
- Clean scans again and asks first. Each Clean click is one undo step, and the log lists what was removed (up to 50 per controller). Ctrl+Z restores the controller and the files that got copies; the open window saves them at once (without it, the next save does).

## 5. Flow chart

```mermaid
flowchart TD
    A[Pick: one controller, scene controllers, or all in project] --> B[For each controller: walk every layer]
    B --> C[Mark everything reached, including synced layers' motions and behaviours]
    C --> D[Unused = sub-assets not reached]
    D --> E[List results]
    E --> F{Clean?}
    F -- Yes --> H[Confirm, copy blend trees other files play into them]
    H --> G[Remove unused sub-assets, log them]
```

## 6. References

- Unity's `AnimatorController` sub-asset structure.
