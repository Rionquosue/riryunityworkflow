# Changelog


----

## 0.2.0

### Added

- **Attach To**: snaps the selected objects to an avatar's bone, then offers to reparent them, unpacking prefabs only after a warning. In the Hierarchy's right-click menu; each added bone has a Remove button.
- **Avatar Migration Assistant**: copies components and settings from an old avatar to a new one and retargets its animations. Dry run makes the same run, reports it and undoes it all. Automatic and manual object matching, type rules read from `types.yml`, and migration of unpacked avatars onto packed prefabs with different meshes.
- **FTEmulator** (VRChat Avatars SDK 3.7.0 or newer, Gesture Manager 3.9 or newer; native face tracking needs SDK 3.10.6): a face tracking emulator for Play Mode. Takes VRCFaceTracking's OSC output (its own receiver and OSCQuery service, without a VRChat client) or manual values, holds them to a hardware profile (Quest Pro, Babble, Vive, or unrestricted), and drives the avatar Gesture Manager runs through native face tracking or FT/v2 parameters. The avatar is picked by itself (the one Gesture Manager runs or would load, else the scene's only active avatar), and Start loads it into a Gesture Manager that runs none. A debug window shows live and applied values per parameter, tracking key and hardware control. The Playback tab plays a recording made by the companion's Recorder (`.mkv` or `.ftrec.jsonl`) back through the receiver at its recorded times. Webcam input is not included.
- **FTEmulator > Playback > FBT emulation**: plays the full-body track the companion's Recorder now attaches to its `.mkv` (`body.fbtrack.json`: headset, controllers and trackers from SteamVR) onto the avatar with the recording. Bind at the T pose sets each device's bone and offset, stored per avatar; poses are interpolated linearly between samples; Final IK's VRIK solves when Final IK is installed, RiryTools' own solver otherwise. Devices show in the Scene view as octahedrons coloured per pole.
- **FTEmulator > Playback > Gesture playback**: plays the recording's parameters that are not face tracking onto the avatar, split from face tracking in Unity. **Remap target** connects each recorded parameter to an avatar parameter automatically by name and fuzzy search (Menu Tools' scan finds VRCFury and Modular Avatar parameters), or by a searchable dropdown; stored per avatar and recording.
- **FTEmulator > Snapshots**: named quick-poses of the face tracking values, kept in Documents/RiryTools/FTEmulator/Snapshots. Scrub slider and playback options (greyed out until a recording is loaded), New Snapshot, Clear, and Apply, Rename and Delete per snapshot.
- **FTEmulator debug window**: Parameters and Expressions are replaced by Face Tracking Parameters and Gesture parameters (*parameter name* | Remap target | On | Pause | Manual | Off | *value 0-100*). Live and Hold are now On and Pause.
- **IconCap**: captures square PNG icons from the Scene View through an effect stack, with jobs, presets and Icon Generator assets.
- **Main Menu**: one dockable window with the tabs General Tools (sub-tabs Blendshape Sync, Import Presets, Constraint Tools, PhysBone and Contact Overview, AutoSync and PopUp Tools, the last with buttons for the tools that open in their own window), Menu Tools, Animator Tools, Debug Tools and FTEmulator.
- **Menu Mockup**: lays out an example editor window from blocks, including working tab strips (Tabs block), and saves it as `.yml`.
- **Menu Tools** (VRChat Avatars SDK 3.7.0 or newer): traces expression menu controls to their source (descriptor, VRCFury; Modular Avatar is not read for now) and compares the parameter budget with VRCFury's Parameter Compressor off and on. Its Menu manager previews the menu in Gesture Manager's radial in Edit Mode and plans moves, new submenus, new controls, menu icons, renames (radial right-click or triple-click in the list), deletes (radial right-click or the Delete key) and Move to… > <NULL> (a VRCFury Move Menu Item to a blank path). Change order (radial right-click) lays a submenu's controls out in their slots, page by page when VRCFury pages them, and plans the new order; Destructive Change order reorders the menu assets themselves. Apply makes them through the system that owns each control, as one undo step: menu assets are edited in place, never copied, and VRCFury paths inside a moved or renamed submenu follow it. Move to… is nested by submenu. An entry state can be saved and replayed by Gesture Manager in Play Mode; Reset menu state sets the preview back to its defaults. Rescan rebuilds the scan, preview and radial. Warns about controls sharing a name in one submenu and icons over 256 px; Apply menu_icon sets their max size with the `menu_icon` import preset.
- **Animator Tools > Find and Replace** (VRChat Avatars SDK): finds and replaces strings in animator state behaviours across an avatar's controllers or one controller, as one undo step: the whole string, only the searched text (Partial), or regular expression matches (Regex). Play Audio paths can be repathed to a scene object and Parameter Driver names mapped to a controller parameter; results open their state in the Animator window. Changes can be applied to the main prefab or to a child prefab.
- **Find Unused Assets** (Project right-click on a folder): lists the folder's files nothing in the project references, and clips that only sit in animator states nothing transitions to; Move all moves them to a folder in Assets (`Assets/unused/` by default), Delete all sends them to the system trash. The unreached states holding those clips are removed first, so the controllers don't keep states without their clips.
- **Find scripts that reference this** (Hierarchy right-click): lists the components in the selected object's avatar that reference it, each a link to its object.
- **Invert Global Position** (Hierarchy right-click): mirrors objects to the other side of their avatar and offers to move them under the mirrored bone.
- **Pipeline Manager Detach / Re-attach** (Debug Tools): saves and clears the avatar ID of every Pipeline Manager in the open scenes, and puts back the IDs VRChat confirms belong to your account, listing the others to change by hand.
- **PhysBone and Contact Overview** (General Tools, VRChat Avatars SDK): lists an avatar's PhysBones, PhysBone Colliders and Contacts with the SDK's counts for PC and Quest against their ranks, and removes empty and duplicate collider list entries as one undo step.
- **Animator Tools > Animation Path Repair**: finds binding paths that reach no object on the avatar (descriptor layers, VRCFury Full Controllers, Modular Avatar Merge Animators, or clips chosen in the Project window), suggests the closest object and moves the bindings as one undo step.
- **Menu Tools > Find Unused Params**: lists Expression Parameters and animator parameters nothing uses and removes them as one undo step; type mismatches are listed only.
- **Find Null References**: shows where each NullReferenceException in the Console was thrown and lists the empty or missing references involved, or scans the open scenes when the log gives nothing.
- **Animator Tools > Controller Cleaner**: finds animator controller sub-assets no layer reaches (states, state machines, transitions, blend trees, behaviours) in one controller, the open scenes' controllers or the whole project, and removes them after asking, one undo step per Clean.
- **Material Cleaner** (Tools > RiryTools > General Tools > PopUp Tools and the Main Menu's General Tools > PopUp Tools sub-tab): removes texture slots, floats and colors a material's current shader doesn't have, for one material, the open scenes' materials or the whole project, one undo step per Clean. After scanning one material, Clean broken overrides sets texture slots whose texture no longer exists in the project to None.
- **Refresh Scripts**: imports changed files, reloads all scripts, and reopens the open RiryTools windows with fresh state, from the Tools menu or the Main Menu's Debug Tools tab.

### Changed

- **Constraint Train** is now **Constraint Tools**, one window with five subtools:
  - **Train**: drives a bone chain onto physics chains with VRC Parent Constraints and a Motion Time clip. Each bone starts at rest, at one shared Start position, or at its own (Start position None, All or Per bone; the generated Rest chain is gone) and the real chain's end bone is where the train stops. The constraints are set up switched off with every source at 0 and the bones left at rest; the clip switches them on.
  - **Bezier**: rigs a bone chain to a cubic Bezier curve with VRC constraints, on the bones or a mechanism chain.
  - **Insertable prop** (SDK 3.10.6 or newer): a grabbable prop that slides back into its socket, or drops (thrown as a physics body on PC, onto a raycast hit on Android).
  - **Dual axis detector** and **Three axis detector**: VRC contacts that read how far Source moves left/right and up/down across a flat plane fixed to Relative to (X, Y or Z, Local or World). Proximity receivers go in `TiltDetector_<source>` under Relative to, the sender in `TiltSender_<source>` under Source, so a prefab stays packed. Dual axis lays out two receivers in an L, Three axis three in a triangle.
- **Script Load Guard** can be turned on and off, like Stop Auto Game.
- **Animator Tools** holds Find and Replace, Clean Animation Keys, Controller Cleaner and Extract Animations, in the Main Menu, the Tools > RiryTools menu and the Project window's right-click menu. The Clean Animation Keys window opens at the left edge of the main window.
- **GUID Tools**: Check for Broken References shows the object and field holding each broken reference (click to select it) and lists missing objects in assets that still exist. References can be ignored (also skipped by the save check), unused prefab overrides removed with Prefab Cleaner, and a reference repaired in Prefab Mode. The scan stops at animator controllers and shaders, which only the Project window's Repair Missing GUID References opens, and leaves out empty slots, prefab bookkeeping, unused controller sub-assets, material texture slots the shader doesn't have, references nothing reads and a file's references to itself. After Apply, Controller Cleaner is offered on the controllers it touched.
- **Blendshape Sync**: jobs can be named; blank keeps the master and child count.
- **AutoSync**: when the remote has new commits, the branch is fast-forwarded or rebased onto them before pushing; a conflicting rebase is aborted, the commits go to a new `autosync-conflict-<time>` branch and the user is told to merge it by hand, with Sync left on. Commit titles can use a template with `{time}`, `{files}` and `{branch}`.
- **Clean Animation Keys**: Preview lists what Clean would remove.
- **Import Presets**: Filters choose whether tags and `_word` name endings make file types of their own, or only extensions count. While files from outside Unity are dragged over a preset folder, the preset each will get is shown, and the scroll wheel picks another when there is a choice.
- Project restructure: files and classes carry their tool's prefix; shared code is in `Components/`, windows in `UI/`, and VRChat tools in `VRChat/<tool>/`. The menus are split into `RiryToolsMenuBar` and `RiryToolsRightClickMenu`.
- Every tool logs under its own name, and each problem is logged once, with what it concerns.

### Fixed

- Ctrl+Z undoes each action in one step, and nothing else.
- Tools no longer overwrite or lose data they should keep.
- Overlapping and cut-off window layouts, long text crowding the UI, and the Main Menu's tab height changing while resizing.
- The Menu Tools' radial preview no longer blinks or animates, and stays put while a row is dragged.
- Compile errors from an internal GUIUtility member and a missing using, and from a PrefabUtility method Unity 2022.3 doesn't have.
- Menu Tools: menu items with a `/` in their name could not be moved, renamed or given an icon.
- GUID Tools: saving a scene or prefab no longer stops for references to missing scene objects (such as a VRCFury action whose renderer was deleted). A broken reference whose GUID Unity no longer knows is found in the object's own saved data (its prefab too, and in Prefab Mode the saved prefab), so the warning names the asset and the reference can be ignored.


----

## 0.1.0

First release of RiryTools (`com.riry.rirytools`), editor-only tools for Unity 2022.3 LTS:

- **AutoSync**: commits every scene and prefab save to the checked-out branch and pushes it, sets up the repository and Git LFS, and blocks saving a scene or prefab that a script stopped from loading.
- **Blendshape Sync**: copies blendshape weights from a master renderer to child renderers.
- **Clean Animation Keys**: removes blank shapekey curves and static bone curves from up to 64 animations, with a whitelist and keep rules.
- **Constraint Train** (VRChat Avatars SDK 3.7.0 or newer): drives a bone chain onto physics chains with VRC Parent Constraints and a Motion Time clip.
- **GUID Tools**: regenerates asset GUIDs while keeping references, and repairs missing GUID references.
- **Import Presets**: per-folder import presets, animation extraction (with an Extract Animation window that can clean keys and extract a model automatically) and Better FBX export.
- **Stop Auto Game**: keeps focus off the Game view when Play Mode starts.
