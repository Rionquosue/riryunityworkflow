# Avatar Migration Assistant

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | RiryTools > General Tools > PopUp Tools > Avatar Migration Assistant | |
| Right Click (hierarchy) | RiryTools > General Tools > PopUp Tools > Avatar Migration Assistant | the selected avatar as Source |
| Main Menu | General Tools > PopUp Tools | Avatar Migration Assistant |

## 2. Brief description

Copies components and settings from an old avatar (source) to a new one (target), and can retarget the new avatar's animations.

## 3. What the tool can be used for

- Moving an avatar's setup (PhysBones, contacts, constraints, VRCFury and other components) onto a new version of the same avatar.
- Keeping the avatar's animations working after the new version's hierarchy changed.

## 4. How the tool behaves

- Objects are matched between the two avatars (the object map). Anything left unmatched, or everything when **Manual matching** is on, is shown in the Manual matching window first.
- A pre-flight check lists issues and asks its questions.
- Copy first makes a dry run and logs the duplicates it finds: components the target already has on the same object with every value the same. A component with any value different is not a duplicate.
- The run then copies the chosen component types in a fixed order without those duplicates, repoints references to the target's objects (those to a duplicate go to the one already there), and corrects rotation and scale. Each step is guarded, so one failure is logged and the rest continues. The whole run is one undo group, and a report window lists the results.
- **Dry run** does the same run, shows how many components it would copy and what it would leave out, duplicates included, in the report, then undoes all of it, so the target is left as it was.
- **Retarget animations** duplicates the target's controllers and the clips they use into a migrated folder, rewrites the clips' paths for the new hierarchy through the object map, points the duplicated controllers at the duplicated clips, and points the target at the duplicates.
- The source avatar and the original files are never changed.
- Without the VRChat SDK it still runs, with the VRChat parts left out.

## 5. Flow chart

```mermaid
flowchart TD
    A[Choose source and target avatars] --> B[Build the object map]
    B --> C{Anything unmatched, or Manual matching on?}
    C -- Yes --> D[Manual matching window]
    C -- No --> E[Pre-flight check]
    D --> E
    E --> I[Dry run: find and log duplicates, then undo it all]
    I --> F[Copy the other chosen components in run order]
    E -. Dry run .-> DR[Same run, report, then undo it all]
    F --> G[Repoint references to the target]
    G --> H[Correct rotation and scale]
    H --> J[Run report, one undo group]
    J --> K{Retarget animations?}
    K -- Yes --> L[Duplicate controllers and clips into the migrated folder, rewrite paths, point the target at them]
    K -- No --> M[Done]
    L --> M
```

## 6. References

- VRChat SDK component types, VRCFury (read by type name).
