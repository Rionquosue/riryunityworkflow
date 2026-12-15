# This file dictates how the menus should be structured

As the tool updates, please follow existing menu structure. If a tool does not have an assigned section, it should be assigned the one most relevant to its behaviour or given a new entry accordingly.

## Common rules

All items should have a single window built for them. The main menu will embed or call these windows as required.

All naming conventions should be consistent across the board. Any names that do not match up should be reviewed.

Consistent names should all be simple and descriptive of what that tool is used for. Such as "GUID Tools" being a tool that will find and repair missing GUID's, regenerate all GUID's for a selected object, or regenerate all GUID's within a specific directory. "GUID Tools" is simple and descriptive, the rest of the buttons and conventions as sub-tools of this should follow suit.

If an item requires fixed height or width to be usable, it should not be docked in the Main Menu and instead be moved to a window-call button within the appropriate category. Such as "Tools" "Debug" or "Animator Tools"

### Right click menu

Laid out like the Main Menu's tabs (General Tools, Menu Tools, Animator Tools), with only the tools that take the selection as context. The Hierarchy-only tools come last, after a separator.

**Hierarchy**

    * General Tools >
        * Blendshape Sync (the selected Skinned Mesh Renderer as master)
        * Constraint Tools >
            * Train
            * Bezier
            * Insertable prop
            * Dual axis detector
            * Three axis detector
        * PhysBone and Contact Overview (the selected object's avatar)
        * PopUp Tools >
            * Avatar Migration Assistant (the selected avatar as Source)
    * Menu Tools (the selected avatar as target)
    * Animator Tools >
        * Find and Replace
        * Controller Cleaner (the selected Animator's controller)
        * Animation Path Repair (the selected object's avatar)
    ---
    * Attach To
    * Invert Global Position
    * Find scripts that reference this

**Project folder**

    * General Tools >
        * Import Presets >
            * Set Folder Import Presets
            * Save Import Preset (only when clicking file, else grayed)
        * PopUp Tools >
            * Material Cleaner
            * Prefab Cleaner
            * GUID Regenerator
            * GUID Repair
    * Animator Tools >
        * Find and Replace
        * Clean Animation Keys
        * Extract Animations
        * Animation Path Repair (the selected clips and the clips in selected folders)
    ---
    * Find Unused Assets (only for one selected folder)

### Toolbar menu

    Formatted as breadcrumbs where > expands into a submenu. Laid out like the Main Menu's tabs.

**Tools > RiryTools**

    * Main Menu
    * General Tools >
        * Blendshape Sync
        * Import Presets >
            * Set Folder Import Presets
            * Save Import Preset
            * Open Import Preset Library
        * Constraint Tools >
            * Train
            * Bezier
            * Insertable prop
            * Dual axis detector
            * Three axis detector
        * PhysBone and Contact Overview
        * AutoSync >
            * [ ] Sync
            * Configuration
        * PopUp Tools >
            * Avatar Migration Assistant
            * IconCap
            * Material Cleaner
            * Prefab Cleaner
            * GUID Regenerator
            * GUID Repair
            * GUID Broken Reference Checker
    * Menu Tools
    * Animator Tools >
        * Find and Replace
        * Clean Animation Keys
        * Controller Cleaner
        * Extract Animations
        * Animation Path Repair
    * Debug Tools >
        * Refresh Scripts
        * Find Null References
        * Menu Mockup
        * Delete GUID Reference Cache
        * Pipeline Manager Detach
        * Pipeline Manager Re-attach
        * [ ] Stop Auto Game
        * [ ] Script Load Guard
        * [ ] Stop all tool scripts
    * FTEmulator
    * Documentation

FTEmulator has no right-click entry. The entry and the Main Menu's FTEmulator tab come from FTEmulator's own package, `com.riry.ftemulator`; without it (or without the VRChat SDK) RiryTools keeps the entry and the tab, saying why FTEmulator is not available.

### Main menu

Structured in such a way that it can be presented as a table. Laid out as cells. Cells left blank are to be considered blank space in the tool tab. If components of a tool are not present they can be assumed to be filled in, as this table is primarily to structure the tabs and what is laid out within them instead of the structure of each tool. Where there is no [ ] as a selected menu item, this tab is assumed to be an unordered list of buttons that will call the popups for those selected tools.

#### Main tab

Where [] contains the currently active tab. The primary tabs are General Tools, Menu Tools, Animator Tools, Debug Tools and FTEmulator, always on one row. General Tools has the sub-tabs Blendshape Sync, Import Presets, Constraint Tools, PhysBone and Contact Overview, AutoSync and PopUp Tools; Import Presets and Constraint Tools have sub-tabs of their own. FTEmulator has the sub-tabs FTEmulator and Snapshots; its Playback tab has the foldouts Gesture playback and FBT emulation. PopUp Tools lists the tools that need their own window, as buttons. FTEmulator's debug tables need the width, so they open as a popup (Open debug window).

| [General Tools] | Menu Tools | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| [Blendshape Sync] | Import Presets | Constraint Tools | PhysBone and Contact Overview | AutoSync | PopUp Tools |
| Running sync job list |  |  |  |  |  |
| Add / edit job (opens popup) |  |  |  |  |  |

---

| [General Tools] | Menu Tools | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Blendshape Sync | [Import Presets] | Constraint Tools | PhysBone and Contact Overview | AutoSync | PopUp Tools |
| [Set Folder Import Presets] | Save Import Preset | Import Preset Library |  |  |  |
| Set Folder Import Presets UI here |  |  |  |  |  |

---

| [General Tools] | Menu Tools | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Blendshape Sync | [Import Presets] | Constraint Tools | PhysBone and Contact Overview | AutoSync | PopUp Tools |
| Set Folder Import Presets | [Save Import Preset] | Import Preset Library |  |  |  |
| Asset: the selected asset's path |  |  |  |  |  |
| Importer: its importer type |  |  |  |  |  |
| Configuration ▾ (New configuration, or an existing one) |  |  |  |  |  |
| New name (with New configuration) |  |  |  |  |  |
| Preset name |  |  |  |  |  |
| Open Library | Save | Close |  |  |  |

---

| [General Tools] | Menu Tools | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Blendshape Sync | [Import Presets] | Constraint Tools | PhysBone and Contact Overview | AutoSync | PopUp Tools |
| Set Folder Import Presets | Save Import Preset | [Import Preset Library] |  |  |  |
| Display Import Preset Library here |  |  |  |  |  |
| Click to open in explorer | File input box here | Save import preset (creates from selected in input box) |  |  |  |

---

| [General Tools] | Menu Tools | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Blendshape Sync | Import Presets | [Constraint Tools] | PhysBone and Contact Overview | AutoSync | PopUp Tools |
| [Train] | Bezier | Insertable prop | Dual axis detector | Three axis detector |  |
| Train UI here |  |  |  |  |  |

---

| [General Tools] | Menu Tools | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Blendshape Sync | Import Presets | [Constraint Tools] | PhysBone and Contact Overview | AutoSync | PopUp Tools |
| Train | [Bezier] | Insertable prop | Dual axis detector | Three axis detector |  |
| Bezier UI here |  |  |  |  |  |

---

| [General Tools] | Menu Tools | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Blendshape Sync | Import Presets | [Constraint Tools] | PhysBone and Contact Overview | AutoSync | PopUp Tools |
| Train | Bezier | [Insertable prop] | Dual axis detector | Three axis detector |  |
| Insertable prop UI here |  |  |  |  |  |

---

| [General Tools] | Menu Tools | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Blendshape Sync | Import Presets | [Constraint Tools] | PhysBone and Contact Overview | AutoSync | PopUp Tools |
| Train | Bezier | Insertable prop | [Dual axis detector] | Three axis detector |  |
| Source field |  |  |  |  |  |
| Relative to field |  |  |  |  |  |
| Flat plane ▾ (X, Y, Z) |  |  |  |  |  |
| Space ▾ (Local, World) |  |  |  |  |  |
| Offset |  |  |  |  |  |
| Parameters: Right, Up |  |  |  |  |  |
| Build dual axis detector |  |  |  |  |  |

---

| [General Tools] | Menu Tools | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Blendshape Sync | Import Presets | [Constraint Tools] | PhysBone and Contact Overview | AutoSync | PopUp Tools |
| Train | Bezier | Insertable prop | Dual axis detector | [Three axis detector] |  |
| Source field |  |  |  |  |  |
| Relative to field |  |  |  |  |  |
| Flat plane ▾ (X, Y, Z) |  |  |  |  |  |
| Space ▾ (Local, World) |  |  |  |  |  |
| Offset |  |  |  |  |  |
| Parameters: Top, BottomLeft, BottomRight |  |  |  |  |  |
| Build three axis detector |  |  |  |  |  |

---

| [General Tools] | Menu Tools | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Blendshape Sync | Import Presets | Constraint Tools | [PhysBone and Contact Overview] | AutoSync | PopUp Tools |
| Avatar field, Use selection, Scan |  |  |  |  |  |
| PC and Quest counts with their ranks |  |  |  |  |  |
| PhysBones, PhysBone Colliders, Contacts (foldouts, Select) |  |  |  |  |  |
| Remove empty and duplicate collider entries |  |  |  |  |  |

---

| [General Tools] | Menu Tools | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Blendshape Sync | Import Presets | Constraint Tools | PhysBone and Contact Overview | [AutoSync] | PopUp Tools |
| ☐ Sync |  |  |  |  |  |
| Git Configuration block |  |  |  |  |  |

---

| [General Tools] | Menu Tools | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Blendshape Sync | Import Presets | Constraint Tools | PhysBone and Contact Overview | AutoSync | [PopUp Tools] |
| Avatar Migration Assistant |  |  |  |  |  |
| IconCap |  |  |  |  |  |
| Material Cleaner |  |  |  |  |  |
| Prefab Cleaner (popup: Target Scene, Project or Prefab) |  |  |  |  |  |
| GUID Regenerator (popup: assets and folders, filled from the Project selection) |  |  |  |  |  |
| GUID Repair (popup: assets and folders, filled from the Project selection) |  |  |  |  |  |
| GUID Broken Reference Checker |  |  |  |  |  |

---

| General Tools | [Menu Tools] | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| [Parameter budget] | Menu manager (opens the Menu Tools window) | Find Unused Params |  |  |  |
| Parameter budget UI here |  |  |  |  |  |

---

| General Tools | [Menu Tools] | Animator Tools | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Parameter budget | Menu manager (opens the Menu Tools window) | [Find Unused Params] |  |  |  |
| Expression Parameters (unused): name, type, Select, Remove |  |  |  |  |  |
| Animator parameters (unused): name, type, controllers, Select, Remove |  |  |  |  |  |
| Type mismatches (listed only) |  |  |  |  |  |
| Remove all unused |  |  |  |  |  |

---

| General Tools | Menu Tools | [Animator Tools] | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| [Find and Replace] | Clean Animation Keys | Controller Cleaner | Extract Animations | Animation Path Repair |  |
| Find and Replace UI here |  |  |  |  |  |

---

| General Tools | Menu Tools | [Animator Tools] | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Find and Replace | [Clean Animation Keys] | Controller Cleaner | Extract Animations | Animation Path Repair |  |
| [Select Clean Target(s) field] |  |  |  |  |  |
| Clean animation keys UI here |  |  |  |  |  |

---

| General Tools | Menu Tools | [Animator Tools] | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Find and Replace | Clean Animation Keys | [Controller Cleaner] | Extract Animations | Animation Path Repair |  |
| Controller field + Scan |  |  |  |  |  |
| Scan scene controllers | Scan all controllers in project |  |  |  |  |
| Clean all |  |  |  |  |  |
| Results: controller, unused count, Clean |  |  |  |  |  |

---

| General Tools | Menu Tools | [Animator Tools] | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Find and Replace | Clean Animation Keys | Controller Cleaner | [Extract Animations] | Animation Path Repair |  |
| Extract Animations UI here |  |  |  |  |  |

---

| General Tools | Menu Tools | [Animator Tools] | Debug Tools | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Find and Replace | Clean Animation Keys | Controller Cleaner | Extract Animations | [Animation Path Repair] |  |
| Avatar field, Use selection (clips chosen in the Project window, Clear) |  |  |  |  |  |
| Scan |  |  |  |  |  |
| Broken paths: clips, where paths start, Move to, Or pick |  |  |  |  |  |
| Repair |  |  |  |  |  |

---

| General Tools | Menu Tools | Animator Tools | [Debug Tools] | FTEmulator |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Refresh Scripts |  |  |  |  |  |
| Find Null References |  |  |  |  |  |
| Menu Mockup |  |  |  |  |  |
| Delete GUID Reference Cache |  |  |  |  |  |
| Pipeline Manager Detach |  |  |  |  |  |
| Pipeline Manager Re-attach |  |  |  |  |  |
| ☐ Stop Auto Game |  |  |  |  |  |
| ☐ Script Load Guard |  |  |  |  |  |
| ☐ Stop all tool scripts |  |  |  |  |  |

---

| General Tools | Menu Tools | Animator Tools | Debug Tools | [FTEmulator] |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| [FTEmulator] | Snapshots |  |  |  |  |
| State, Avatar, Driver, Driving | Rescan |  |  |  |  |
| Avatar backend, ▸ Evidence |  |  |  |  |  |
| Hardware limits, Behavior | View allowed channels |  |  |  |  |
| [Playback] | OSC | Manual |  |  |  |
| Recording | Browse… |  |  |  |  |
| Animation | Check validity |  |  |  |  |
| Play / Pause | Stop | Loop | ☐ Autoplay | Speed |  |
| ▸ Gesture playback: ☐ Play gesture track | Gesture parameters (opens popup) |  |  |  |  |
| ▸ FBT emulation |  |  |  |  |  |
| Start | Stop |  |  |  |  |
| ☐ Active listening |  |  |  |  |  |
| ☐ Freeze output |  |  |  |  |  |
| Open debug window (opens popup) | Reset overrides |  |  |  |  |

FTEmulator > OSC: Bind address, Receive port, ☐ Discovery, Advertised identity, Tracking app, Last payload, Traffic, then Restart connection | Copy diagnostics. FTEmulator > Manual: ☐ Write manual values to the avatar. Recordings are made by the companion's Recorder; FTEmulator only plays them.

FTEmulator > Snapshots:

| Scrub |  |  |  |  |  |
| :---: | :---: | :---: | :---: | :---: | :---: |
| Play / Pause | Stop | Loop | ☐ Autoplay | Speed |  |
| New Snapshot | Clear |  |  |  |  |
| *snapshot name* | Apply | Rename | Delete |  |  |

FTEmulator debug window (popup): Face Tracking Parameters | Gesture parameters | Hardware controls | Mappings | Diagnostics. The first two list each parameter as *parameter name* | Remap target | On | Pause | Manual | Off | *value 0-100*.
