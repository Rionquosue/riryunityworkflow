# Refresh Scripts

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | Tools > RiryTools > Debug Tools > Refresh Scripts | |
| Main Menu | Debug Tools | Refresh Scripts |

## 2. Brief description

Reloads all scripts and reopens the open RiryTools windows.

## 3. What the tool can be used for

- Seeing script and UI changes without restarting Unity.

## 4. How the tool behaves

- Closes the open RiryTools windows, imports changed files, reloads all scripts, then reopens those windows at their old positions.
- The windows start fresh: unsaved work, lists and choices in them are lost. Docked windows and popups reopen as floating windows.
- If a script doesn't compile, the windows stay closed until it does. In Play Mode they can stay closed until it ends (Unity's Script Changes While Playing setting).

## 5. Flow chart

```mermaid
flowchart TD
    A[Run] --> B[Note and close open RiryTools windows]
    B --> C[Import changed files]
    C --> D[Reload scripts]
    D --> E[Reopen those windows at their old positions]
```

## 6. References

- Unity's script compilation and domain reload.
