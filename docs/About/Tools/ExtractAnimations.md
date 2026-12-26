# Extract Animations

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | Tools > RiryTools > Animator Tools > Extract Animations | |
| Main Menu | Animator Tools | Extract Animations |
| Right Click (project) | RiryTools > Animator Tools > Extract Animations | |

## 2. Brief description

Copies a model's animation clips into separate clips.

## 3. What the tool can be used for

- Getting editable animation clips out of an FBX or other model file that holds several animations.

## 4. How the tool behaves

- Opened from the Project window's right-click **RiryTools > Animator Tools > Extract Animations** (for any model file; of several selected models one is taken, and the window says which), from **Tools > RiryTools > Animator Tools**, or the Main Menu's Animator Tools tab.
- Copies the model's clips into an `Animations` folder (or a chosen destination) as plain bone-curve clips, importing the model as Generic for the copy and putting its import settings back afterwards. Files there that were edited or not made by the tool are named first: **Replace**, **Keep** or **Cancel**. One Ctrl+Z after Extract brings back replaced clips (saved at once while the window is open); new files stay.
- Can clean the copies with Clean Animation Keys, with its own options and whitelist (**Configure**; before the first Extract it lists the model's own, read-only clips). Automatic runs clean only while **Save animation extract settings** is on.
- Can run automatically when the model is first imported into a folder with import presets, when a folder preset is applied to it, or after a Better FBX export. It doesn't run when an existing model file changes.
- Write-protected clips are skipped with a warning.
- Settings that differ from the defaults are kept beside the model in a hidden file, which is staged in Git. They don't follow the model when it is renamed or moved.

## 5. Flow chart

```mermaid
flowchart TD
    A[Model with embedded animations] --> B[Import as Generic for the copy]
    B --> C[Copy each clip as a bone-curve clip]
    C --> F[Save into Animations folder or destination]
    F --> D{Clean keys on?}
    D -- Yes --> E[Clean Animation Keys with its options, saved again]
    D -- No --> G[Put the import settings back]
    E --> G
```

## 6. References

- Unity's model importer and `AnimationUtility`; Clean Animation Keys.
