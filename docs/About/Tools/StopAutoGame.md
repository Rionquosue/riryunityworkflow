# Stop Auto Game

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | Tools > RiryTools > Debug Tools > Stop Auto Game (toggle) | |
| Main Menu | Debug Tools | Stop Auto Game (toggle) |

## 2. Brief description

Takes the focus back from the Game view after Play Mode starts.

## 3. What the tool can be used for

- Staying in the Scene view or another window when entering Play Mode.

## 4. How the tool behaves

- On by default, per user, for every project on the computer.
- Shortly after Play Mode starts (usually within a second), the front tab of every dock and every floating window is focused again, one after another. The last one keeps the focus; it may not be the window you were in.
- If the layout had no Game view, every Game view is closed when Play Mode ends, also one you opened yourself.
- With Play Maximized the Game view stays maximised.
- Unity has its own settings for this: Play Unfocused in the Game view's toolbar, and Create Game View On Play in Preferences > General. With Play Unfocused, turn this tool off.

## 5. Flow chart

```mermaid
flowchart TD
    A[Play Mode starts] --> B{On?}
    B -- No --> Z[Nothing]
    B -- Yes --> C[Note the front windows, and whether a Game view is open]
    C --> D[Shortly after, focus them one by one]
    D --> E[Play Mode ends]
    E --> F{No Game view before Play Mode?}
    F -- Yes --> G[Close every Game view]
```

## 6. References

- Unity's `EditorApplication.playModeStateChanged`.
