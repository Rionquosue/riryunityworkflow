# Clean Animation Keys

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | RiryTools > Animator Tools > Clean Animation Keys | |
| Main Menu | Animator Tools | Clean Animation Keys |
| Right Click (project) | RiryTools > Animator Tools > Clean Animation Keys | |
| Animation window | Clean Keys | |

## 2. Brief description

Removes blank blendshape curves and static bone transform curves from animation clips. A static bone is one with at most two key times and the same start and end (to 3 decimal places), whatever its pose.

## 3. What the tool can be used for

- Cleaning animations from exporters that key every bone and shapekey, so the clips only animate what actually changes.

## 4. How the tool behaves

- Opened from the Project window's right-click **RiryTools > Animator Tools > Clean Animation Keys** with clips selected, from **Tools > RiryTools > Animator Tools**, from the Main Menu's Animator Tools tab, or with **Clean Keys** in the Animation window.
- The window opens against the left edge of Unity's main window, unless it is already open or docked. It lists up to 64 animations and says how many more were left out.
- A held pose, a bone hidden with scale 0 and a blank shapekey that switches something off count as static or blank, so whitelist them if they matter. An animation gets shorter when its longest curves are removed.
- A name **Whitelist** and four **Keep** rules decide what stays; the per-animation **Whitelist** lists only keys that would be removed.
- **Preview** (a foldout) lists, per animation, the shapekeys and bones Clean would remove with their curve counts, and the animations it would skip. It changes nothing.
- **Clean** removes the rest and shows how many curves were removed. One undo step restores every animation; the open window saves them at once (without it, save the project).
- Animations that are imported, write-protected or in an installed package are skipped, with the reason in Preview and the log.
- Extract Animations uses the same cleaning, with its own options.

## 5. Flow chart

```mermaid
flowchart TD
    A[Add clips] --> B[Set whitelist and Keep rules]
    B --> P[Preview: what would be removed]
    P --> C[Clean]
    C --> D[For each curve: blank or static?]
    D -- No --> E[Keep]
    D -- Yes --> F{Whitelisted or kept by a rule?}
    F -- Yes --> E
    F -- No --> G[Remove]
    G --> H[Summary, one undo step]
```

## 6. References

- Unity's `AnimationUtility` curve API.
