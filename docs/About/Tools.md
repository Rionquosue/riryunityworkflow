# Tool Documentation Structure

This file lists each tool with a brief description of what it does, based on the menu structure.

## Tools
## Avatar Migration Assistant

Avatar Migration Assistant: copies components and settings from an old avatar (source) to a new one (target). Objects are matched between the two avatars, with Manual matching for anything left unmatched; the run then copies the chosen component types, repoints references to the target's objects, and corrects rotation and scale. Components the target already has with every value the same are found by a dry run first and not copied. Dry run does the same run and reports it, then undoes it all. Retarget animations duplicates the target's controllers and the clips they use into a migrated folder, rewrites the clips' paths for the new avatar through the object match, and points the target at the duplicates. The source and the original files are never changed, and a copy run is one undo step. Without the VRChat SDK the VRChat parts are left out.

Where to find it:

- **Menu bar:** Tools > RiryTools > General Tools > PopUp Tools > Avatar Migration Assistant
- **Right-click (Hierarchy):** RiryTools > General Tools > PopUp Tools > Avatar Migration Assistant (the selected avatar as Source)
- **Main Menu:** General Tools > PopUp Tools (Avatar Migration Assistant)

## Blendshape Sync

Blendshape Sync: copies the blendshape weights of a master mesh to child meshes that have blendshapes of the same name (case-sensitive or not, plus manual source-to-destination links). Each job is a master and its children with a name (by default the master and its child count); jobs sync automatically or on Sync Now, keep running after their window closes, are saved per scene, and can set every weight back to its original value. Only renderer weights change; meshes and animation clips are never changed.

Where to find it:

- **Menu bar:** Tools > RiryTools > General Tools > Blendshape Sync
- **Right-click (Hierarchy):** RiryTools > General Tools > Blendshape Sync (a new job with the selected Skinned Mesh Renderer as master)
- **Main Menu:** General Tools > Blendshape Sync (Add Job, job list)

## Constraint Tools

Constraint Tools: one window with a tab per subtool, all built on VRChat constraints:
- Train: sets up VRC Parent Constraints on a bone chain and builds a Motion Time clip that moves the chain onto physics chains as a staggered train. Every bone starts at rest, at one Start position, or at its own (Start position None, All or Per bone); the real chain's end bone is where the train stops, so each bone stops one physics-chain bone further along, then blends from one physics chain to the next. Physics chains can be generated. The constraints are set up switched off with every source at 0 and the bones left at rest; the clip switches them on.
- Bezier: rigs a bone chain to one cubic Bezier curve (two anchors, two handles) so moving the handles bends the chain, with optional twist and stretch.
- Insertable prop: generates a draw, drop and reinsert system for a prop and its socket (a dagger and sheath, for example): grabbed by a PhysBone, slides back in when released near the socket, otherwise drops. Needs VRChat SDK 3.10.6 or newer.
- Dual axis detector / Three axis detector: VRC contacts that read how far Source moves left/right and up/down across a flat plane fixed to Relative to. Build adds TiltDetector_<source> under Relative to (at Source's rest position, axes from Relative to (Local) or the world (World), the plane facing X, Y or Z) with Proximity receivers Offset away and twice that in radius, and TiltSender_<source> under Source with the sender, sharing one collision tag. Dual axis lays out two receivers in an L (`Tilt/Right`, `Tilt/Up`); Three axis three in a triangle 120° apart (`Tilt/Top`, `Tilt/BottomLeft`, `Tilt/BottomRight`). Nothing existing is changed; on a prefab instance both are added objects, so it stays packed. One undo step.

Where to find it:

- **Menu bar:** Tools > RiryTools > General Tools > Constraint Tools (Train, Bezier, Insertable prop, Dual axis detector, Three axis detector)
- **Main Menu:** General Tools > Constraint Tools (Train, Bezier, Insertable prop, Dual axis detector, Three axis detector)
- **Right-click (Hierarchy):** RiryTools > General Tools > Constraint Tools > Train
- **Right-click (Hierarchy):** RiryTools > General Tools > Constraint Tools > Bezier
- **Right-click (Hierarchy):** RiryTools > General Tools > Constraint Tools > Insertable prop
- **Right-click (Hierarchy):** RiryTools > General Tools > Constraint Tools > Dual axis detector
- **Right-click (Hierarchy):** RiryTools > General Tools > Constraint Tools > Three axis detector

## PhysBone and Contact Overview

PhysBone and Contact Overview (General Tools): lists every VRC PhysBone, PhysBone Collider and Contact on an avatar with the VRChat SDK's own counts for PC and Quest against their performance ranks, and removes empty and duplicate entries from PhysBones' collider lists as one undo step.

Where to find it:

- **Menu bar:** Tools > RiryTools > General Tools > PhysBone and Contact Overview
- **Right-click (Hierarchy):** RiryTools > General Tools > PhysBone and Contact Overview (the selected object's avatar)
- **Main Menu:** General Tools > PhysBone and Contact Overview

## FTEmulator

FTEmulator: a face tracking emulator for Play Mode, paired with Gesture Manager (VRChat Avatars SDK 3.7.0 or newer; native face tracking needs 3.10.6). Input is VRCFaceTracking over OSC (FTEmulator listens on 127.0.0.1 and advertises the avatar through an OSCQuery service, so no VRChat client runs) or values typed by hand. A hardware profile (Base Quest Pro, Quest Pro with TongueOut, Babble lower face, the Vive configurations, or unrestricted) limits the input to the channels that device has and keeps channels it shares coupled. Output goes to the avatar Gesture Manager runs: native face tracking (Blendshapes Sets, Parameter Behaviors, set weight state behaviors) or the FT/v2 parameters of Adjerry and Pawlygon 1.x setups, detected from the avatar. The debug window's Face Tracking Parameters and Gesture parameters tabs list each parameter by name with its Remap target and On, Pause, Manual or Off and its value as 0-100, usable while a recording plays; Hardware controls lets each device channel be paused, typed or switched off; Mappings and Diagnostics show what is blocked, unmapped or only partly previewed. Recordings are made by the companion's Recorder, not in Unity; the Playback tab plays one (`.mkv` or `.ftrec.jsonl`, anywhere on the PC) back through the receiver at its recorded times. The avatar is picked by itself until another is chosen: the one Gesture Manager runs, else the one it would load (its Favourite Avatar, else its first valid avatar), else the scene's only active avatar; Start loads it into a Gesture Manager that runs no avatar yet. Tools > RiryTools > FTEmulator, and the Main Menu's FTEmulator tab.

FBT emulation, a foldout in FTEmulator's Playback tab, plays the full-body track the companion's Recorder attaches to the same `.mkv` (the headset, controllers and trackers SteamVR reported) onto the avatar with the recording: each device is bound to a bone by a Bind at the T pose (the user's T pose in the recording against the avatar's own), bindings are stored per avatar apart from the recording and its animation, poses are interpolated linearly between recorded samples, and Final IK's VRIK poses the avatar when Final IK is installed, RiryTools' own solver otherwise (the Final IK Stub has no solver). Each device shows in the Scene view as a small octahedron with a colour per pole, the - pole darker than the +.

Gesture playback, the Playback tab's other foldout, plays the recording's parameters that are not face tracking (gestures, toggles, the avatar's own, VRChat's), split from face tracking in Unity, onto the avatar. Remap target connects every recorded parameter, face tracking included, to an avatar parameter: by the same name, else by name matching and fuzzy search over the parameters Menu Tools finds (Expression Parameters, VRCFury and Modular Avatar parameters, controller parameters under their built names), or as the user picks in a searchable dropdown; stored per avatar and recording.

Snapshots, FTEmulator's second sub-tab, keeps the face tracking values FTEmulator drives as a named quick-pose in Documents/RiryTools/FTEmulator/Snapshots, for any project. It has a scrub slider and the playback options (greyed out until a recording is loaded), New Snapshot, Clear (stops the snapshot and playback; the avatar goes back to its default values), and Apply, Rename and Delete for each snapshot.

The VRCFaceTracking companion (a module, a Recorder app that records every avatar parameter VRChat sends over OSC and can start with SteamVR, and an app that turns videos into face tracking and visemes) is described in [Tools/FTEmulatorCompanion.md](Tools/FTEmulatorCompanion.md).

Where to find it:

- **Menu bar:** Tools > RiryTools > FTEmulator
- **Main Menu:** FTEmulator tab

## GUID Tools

GUID Tools: regenerates GUIDs for selected assets and folders' contents while keeping every reference to them intact (folder GUIDs never change), and repairs missing GUID references, using a permanent ledger of replaced GUIDs kept in ProjectSettings and its Git history. Check for Broken References lists the missing references of the open scenes and the files they use, with the object and field holding each one (click to select it); the scan stops at animator controllers and shaders, which are only opened from the Project window's Repair Missing GUID References. Empty slots, prefab bookkeeping, unused controller sub-assets, prefab overrides Unity never applies and references nothing reads are not listed. A broken texture slot its material's shader doesn't use is a redundancy, with a Material Cleaner button on its row; an entry with 5 or more places rolls them up. A reference can be ignored, and Prefab Cleaner removes unused prefab overrides; Call material cleaner opens Material Cleaner. Prefab Cleaner is also in the Project window's right-click menu and the Main Menu's PopUp Tools, where it asks for a target (Scene, Project or Prefab). After a repair, Controller Cleaner is offered on the controllers it touched. It also offers Check for Broken References when an opened scene or prefab points at missing assets, and saving such a scene or prefab asks first; references to missing scene objects don't count.

Where to find it:

- **Menu bar:** Tools > RiryTools > General Tools > PopUp Tools (GUID Regenerator, GUID Repair, GUID Broken Reference Checker, Prefab Cleaner)
- **Menu bar:** Tools > RiryTools > Debug Tools > Delete GUID Reference Cache
- **Main Menu:** General Tools > PopUp Tools (GUID Regenerator, GUID Repair, GUID Broken Reference Checker, Prefab Cleaner)
- **Main Menu:** Debug Tools tab (Delete GUID Reference Cache)
- **Right-click (Project window):** RiryTools > General Tools > PopUp Tools > GUID Regenerator
- **Right-click (Project window):** RiryTools > General Tools > PopUp Tools > GUID Repair
- **Right-click (Project window):** RiryTools > General Tools > PopUp Tools > Prefab Cleaner
- **Prompt:** When an opened scene or prefab points at missing assets

## Menu Tools

Menu Tools: traces expression menu controls to their sources (avatar descriptor, VRCFury; Modular Avatar is not read for now). The Parameter budget tab compares synced parameter cost with and without VRCFury's Parameter Compressor. The Menu manager tab warns about controls sharing a name in one submenu and icons over the 256 px the SDK uploads (Apply menu_icon sets their max size with the menu_icon import preset), and previews the assembled radial menu in Edit Mode with Gesture Manager's radial, and plans moves, Change order (slots page by page, with a destructive variant that reorders the menu assets themselves), new menus, new controls, icons, renames and deletes, plus Move to <NULL> (a VRCFury Move Menu Item to a blank path). Apply makes them through the system owning each control, as one undo step: menu assets are edited in place, and VRCFury paths inside a moved or renamed submenu follow it. The radial's state can be replayed when Gesture Manager starts Play Mode. The Find Unused Params tab lists Expression Parameters no menu control or animator uses and animator parameters nothing reads, drives or declares, and removes them (one at a time or all, one undo step); type mismatches between an Expression Parameter and its animator parameter are listed only.

Where to find it:

- **Menu bar:** Tools > RiryTools > Menu Tools
- **Right-click (Hierarchy):** RiryTools > Menu Tools (the selected avatar as target)
- **Main Menu:** Menu Tools tab (Parameter budget, Menu manager, Find Unused Params)

## AutoSync

AutoSync: while on, every scene or prefab save is committed to the checked-out Git branch, titled with the time of the save (or an editable template using {time}, {files} and {branch}), and pushed to the chosen remote. When the remote has new commits, the branch is fast-forwarded or rebased onto them first; a conflicting rebase is aborted and the commits are moved to a new autosync-conflict branch, pushed there, and the user is told to merge it by hand, with Sync left on. Only the saved files and their .meta files are committed. Configuration sets the branch, remote, .gitignore and .gitattributes. Off until turned on, per user and per project.

Where to find it:

- **Menu bar:** Tools > RiryTools > General Tools > AutoSync > Sync / Configuration
- **Menu bar:** Git > Sync / Configuration
- **Main Menu:** General Tools > AutoSync (Sync, Configuration)

## Clean Animation Keys

Clean Animation Keys: removes blank blendshape curves and static bone transform curves from animations that key every bone and shapekey. Built-in options and a name whitelist decide what is kept, and Preview lists what Clean would remove.

Where to find it:

- **Menu bar:** Tools > RiryTools > Animator Tools > Clean Animation Keys
- **Main Menu:** Animator Tools tab (Clean Animation Keys)
- **Right-click (Project window):** RiryTools > Animator Tools > Clean Animation Keys
- **Animation window:** Clean Keys

## Animation Path Repair

Animation Path Repair (Animator Tools): finds animation binding paths that reach no object on the avatar, in the clips of its descriptor layers, VRCFury Full Controllers and Modular Avatar Merge Animators (each read the way that tool reads paths) or in clips chosen in the Project window, suggests objects whose name is the same or contains the old name, and moves the bindings to the chosen one as one undo step.

Where to find it:

- **Menu bar:** Tools > RiryTools > Animator Tools > Animation Path Repair
- **Right-click (Hierarchy):** RiryTools > Animator Tools > Animation Path Repair (the selected object's avatar)
- **Right-click (Project window):** RiryTools > Animator Tools > Animation Path Repair (the selected clips and the clips in selected folders)
- **Main Menu:** Animator Tools tab (Animation Path Repair)

## Controller Cleaner

Controller Cleaner (Animator Tools): scans one animator controller, the controllers the open scenes use, or every controller in the project for sub-assets no layer of that controller reaches (states, state machines, transitions, blend trees and behaviours), and removes them on Clean. It asks first; each Clean is one undo step and is logged.

Where to find it:

- **Menu bar:** Tools > RiryTools > Animator Tools > Controller Cleaner
- **Right-click (Hierarchy):** RiryTools > Animator Tools > Controller Cleaner (the controller of the selected Animator, or of the nearest one above)
- **Main Menu:** Animator Tools tab (Controller Cleaner)
- **GUID Tools:** Offered after Apply in the broken-reference window

## Find and Replace

Find and Replace (Animator Tools): finds strings in animator state behaviours (case-insensitive) across an avatar's controllers (playable layers, VRCFury Full Controllers, Modular Avatar Merge Animators) or one animator controller, and replaces them as one undo step: the whole string, only the searched text (Partial), or regular expression matches (Regex). Play Audio paths can be repathed to a scene object and Parameter Driver names mapped to a controller parameter. Changes can be applied to the main prefab or a child prefab; updating the scene with the child prefab is a further undo step. Each result selects its state and opens its layer in the Animator window.

Where to find it:

- **Menu bar:** Tools > RiryTools > Animator Tools > Find and Replace
- **Main Menu:** Animator Tools tab (Find and Replace)
- **Right-click (Hierarchy):** RiryTools > Animator Tools > Find and Replace
- **Right-click (Project window):** RiryTools > Animator Tools > Find and Replace

## Import Presets

Import Presets: assigns import presets to folders by file type (images, models, and so on, or name tags and endings like "_normal"), applied to files imported for the first time in that folder; reimports never change settings. While files from outside Unity are dragged over such a folder, the preset each will get is shown, and the scroll wheel picks another when there is a choice. Filters choose whether tags and "_word" endings make file types of their own, or only extensions count. Also saves presets from an asset's importer and keeps a shared preset library.

Where to find it:

- **Menu bar:** Tools > RiryTools > General Tools > Import Presets > Set Folder Import Presets / Save Import Preset / Open Import Preset Library
- **Main Menu:** General Tools > Import Presets (Set Folder Import Presets, Save Import Preset, Open Import Preset Library)
- **Right-click (Project window):** RiryTools > General Tools > Import Presets > Set Folder Import Presets
- **Right-click (Project window):** RiryTools > General Tools > Import Presets > Save Import Preset

## Material Cleaner

Material Cleaner: scans one material, the materials the open scenes use, or every material in the project for texture slots, floats and colors its current shader doesn't have, and removes them, with the textures they reference, on Clean. A material whose shader is missing is skipped. Also in the Project window's right-click menu (with the selected material) and the Broken References window. Each Clean is one undo step and is logged. After scanning the one material in the Material field, **Clean broken overrides** appears at the bottom when its texture slots reference textures that can't be loaded (deleted, or their import failed), and sets those textures to None.

Where to find it:

- **Menu bar:** Tools > RiryTools > General Tools > PopUp Tools (Material Cleaner)
- **Main Menu:** General Tools > PopUp Tools (Material Cleaner)
- **Right-click (Project window):** RiryTools > General Tools > PopUp Tools > Material Cleaner (the selected material fills the Material field)
- **Broken References window:** Call material cleaner

## Attach To

Attach To (Hierarchy right-click): moves the selected objects to the global position of one of an avatar's bones, then asks whether to move them in the hierarchy; Yes reparents them to the bone, keeping their position, rotation and scale. A prefab instance is only unpacked after a warning. One undo step.

Where to find it:

- **Right-click (Hierarchy):** RiryTools > Attach To

## Invert Global Position

Invert Global Position (Hierarchy right-click): moves the selected objects to the other side of their avatar, mirrored across the avatar root's left/right axis, with their rotation mirrored to match, so a pen in the right hand ends up in the same place relative to the left hand (in a symmetric pose). On a humanoid avatar it then asks whether to move each one under the bone on the other side; prefabs are only unpacked after a warning. One undo step; with several objects, use the GameObject menu in the menu bar, since the right-click runs once per object.

Where to find it:

- **Right-click (Hierarchy):** RiryTools > Invert Global Position

## Find scripts that reference this

Find scripts that reference this (Hierarchy right-click): a popup listing the components in the selected object's avatar whose fields point at it or one of its components (constraints, joints and so on), each a link that selects that component's object. Other scene objects and animation paths are not searched. Nothing is changed.

Where to find it:

- **Right-click (Hierarchy):** RiryTools > Find scripts that reference this

## Find Unused Assets

Find Unused Assets (Project right-click on a folder): lists the files in the folder, recursively, that no saved asset references by GUID (uses by path or in the Project Settings aren't seen), plus clips of the folder's controllers that only sit in states nothing transitions to. Move all moves them under a folder in Assets (default `Assets/unused/`); Delete all moves them to the system trash. Unreached states holding those clips are removed from their controllers first.

Where to find it:

- **Right-click (Project):** RiryTools > Find Unused Assets
- **Menu bar:** Assets > RiryTools > Find Unused Assets

## Refresh Scripts

Refresh Scripts: closes the open RiryTools windows, imports changed files, reloads all scripts, then reopens those windows at their old positions with fresh state, so UI changes show without restarting Unity. Unsaved work in them is lost.

Where to find it:

- **Menu bar:** Tools > RiryTools > Debug Tools > Refresh Scripts
- **Main Menu:** Debug Tools tab (Refresh Scripts)

## Stop Auto Game

Stop Auto Game: when Play Mode starts, focuses the front windows again instead of the Game view, and, if the layout had no Game view, closes every Game view when Play Mode ends.

Where to find it:

- **Menu bar:** Tools > RiryTools > Debug Tools > Stop Auto Game (toggle)
- **Main Menu:** Debug Tools tab (Stop Auto Game (toggle))

## Script Load Guard

Script Load Guard: detects a scene or prefab that loaded with none or fewer than half of the objects in its file, names the scripts that logged errors during the load, if it can, blocks saving it so the file is not overwritten, and holds the editor in a window until it is resolved. Can be turned off.

Where to find it:

- **Menu bar:** Tools > RiryTools > Debug Tools > Script Load Guard (toggle)
- **Main Menu:** Debug Tools tab (Script Load Guard (toggle))

## IconCap

IconCap: captures square PNG icons from the Scene View, runs them through an effect stack and saves them to an export folder. Captures can be saved as jobs and remade later.

Where to find it:

- **Menu bar:** Tools > RiryTools > General Tools > PopUp Tools > IconCap
- **Main Menu:** General Tools > PopUp Tools (IconCap)

## Find Null References

Find Null References: reads the Console's NullReferenceException entries, shows the project or package file and line each was thrown at, and lists empty or missing references on the scene components whose type is an argument in the error's stack trace. If that gives nothing, it scans all open scenes for missing references, null fields and missing scripts. Runs once and shows the results in a popup.

Where to find it:

- **Menu bar:** Tools > RiryTools > Debug Tools > Find Null References
- **Main Menu:** Debug Tools tab (Find Null References)

## Pipeline Manager Detach and Re-attach

Pipeline Manager Detach: saves the avatar ID of every VRChat Pipeline Manager in the open scenes to `UserSettings/RiryTools/PipelineManager/<scene GUID>.json` (this user only), then clears them, so a scene with many avatar variants, once saved, can be shared or released without IDs that point at your uploads (prefabs keep theirs). One Ctrl+Z. Pipeline Manager Re-attach checks each saved ID with VRChat (logged in through the SDK): IDs whose avatar exists and belongs to your account are put back, as one Ctrl+Z; the rest are listed with the reason, to change by hand. Every ID stays saved; a later Detach replaces it only for an object that has an ID again.

Where to find it:

- **Menu bar:** Tools > RiryTools > Debug Tools > Pipeline Manager Detach / Pipeline Manager Re-attach
- **Main Menu:** Debug Tools tab (Pipeline Manager Detach, Pipeline Manager Re-attach)

## Extract Animations

Extract Animations (Animator Tools): copies a model's animation clips into an Animations folder (or a chosen destination) as plain bone-curve clips, importing the model as Generic for the copy, optionally cleaning them with Clean Animation Keys. Can run automatically when the model is first imported into a folder with import presets or a folder preset is applied to it.

Where to find it:

- **Menu bar:** Tools > RiryTools > Animator Tools > Extract Animations
- **Main Menu:** Animator Tools tab (Extract Animations)
- **Right-click (Project window):** RiryTools > Animator Tools > Extract Animations

## Menu Mockup

Menu Mockup: lays out an example editor window from blocks (every component is a block, blocks nest and lay out like flexbox) using a Components palette. Mockups are saved as .yml files in Documents/RiryTools/Mockups; nothing is compiled.

Where to find it:

- **Menu bar:** Tools > RiryTools > Debug Tools > Menu Mockup

## Animator Presets

Animator Presets: a separate package (`com.riry.animatortemplates`) of animator templates. YGDR templates (layers and blend trees) appear in YGDR Animator Editor's layer **+** menu and **Import Template** list; MACS templates (blend trees) appear in a **Riry** submenu of the Animator window's blend tree right-click and are inserted with a window that names each parameter, remakes the AAP clips and adds missing parameters, as one undo step. Needs the VRChat SDK (Harmony) and the tool each extends.

Where to find it:

- **Animator window (YGDR):** Layer **+** menu (Riry layer templates)
- **Animator window (YGDR):** Blend tree **Import Template** list (Riry blend tree templates)
- **Right Click (Animator blend tree node, MACS):** **Riry** submenu beneath **New** (Riry blend tree templates)

## Stop all tool scripts

Stop all tool scripts (Debug Tools): an emergency switch that keeps every RiryTools script from running. While on, load hooks, importers and save processors do nothing, windows show only a notice and menu entries are greyed out, except this toggle, the Main Menu and Documentation. It stays on for this user and project until turned off; it takes effect when scripts reload, which toggling asks for.

Where to find it:

- **Menu bar:** Tools > RiryTools > Debug Tools > Stop all tool scripts (toggle)
- **Main Menu:** Debug Tools tab (Stop all tool scripts (toggle))
