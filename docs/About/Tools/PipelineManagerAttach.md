# Pipeline Manager Detach and Re-attach

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | Tools > RiryTools > Debug Tools | Pipeline Manager Detach, Pipeline Manager Re-attach |
| Main Menu | Debug Tools | Pipeline Manager Detach, Pipeline Manager Re-attach |

## 2. Brief description

Detach saves and clears the avatar ID on every VRChat Pipeline Manager in the open scenes; Re-attach puts back the saved IDs VRChat confirms are yours.

## 3. What the tool can be used for

- Large avatar scenes with many variants, each uploaded and tested: detach and save the scene before sharing or releasing it, so its Pipeline Managers don't point at your avatars, and re-attach afterwards. Prefabs the scene uses keep their own IDs: clear those by hand.

## 4. How the tool behaves

- Needs the VRChat SDK; without it, a dialog says so. Both are greyed out in Play Mode.
- **Detach** goes through every open scene. Each Pipeline Manager with an avatar ID (`blueprintId`) has it saved in `UserSettings/RiryTools/PipelineManager/<scene GUID>.json` (for this user only; not part of an exported package, but part of the project folder: leave UserSettings out when you share the folder or a repository), then cleared. The file is written before anything is cleared. One Ctrl+Z puts the IDs back. The scene file on disk holds the IDs until you save the scene. Scenes that aren't loaded and a prefab open in Prefab Mode aren't changed; the dialog names them. Prefab files keep an ID of their own, which goes along with an exported scene; the dialog lists them. World IDs are handled the same way. A scene that was never saved has no GUID to save under, so its Pipeline Managers are left as they are and the dialog says to save it first.
- **Re-attach** needs you logged in through the VRChat SDK control panel; otherwise it says so and changes nothing. Each saved ID is checked:
  - its object is found again, by its id or else by its place in the hierarchy (not in a copy of the scene), and its Pipeline Manager has no ID now;
  - VRChat finds the avatar or world, and it belongs to the logged-in account.
- Valid IDs are put back as one Ctrl+Z; one that already has its ID is skipped. The others are listed (object path, ID, reason) to change by hand in each Pipeline Manager. "It couldn't be checked, try again" means that VRChat gave no answer: run Re-attach again and don't change the ID. Every ID stays saved, so a Ctrl+Z after Re-attach loses nothing and Re-attach can try again; an object detached again with a different ID keeps both, and Re-attach uses the newest valid one. When every ID could be put back, the last dialog offers **Forget Saved IDs**, which deletes the saved IDs of the open scenes after a second question.
- Both log what they did under "Pipeline Manager". The log never holds an ID; the dialogs do.

## 5. Flow chart

```mermaid
flowchart TD
    A[Detach] --> B[Open scenes: Pipeline Managers with an avatar ID]
    B --> C[Save object and ID per scene in UserSettings]
    C --> D[Clear the IDs, one undo step]
    E[Re-attach] --> F{Logged in to the SDK?}
    F -- No --> G[Say so, change nothing]
    F -- Yes --> H[Each saved ID: object there and detached, avatar found and yours]
    H --> I[Put valid IDs back, one undo step]
    H --> J[List the others to change by hand]
```

## 6. References

- VRChat SDK: `VRC.Core.PipelineManager`, `VRCApi.GetAvatar`, `APIUser.CurrentUser`, reached by type name.
