# Material Cleaner

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | Tools > RiryTools > General Tools > PopUp Tools | Material Cleaner |
| Main Menu | General Tools > PopUp Tools | Material Cleaner |
| Right Click (project) | RiryTools > General Tools > PopUp Tools > Material Cleaner | the selected material fills the Material field |
| Broken References window | Call material cleaner | |

## 2. Brief description

Removes texture, float and color entries a material's current shader doesn't have, and clears texture references whose texture can't be loaded (deleted, or its import failed).

## 3. What the tool can be used for

- Clearing texture references and settings left in a material from a shader it used before.

## 4. How the tool behaves

- Scans one material, the materials the open scenes use (any component that references one), or every `.mat` in the project's Assets. Materials inside models or packages are left out. The scene scan leaves out the skybox, materials in animation clips and a prefab open in Prefab Mode. The project scan leaves out materials in `.asset` files and further materials inside a `.mat` file; both can be scanned from the Material field.
- A material whose shader is missing is skipped, and listed as Clean.
- Each row shows the count with a **Clean** button; **Clean all** cleans every listed material, without asking first. After Ctrl+Z, scan again to see the entries in the list.
- After scanning the one material in the Material field, if any of its texture slots references a texture that can't be loaded (deleted, or its import failed; shown as Missing), a warning listing them and a **Clean broken overrides** button appear at the bottom. It sets those textures to None and keeps the slots (scale and offset stay), as one undo step, and logs the slots. It is not offered after scanning scene or project materials, so many materials aren't changed at once. Materials with a missing shader are still checked.
- Clean removes the texture slots (and the textures they reference), floats and colors that the shader doesn't have. Integer properties are not checked. Settings kept for another shader are lost: switching back to it gives its defaults. Each Clean is one undo step, and the log lists what was removed. Cleaned materials are saved to disk right away, so the GUID broken reference checker sees the change on Rescan; Ctrl+Z restores the material, written on the next save.

## 5. Flow chart

```mermaid
flowchart TD
    A[Pick: one material, scene materials, or all in project] --> B[For each material: read saved textures, floats and colors]
    B --> C{Shader missing?}
    C -- Yes --> D[Skip]
    C -- No --> E[Entries the shader doesn't have]
    E --> F[List results]
    F --> G{Clean?}
    G -- Yes --> H[Delete those entries, one undo step, log them]
    F --> I{One material scanned and broken texture references?}
    I -- Yes --> J[Clean broken overrides: set them to None, one undo step, log them]
```

## 6. References

- Unity's material serialization (`m_SavedProperties.m_TexEnvs`, `m_Floats`, `m_Colors`).
