# Find and Replace

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | RiryTools > Animator Tools > Find and Replace | |
| Main Menu | Animator Tools | Find and Replace |
| Right Click (hierarchy) | RiryTools > Animator Tools > Find and Replace | |
| Right Click (project) | RiryTools > Animator Tools > Find and Replace | |

## 2. Brief description

Finds strings in animator state behaviours and replaces them, whole or in part.

## 3. What the tool can be used for

- Renaming parameters, paths or other strings used by state behaviours across all of an avatar's controllers in one go. Only state behaviours are changed: transition conditions, blend trees, the controller's parameter list, menus and Expression Parameters keep the old name.

## 4. How the tool behaves

- Searches (case-insensitive) an avatar's controllers (playable layers, VRCFury Full Controllers, Modular Avatar Merge Animators) or one animator controller. For an Animator Override Controller, the controller below it is searched; Apply to child prefab leaves that one as it is, with a warning.
- **Match** picks how: **Whole string** finds strings containing the search and replaces the whole string; **Partial** replaces only the searched text; **Regex** finds and replaces with a regular expression (`$1` and so on in Replace with). With an empty Replace with, the last two remove the found text. All ignore case. An empty search or an invalid pattern is refused with the reason.
- Apply is one undo step. Updating the scene with the child prefab is a further one, and Ctrl+Z does not remove the files made. The changed controllers are saved at once, and again after Ctrl+Z while the window is open.
- Apply asks first when other files, or other objects in the open scenes, use a controller.
- Controllers in packages are named in the question before Apply; write-protected ones are left out, with a warning.
- Play Audio paths can be repathed to a scene object, and Parameter Driver names mapped to a controller parameter.
- Changes can be applied to the main prefab or to a child prefab, which duplicates the affected controllers for the child and swaps the scene to the variant.
- Each result opens its layer and sub-state machine in the Animator window and selects its state.
- Needs the VRChat SDK.

## 5. Flow chart

```mermaid
flowchart TD
    A[Pick avatar or controller] --> B[Collect controllers: layers, VRCFury, Modular Avatar]
    B --> C[Search state behaviours: whole string, partial or regex]
    C --> D[Results: select state, show its layer in Animator]
    D --> E{Apply}
    E -- Main prefab --> F[Replace in place, one undo step]
    E -- Child prefab --> G[Duplicate affected controllers for the child, replace there, swap scene to variant]
```

## 6. References

- VRChat state behaviours (Play Audio, Parameter Driver); VRCFury and Modular Avatar components read by type name.
