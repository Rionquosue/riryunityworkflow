# PhysBone and Contact Overview

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | Tools > RiryTools > General Tools | PhysBone and Contact Overview |
| Right Click (hierarchy) | RiryTools > General Tools | PhysBone and Contact Overview (the selected object's avatar) |
| Main Menu | General Tools | PhysBone and Contact Overview |

## 2. Brief description

Lists every VRC PhysBone, PhysBone Collider and Contact on an avatar, with the VRChat SDK's own counts for PC and Quest against their performance ranks.

## 3. What the tool can be used for

- Seeing which PhysBones cost the most transforms and collision checks before an upload.
- Finding PhysBones whose collider lists hold empty or repeated entries, and removing those entries.

## 4. How the tool behaves

- Needs the VRChat SDK; without it, a dialog (menu) or the sub-tab says so.
- The counts come from the SDK (`AvatarPerformance.CalculatePerformanceStats`), with each rank's limit from the SDK's own tables in the tooltip; a Very Poor count is red in Unity's dark theme.
- Each PhysBone shows its affected transforms, colliders and collision checks, counted the way the SDK counts them. A collider used by several PhysBones counts once in the avatar's total, so the rows can add up to more.
- Objects tagged EditorOnly are listed and marked as not counted, but an EditorOnly collider does count when a counted PhysBone uses it. The SDK also leaves out Local Only contacts, and colliders no PhysBone uses unless they are global; the list doesn't mark those.
- Each row has Select, which selects and pings the object.
- **Remove empty and duplicate collider entries** removes empty entries and later repeats of a collider from every PhysBone's collider list, keeping the first; one Ctrl+Z puts them back. Prefab instances keep the change as an override. It is logged under "PhysBone and Contact Overview".
- The list is scanned again after a removal, an Undo or Redo, and on Rescan. After any other change, click Rescan, also before removing entries.
- Don't scan in Play Mode: it replaces the PhysBones' stored rest pose until Play Mode ends.

## 5. Flow chart

```mermaid
flowchart TD
    A[Avatar] --> B[SDK counts for PC and Quest, with ranks]
    A --> C[PhysBones, Colliders, Contacts listed]
    C --> D{Empty or duplicate collider entries?}
    D -- Yes --> E[Remove them, one undo step]
    E --> A
```

## 6. References

- VRChat SDK: `AvatarPerformance`, `AvatarPerformanceStats`, `VRCPhysBone.InitTransforms`.
