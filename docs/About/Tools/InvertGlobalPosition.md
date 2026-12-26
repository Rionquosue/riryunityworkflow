# Invert Global Position

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Right Click (hierarchy) | RiryTools > Invert Global Position | |

## 2. Brief description

Moves the selected objects to the other side of their avatar, with their rotation mirrored to match, and can move them under the bone on that side.

## 3. What the tool can be used for

- Moving a prop from one hand to the other: a pen in the right hand ends up in the same place relative to the left hand. This needs an avatar in a symmetric pose, facing the root's forward direction.
- Mirroring an accessory placed on one side (a hand, a shoulder, a leg) onto the other. Under a bone that isn't part of the humanoid map, such as an ear, it is mirrored but stays under its bone.

## 4. How the tool behaves

- Run from the Hierarchy's right-click **RiryTools > Invert Global Position** with objects inside an avatar selected; it has no window.
- The avatar is the nearest parent with a VRC Avatar Descriptor, or with an Animator if there is none. Each object's global position is mirrored across the avatar root's left/right axis, through the root's position, and its rotation is mirrored the same way. Scale is left alone. The object is turned, not mirrored: text stays readable, and a left-hand item doesn't become a right-hand one. An object that isn't symmetric along its own x axis can point the wrong way.
- The avatar root itself, and objects with no avatar above them, are left out, and so are skinned meshes without children, since they follow their bones, and humanoid bones and objects with one below them. The log names what was left out, mirrored and moved.
- Objects held by a locked constraint jump back; the dialog and the log name them.
- On an avatar whose root has the humanoid Animator, an object under a left or right bone (its nearest such parent) is then offered the bone on the other side: **Move in hierarchy?** asks each time, listing each object and its new bone, and says that the mirror uses the avatar root, not the bones. Yes moves them, keeping their global position, rotation and scale.
- An object inside a prefab instance is only unpacked after the **Unpack prefabs?** warning, as in Attach To; Skip these leaves it mirrored where it is.
- The whole action is one undo step. Right-clicking several objects runs the tool once per object; use the GameObject menu in the menu bar instead.

## 5. Flow chart

```mermaid
flowchart TD
    A[Select objects, right-click > Invert Global Position] --> B[Mirror position and rotation across the avatar root's left/right axis]
    B --> C{Under a left or right humanoid bone?}
    C -- No --> H[Done: one undo step]
    C -- Yes --> D{Move in hierarchy?}
    D -- No --> H
    D -- Yes --> E{Inside a prefab instance?}
    E -- Yes --> F{Unpack prefabs?}
    F -- No --> I[Move only the objects outside a prefab instance]
    I --> H
    F -- Yes --> G[Unpack, then move under the mirrored bone]
    E -- No --> G
    G --> H
```

## 6. References

- Unity's `HumanBodyBones` and `Animator.GetBoneTransform` for the mirrored bone.
