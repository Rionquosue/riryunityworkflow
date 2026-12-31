# Import Presets

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | RiryTools > General Tools > Import Presets > Set Folder Import Presets / Save Import Preset / Open Import Preset Library | |
| Main Menu | General Tools > Import Presets | Set Folder Import Presets, Save Import Preset, Open Import Preset Library |
| Right Click (project) | RiryTools > General Tools > Import Presets > Set Folder Import Presets | |
| Right Click (project) | RiryTools > General Tools > Import Presets > Save Import Preset | |

## 2. Brief description

Assigns import presets to folders by file type and applies them to newly imported files.

## 3. What the tool can be used for

- Making every new texture, model or Blender file in a folder import with the settings you want.
- Setting the files already in a folder to those settings too, when you click **Apply**.

## 4. How the tool behaves

- **Save Import Preset** saves a preset from an asset's importer into a shared library in `Documents/RiryTools/ImportPresets`, grouped into configurations.
- **Set Folder Import Presets** picks a preset per file type in a folder. File types are told apart by their importer (all images are one type, all models another), and, as the **Filters** choose, by tags in the file name (PBR map names by default, editable) and `_word` name endings.
- New files get the folder's presets when they are first imported. An ordinary reimport changes nothing, so settings you change by hand stay.
- **Apply** also reimports the files already in the folder whose type's preset changed, after asking, and replaces their settings, those made by hand included.
- While files from outside Unity are dragged over a Project folder that has presets, a box under the folder shows the preset each file will get. When a rule names only a configuration, the scroll wheel cycles its presets, and the one shown is used when the file is imported (within a minute of the drag). The windows always write one preset, so only a rule file written by hand has a choice. The box doesn't show on Linux, where Unity doesn't give the dragged files' names.
- Better FBX can export Blender files through Blender.

## 5. Flow chart

```mermaid
flowchart TD
    A[File imported for the first time] --> B{Folder has presets?}
    B -- No --> Z[Unity defaults]
    B -- Yes --> C[File type: importer, plus tag or _word ending per Filters]
    C --> P{Picked with the scroll wheel while dragging?}
    P -- Yes --> E
    P -- No --> D{Preset for that type?}
    D -- Yes --> E[Apply the preset to the importer]
    D -- No --> Z
```

## 6. References

- Unity's Preset system; Substance Painter's PBR map names for the default tags; Blender for Better FBX.
