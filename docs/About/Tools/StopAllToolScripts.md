# Stop all tool scripts

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | Tools > RiryTools > Debug Tools > Stop all tool scripts (toggle) | |
| Main Menu | Debug Tools | Stop all tool scripts (toggle) |

## 2. Brief description

An emergency switch that keeps every RiryTools script from running.

## 3. What the tool can be used for

- Stopping RiryTools when one of its scripts misbehaves, without removing the package.

## 4. How the tool behaves

- While on, nothing starts on load: each tool's load hooks return at once, importers and save processors pass files through untouched, and every RiryTools window except Menu Mockup shows only a notice.
- Every menu entry is greyed out except this toggle, the Main Menu and Documentation.
- Saved for this user in this project, so it stays on through script reloads and restarts until turned off. Turned on during Play Mode, it may not be saved until scripts reload.
- Turning it on or off reloads scripts, and tools stop or start with that reload. With a compile error in the project, that is only once the error is fixed. In Play Mode with **Recompile After Finished Playing** (Preferences > General), it is when Play Mode ends.
- Files imported while it is on don't get folder import presets later, and scenes or prefabs saved meanwhile aren't committed by AutoSync until saved again.
- RiryTools only runs in the editor, so builds and uploaded avatars aren't affected.
- If Unity doesn't get as far as its menus: close Unity, open `UserSettings/EditorUserSettings.asset` in a text editor, and set `value: 52` under `RiryTools.StopAllToolScripts.Enabled:` (52 is on, 53 is off). The entry is there once the switch has been used in the project.

## 5. Flow chart

```mermaid
flowchart TD
    A[Toggle Stop all tool scripts] --> B[Save the setting for this user and project]
    B --> G{Compile error, or Play Mode that delays reloads?}
    G -- Yes --> H[The reload waits; tools keep running or stay stopped until then]
    H --> C[Reload scripts]
    G -- No --> C
    C --> D{On?}
    D -- Yes --> E[Hooks, importers and save processors return at once; windows show a notice; menus greyed out]
    D -- No --> F[Every tool starts as usual]
```

## 6. References

- Unity's `EditorUserSettings` and `EditorUtility.RequestScriptReload`.
