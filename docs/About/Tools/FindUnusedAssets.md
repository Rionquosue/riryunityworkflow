# Find Unused Assets

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Right Click (project) | RiryTools > Find Unused Assets | One selected folder |
| Menu bar | Assets > RiryTools > Find Unused Assets | One selected folder |

## 2. Brief description

Lists the files in a folder that no saved file in the project references, and moves them to another folder or to the system trash.

## 3. What the tool can be used for

- Moving unused files out of a folder before exporting the whole folder, instead of exporting from a scene or prefab.
- Finding clips left in animator controller states that nothing leads to.

## 4. How the tool behaves

- Only runs on exactly one selected folder in Assets, from the Project window's right-click or the menu bar's Assets menu; there is no Main Menu entry, since a scan without a folder would be too heavy.
- Every asset in the project is read for its direct GUID references (Unity's dependency data). A file in the folder (recursively) is unused when nothing else references it. Scripts, shaders (`.shader`, `.cginc`, `.hlsl`), assembly definitions, DLLs and anything under an `Editor` folder are never listed. Unreferenced scenes, prefabs (also the avatar's own) and text files are listed, and single files can't be left out.
- Not recognised as used: files that only the Project Settings use (build scenes, icons, default presets), files loaded by name or path (Resources, StreamingAssets, link.xml, lilToon's .lilblock), AssetBundle names and GUIDs kept as text. With unsaved scenes, prefabs or assets, the tool asks to save first, since what they use isn't seen. Check the list before Delete all. Files used only by other unused files are listed too, except what an unused scene or prefab uses. Files that only use each other never are.
- For each animator controller in the folder, a state is unreached when it is no state machine's default and no transition (entry, Any State on the layer's own state machine, state or state machine transitions) leads to it. A clip that only those states play (their motion, blend trees and synced layer motions), and that no other file references, is listed with the controllers it sits in. A clip that anything else in the controller's file uses (a behaviour, a second controller, a leftover blend tree) isn't listed.
- The popup lists the results in a scroll box; each entry selects and pings the file. Below is **Move to**, a folder inside Assets (the `Assets/` part is not shown), starting at `unused/`.
- **Move all** keeps each file's path inside the scanned folder under the Move to folder, creates missing folders and picks a unique name on a clash. It asks first, with the number of files and of unreached states to remove. **Delete all** asks first, then moves the files to the system trash. Its question names the number of states too. Ctrl+Z brings the states back, but their clips stay in the trash.
- After either, the unreached states whose clips went are removed from their controllers, then Controller Cleaner purges only the sub-assets that removal left unused, so no states without their clips stay. Those controller edits are one Undo step; Unity can't undo moving or trashing files.
- Results are worked out when the popup opens; nothing changes until Move all or Delete all. Both scan again first; when the list changed since, the popup shows the new one and changes nothing. After a script reload the popup offers **Scan again**.

- The log lists every file moved or trashed and every state removed.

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
