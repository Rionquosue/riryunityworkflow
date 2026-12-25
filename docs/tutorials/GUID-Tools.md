# Tutorial: GUID Tools

Give assets new GUIDs without breaking references, and fix references that
point to assets that no longer exist.

Before starting: set **Edit > Project Settings > Editor > Asset Serialization**
to **Force Text**, save your scenes, close Prefab Mode (GUID Regenerator refuses to run in it), and commit or back up
the project. These tools write files directly and bypass Undo.

## Regenerate GUIDs

Use this when an asset must stop being treated as the original it was copied
from. A copy made inside the project already gets its own GUID when Unity imports it.

1. Select the assets or folders in the Project window. Folders include
   everything inside them; folder GUIDs themselves never change.
2. Right-click and choose **RiryTools > General Tools > PopUp Tools > GUID Regenerator**, or open
   **Tools > RiryTools > General Tools > PopUp Tools > GUID Regenerator**. Right-click runs on the
   selection at once; the menu entry opens a window where you can change the list first.
3. Confirm. The references in Unity's usual file types and in text files are updated, and the
   open scenes are reloaded from disk. References in `.scenetemplate`, `.brush`, `.tss` and
   `.mesh` files, and GUIDs written in upper case, are not found: set those again by hand.

A scene with baked lighting can't be regenerated, because its lighting data is always
binary: clear the baked lighting, regenerate, then bake again.

Each change is recorded in `ProjectSettings/RiryToolsGuidRemap.tsv`. Commit that file;
the repair tool uses it later.

## Repair missing references

Use this when a scene or prefab shows missing scripts or missing assets, for
example after restoring an old copy of a file.

1. Select the broken scenes, prefabs or their folders.
2. Right-click and choose **RiryTools > General Tools > PopUp Tools > GUID Repair** (or
   **Tools > RiryTools > General Tools > PopUp Tools > GUID Repair**, which opens a window to choose them in).
3. The **Broken References** window lists each missing GUID, the files that use
   it, and every replacement found, with how each was found (remap ledger, logs,
   Git history, name match, or a backup restored from Git).
4. Choose one for each row, or pick any asset under **Other**. Rows still in a
   red box have nothing chosen and are left as they are.
5. If you chose a Git backup and it lists problems, click **Fix** or **Accept
   break** for each.
6. Click **Apply**. Backups are restored, the files are rewritten and the open
   scenes reloaded.

## Housekeeping

**Tools > RiryTools > Debug Tools > Delete GUID Reference Cache** deletes the regenerator's cache in `Library`. Logs are
in `Logs/RiryTools/GuidTools`.
