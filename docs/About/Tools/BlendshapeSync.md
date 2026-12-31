# Blendshape Sync

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | RiryTools > General Tools > Blendshape Sync | |
| Right Click (hierarchy) | RiryTools > General Tools > Blendshape Sync | a new job with the selected Skinned Mesh Renderer as master |
| Main Menu | General Tools > Blendshape Sync | Add Job, job list |

## 2. Brief description

Copies the blendshape weights of a master mesh to child meshes that have blendshapes of the same name.

## 3. What the tool can be used for

- Keeping the blendshape weights of clothing, hair or accessories in step with a body mesh while you work.

## 4. How the tool behaves

- Each job is a master SkinnedMeshRenderer and its children, with a name (by default the master and its child count).
- **Sync Now** copies every matching weight once; **Run automatically** syncs every half second.
- Names match ignoring case. If two blendshapes on a child differ only by case, the pass stops and offers exact matching; **Case-sensitive** switches it by hand.
- **Manual link** maps a master blendshape to a differently named child blendshape.
- Ctrl+Z undoes a sync and stops automatic syncing. **Set All to Original** puts every weight back as it was when its renderer was assigned, or when the scene was last opened if that was later.
- Syncing pauses during animation preview or recording, and Animator graph editing. Play Mode currently ends the scene's jobs. Known bugs are listed in `docs/instructions/bugcheck.md` and `docs/instructions/bugcheck-review.md`.
- Jobs keep running after their window closes, are listed in the Main Menu's General Tools > Blendshape Sync sub-tab, and are saved per scene for this user.
- Only renderer weights change; meshes and animation clips are never changed.

## 5. Flow chart

```mermaid
flowchart TD
    A[Job: master and children] --> B{Sync Now, or automatic tick?}
    B --> C{Paused? Play Mode, preview, recording, Animator editing}
    C -- Yes --> Z[Wait]
    C -- No --> D[For each child: match blendshape names and manual links]
    D --> E{Names differ only by case?}
    E -- Yes --> F[Stop, offer exact matching]
    E -- No --> G[Copy the master's weights to the child, one undo step]
```

## 6. References

- Unity's SkinnedMeshRenderer blendshape API.
