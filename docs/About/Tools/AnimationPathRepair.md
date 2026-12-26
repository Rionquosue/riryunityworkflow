# Animation Path Repair

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | Tools > RiryTools > Animator Tools | Animation Path Repair |
| Right Click (hierarchy) | RiryTools > Animator Tools | Animation Path Repair (the selected object's avatar, scanned; clips chosen earlier from the Project window stay chosen until **Clear**) |
| Right Click (project) | RiryTools > Animator Tools | Animation Path Repair (the selected clips and the clips in selected folders) |
| Main Menu | Animator Tools | Animation Path Repair |

## 2. Brief description

Finds animation binding paths that no longer reach an object on the avatar, suggests objects whose name is the same or contains the old name, and moves the bindings to the chosen one.

## 3. What the tool can be used for

- Fixing clips after objects on an avatar were renamed or moved.

## 4. How the tool behaves

- Checks the clips of the avatar's controllers: descriptor playable layers (paths from the avatar), VRCFury Full Controllers and Modular Avatar Merge Animators, each read the way that tool reads paths. Other VRCFury features (Toggles) and the Animator's own controller aren't checked. From the Project window, it checks the chosen clips against an avatar chosen in the window, with paths from the avatar root; **Clear** goes back to the avatar's controllers.
  - VRCFury: Path Rewrite Rules first (a deleted binding is not broken), "/" in front starts at the avatar, otherwise the path is tried from the Full Controller's object (or Root object override) and each parent up to the avatar.
  - Modular Avatar: Relative paths from the Relative Path Root (or the component's object), Absolute paths from the avatar.
- A path is broken when it reaches no object with the animated component under any of the clip's uses. A path that is right in one use and wrong in another isn't listed. Clips inside models, in packages and write-protected clips aren't checked; the window says how many and why. Blendshapes, material slots and properties, avatar masks and VRC Animator Play Audio paths aren't checked.
- Each broken path shows its clips, where its paths start, and **Move to**: up to five objects by name (an exact name first, then by path in alphabetical order), the first one chosen, or **Leave as is**. Your choices are kept over new scans until you pick another avatar. Paths with an object chosen come first after a scan. **Or pick** takes any object; one out of reach gets a warning and is left. An object without any of the animated components isn't offered, gets a warning when picked, and is left. When the path reaches an object that lacks the component, the row says which.
- **Repair** moves every chosen path that is still broken in its clips, as one Ctrl+Z, logs each change under "Animation Path Repair" and scans again. All curves on that path move, also ones that work, and a curve of the same property already on the target is replaced. The changed clips are saved at once, and again after Ctrl+Z or redo while the window is open. Avatar, **Clear** and the choices can be undone too. VRCFury paths are written relative to the Full Controller's object, or with "/" from the avatar when the target is outside it or Path Rewrite Rules are set.
- Clips are changed in place: every controller and avatar using a clip gets the new path.

## 5. Flow chart

```mermaid
flowchart TD
    A[Avatar or chosen clips] --> B[Paths per clip, read as each tool reads them]
    B --> C{Reaches an object?}
    C -- No --> D[Row with suggestions]
    D --> E[Repair: bindings moved, one undo step]
```

## 6. References

- VRCFury: `AnimationBindingUtils.ResolveTarget`, `RewriteRelativePath` (behaviour only).
- Modular Avatar: Merge Animator path modes (behaviour only).
