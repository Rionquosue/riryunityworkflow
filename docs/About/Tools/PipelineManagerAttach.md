# Pipeline Manager Detach and Re-attach

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | Tools > RiryTools > Debug Tools | Pipeline Manager Detach, Pipeline Manager Re-attach |
| Main Menu | Debug Tools | Pipeline Manager Detach, Pipeline Manager Re-attach |

## 2. Brief description

Detach saves and clears the avatar ID on every VRChat Pipeline Manager in the open scenes; Re-attach puts back the saved IDs VRChat confirms are yours.

## 3. What the tool can be used for

- Large avatar scenes with many variants, each uploaded and tested: detach before sharing or releasing the scene, so no one gets a Pipeline Manager pointing at your avatars, and re-attach afterwards in one click.

## 4. How the tool behaves

- Needs the VRChat SDK; without it, a dialog says so.
- **Detach** goes through every open scene. Each Pipeline Manager with an avatar ID (`blueprintId`) has it saved in `UserSettings/RiryTools/PipelineManager/<scene GUID>.json` (for this user only; never exported with the project), then cleared. The file is written before anything is cleared. One Ctrl+Z puts the IDs back. A scene that was never saved has no GUID to save under, so its Pipeline Managers are left as they are and the dialog says to save it first.
- **Re-attach** needs you logged in through the VRChat SDK control panel; otherwise it says so and changes nothing. Each saved ID is checked:
  - its Pipeline Manager is still in the scene and has no ID now;
  - VRChat finds the avatar, and it belongs to the logged-in account.
- Valid IDs are put back as one Ctrl+Z; one that already has its ID is skipped. The others are listed (object path, ID, reason) to change by hand in each Pipeline Manager. Every ID stays saved, so a Ctrl+Z after Re-attach loses nothing and Re-attach can try again; the next Detach replaces the saved entries.
- Both log what they did under "Pipeline Manager".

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
