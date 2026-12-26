# Script Load Guard

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | Tools > RiryTools > Debug Tools > Script Load Guard (toggle) | |
| Main Menu | Debug Tools | Script Load Guard (toggle) |

## 2. Brief description

Stops a scene or prefab that loaded with far fewer objects than its file holds from being saved.

## 3. What the tool can be used for

- Protecting a scene or prefab from being overwritten when a broken package script made it load empty.

## 4. How the tool behaves

- Compares a scene or prefab with its file just after it is opened, and acts when none or fewer than half of the objects loaded.
- Names the scripts that logged errors during the load, if it can. For a prefab, errors from the 5 seconds before are listed too, the older ones marked as such.
- Blocks saving it, so the good file is not overwritten, and holds the editor in a window until it is resolved. Unity doesn't compile scripts while the window is open: choose **Open Empty Scene**, fix the script, then open the file again.
- **Reload From Disk** and **Open Empty Scene** close the blocked scenes without saving. Other open scenes stay open.
- Not noticed: the scene Unity opens at its start, losses after a script reload or Play Mode, objects lost later, missing scripts on objects that are there, binary files, and lost objects in a scene whose prefab instances make up for the number.
- Can be turned off from the menu or the Main Menu's Debug Tools tab.

## 5. Flow chart

```mermaid
flowchart TD
    A[Scene or prefab opened] --> B{None, or fewer than half, of the objects loaded?}
    B -- No --> Z[Nothing]
    B -- Yes --> C[Find the script that logged errors during the load]
    C --> D[Block saving this file]
    D --> E[Hold the editor in the guard window until resolved]
```

## 6. References

- Unity's scene loading and save callbacks.
