# Menu Mockup

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | RiryTools > Debug Tools > Menu Mockup | |

## 2. Brief description

Lays out an example editor window from blocks.

## 3. What the tool can be used for

- Sketching how a tool window should look before it is built.

## 4. How the tool behaves

- Every component is a block; blocks nest and lay out like flexbox.
- Blocks are added from a Components palette. A **Tabs** block holds its own blocks per tab, styled like the Main Menu's tabs.
- Two windows open side by side: **Edit**, the mockup itself, and **Components**, the palette with **New**, **Save Mockup** and **Load**.
- The handles on a block's sides resize it, double-clicking a block edits its text, and right-clicking it sets its layout or deletes it.
- Mockups are saved as `.yml` files in `Documents/RiryTools/Mockups`; nothing is compiled.
- Closing Edit doesn't ask about unsaved work. Known bugs are listed in `docs/instructions/bugcheck.md` and `docs/instructions/bugcheck-review.md`.

## 5. Flow chart

```mermaid
flowchart TD
    A[New or open mockup] --> B[Add blocks from the Components palette]
    B --> C[Nest and arrange blocks]
    C --> D[Preview the layout]
    D --> E[Save as .yml in Documents/RiryTools/Mockups]
```

## 6. References

- Flexbox layout rules.
