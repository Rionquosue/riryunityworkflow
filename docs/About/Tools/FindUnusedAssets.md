# Find Unused Assets

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Right Click (project) | RiryTools > Find Unused Assets | One selected folder |

## 2. Brief description

Lists the files in a folder that nothing in the project uses, and moves them to another folder or to the system trash.

## 3. What the tool can be used for

- Moving unused files out of a folder before exporting the whole folder, instead of exporting from a scene or prefab.
- Finding clips left in animator controller states that can never play.

## 4. How the tool behaves

- Only runs from the Project window's right-click on exactly one folder; there is no Main Menu or menu bar entry, since a scan without a folder would be too heavy.
- Every asset in the project is read for its direct GUID references (Unity's dependency data). A file in the folder (recursively) is unused when nothing else references it. Scripts, shaders (`.shader`, `.cginc`, `.hlsl`), assembly definitions, DLLs and anything under an `Editor` folder are never listed. Unreferenced scenes and prefabs are listed.
- For each animator controller in the folder, a state is unreached when it is no state machine's default and no transition (entry, Any State on the layer's own state machine, state or state machine transitions) leads to it. A clip that only those states play (their motion, blend trees and synced layer motions), and that nothing else references, is listed with the controllers it sits in.
- The popup lists the results in a scroll box; each entry selects and pings the file. Below is **Move to**, a folder inside Assets (the `Assets/` part is not shown), starting at `unused/`.
- **Move all** keeps each file's path inside the scanned folder under the Move to folder, creates missing folders and picks a unique name on a clash. When unreached states will be removed, Move all asks first. **Delete all** asks first, then moves the files to the system trash.
- Before either, the unreached states holding the listed clips are removed from their controllers, then Controller Cleaner purges only the sub-assets that removal left unused, so the controller keeps no broken local references. Those controller edits are one Undo step; Unity can't undo moving or trashing files.
- Results are worked out when the popup opens; nothing changes until Move all or Delete all.

## 5. Flow chart

```mermaid
flowchart TD
    A[Right-click a folder > Find Unused Assets] --> B[Read every project asset's direct references]
    B --> C[Files in the folder nothing references]
    B --> D[Controllers in the folder: clips only in unreached states]
    C --> E[Popup list, Move to field]
    D --> E
    E -->|Move all, confirm if states go| F[Remove unreached states, purge what they left]
    E -->|Delete all + confirm| F
    F -->|Move all| G[Move under Assets/Move to]
    F -->|Delete all| H[System trash]
```

## 6. References

- Unity's `AssetDatabase.GetDependencies`, `AssetDatabase.MoveAsset` and `AssetDatabase.MoveAssetsToTrash`.
- Controller Cleaner (`ControllerCleanerScan`, `ControllerCleanerClean`) for the purge.
