# Function tests

A function test runs one feature of a tool in the Unity Editor the way a user does, with real mouse clicks and key presses, then checks the result. There are 275 tests, grouped by tool. `usertests.md` lists what still needs a person to look at it.

The scripts are not in this repository. This page describes how they work and what each one checks.

## How a test works

Two parts run together:

- **Driver** (Python, outside Unity): moves the mouse, clicks and types with `xdotool`, reads Unity's own menus and dialogs through the desktop's accessibility service, and prints the results.
- **Helper** (one editor script, copied into the test project for the run): tells the driver where each control is drawn, builds the test objects and reads values back. It never presses a tool's buttons or calls a tool's functions in place of a click.

Each test does the same four things:

1. Build what it needs: a new scene with a small avatar, and test assets, all in one temporary folder.
2. Use the tool: open it from its menu, fill in its fields, click its buttons and answer its dialogs.
3. Check the result in the scene, in the asset and, where saving matters, in the file on disk.
4. Where the tool supports Undo, press Ctrl+Z and check that everything is back.

Rules every test follows:

- Click or type only when a Unity window is under the pointer and active.
- Where a tool asks first, test the answer that changes nothing (Cancel, No, Abort) as well as the one that goes ahead.
- Compare exact values, not only that something changed.
- Errors in the Console during a test are printed next to its result.
- Take screenshots of Unity's windows only, never of the whole desktop.
- Never log in anywhere or upload anything. AutoSync is tested in a project of its own, with Git repositories on the same computer.

## Running them

Used with Unity 2022.3.22f1 on Linux (X11), in a demo project that has RiryTools, the VRChat Avatars SDK, VRCFury and Gesture Manager.

1. Close Unity and back up the project's `Assets`, `Packages`, `ProjectSettings` and `UserSettings`, the editor preferences and `Documents/RiryTools`.
2. Copy the helper into `Assets`, open the project and wait until it has compiled. Unlock the desktop: nothing can be clicked on a locked screen.
3. Set the editor's Interaction Mode to No Throttling, so windows answer at once.
4. Run the test files one after another. Don't use the mouse or keyboard during a run. A name filter runs only the tests that match.
5. For AutoSync, close the editor and open the AutoSync test project instead. Only one editor can run at a time.
6. Read the results: `PASS`, `FAIL` with what was found and expected, `ERROR` when the script itself broke, or `SKIP` with the reason. A failed test also saves a screenshot.
7. Close Unity normally, remove the helper and the temporary folder, put the backed-up files back and compare the project with the backup.

## When a test fails

1. Find out whether the tool or the test is wrong. Repeat the steps by hand, or look at the screenshot.
2. If the test is wrong, correct it and run it again.
3. If the tool is wrong, report it with a suggested fix. After the fix, run only the failed tests again, with the steps they depend on as setup.
4. When a tool's behaviour changes on purpose, change the test's expectation and its line on this page in the same go.

Things that look like failures but aren't:

- An open dialog stops Unity, and the helper with it. Answer the dialog before reading a window.
- Unity on Linux counts a triple-click as 1, 2, 2.
- Redo is Ctrl+Shift+Z on Linux.

## Results on 30 December 2026

Six tests failed: one each for Controller Cleaner, Prefab Cleaner, IconCap and Avatar Migration Assistant, and two for Menu Tools. They were fixed in `d0ddbdc` and passed when run again. Prefab Cleaner then got a new question in `4f492f7`; its test was changed to match and passed. The other tests were not run again after those two commits.

Not covered:

- **Pipeline Manager Re-attach with a login:** skipped, since it needs a VRChat account.
- **Main Menu's Documentation link:** only checked to be there, since it opens the browser.
- **Avatar Migration Assistant's SDK missing notice:** skipped, since it only shows in a project without the VRChat SDK.
- **CONTINUE ANYWAY in the broken reference save warning:** kept out of the normal run, since Unity crashed when it was tried.

## The tests

The name under each heading is the script that holds the tests.

### Blendshape Sync

`t01_blendshape`

1. Open from Hierarchy right-click with the selected mesh as master
2. Assign a child mesh
3. Job name
4. Sync Now copies same-name weights, ignoring case
5. Ctrl+Z undoes a sync, Ctrl+Y redoes it
6. Case-sensitive matches exact names only
7. Manual link maps a differently named blendshape
8. Set All to Original puts the weights back
9. Run automatically follows the master
10. Remove a child row
11. Main Menu job list: listed, Auto, Sync Now, Edit
12. Main Menu: Set All to Original
13. Main Menu: Remove asks, then removes the job
14. Main Menu: Add Job

### Attach To

`t02_hierarchy_tools`

1. Open from Hierarchy right-click: finds the avatar and lists its bones
2. Click a bone, No: moves to the bone, hierarchy unchanged
3. Ctrl+Z puts it back in one step
4. Click a bone, Yes: moves it under the bone, position kept; one Ctrl+Z
5. Add bone, then Remove it from the list
6. Prefab part: Unpack prefabs? Skip leaves it, Unpack moves it

### Invert Global Position

`t02_hierarchy_tools`

1. Mirrors across the avatar; No keeps the parent
2. Ctrl+Z puts it back in one step
3. Yes moves it under the bone on the other side
4. Object not under a side bone: mirrored without a question
5. Avatar root is refused with a message

### Find scripts that reference this

`t02_hierarchy_tools`

1. Lists the component that references the object
2. Clicking a result selects its object
3. Search again follows a change

### Animation Path Repair

`t03_path_repair`

1. Open from Hierarchy right-click: scans the avatar, finds the broken path and suggests Hat
2. Leave as is: nothing to repair
3. Or pick: choose the object yourself
4. Repair moves the path and saves the clip
5. Ctrl+Z restores the path, on disk too; redo repairs again
6. Scan finds a new broken path
7. Open from Project right-click with a clip, Use selection, Clear
8. Open from the Main Menu tab

### Controller Cleaner

`t04_cleaners`

1. Open from Hierarchy right-click with the avatar controller
2. Scan one controller
3. Clean asks; Cancel changes nothing
4. Clean removes only the leftovers
5. Ctrl+Z restores them, redo removes them
6. Scan scene controllers, Clean all
7. Scan all controllers in project
8. Open from the Main Menu tab

### Material Cleaner

`t04_cleaners`

1. Open from Project right-click with the material filled in
2. Scan one material: 3 unused entries and the broken texture
3. Clean broken overrides clears the lost texture, keeps the slot; Ctrl+Z
4. Clean removes the unused entries and saves
5. Ctrl+Z restores the entries
6. Scan scene materials, Clean all
7. Scan all materials in project

### Clean Animation Keys

`t05_animator_tools`

1. Open from Project right-click with the clip listed
2. Preview lists the blank shapekey and the static bone
3. The four Keep rules decide what else goes
4. Whitelist by typing a name; x takes it off
5. Whitelist window: tick a key, APPLY
6. Clean asks; Cancel keeps, Clean removes only blank and static curves, saved
7. Ctrl+Z restores the clip, on disk too
8. Clean Keys button in the Animation window

### Extract Animations

`t05_animator_tools`

1. Open from Project right-click with the model filled in
2. Extract writes bone-curve clips and keeps the import settings
3. An edited clip is asked about: Cancel and Keep leave it, Replace renews it
4. Destination: type a folder
5. Browse picks a folder
6. Automatically clean keys: Configure opens the cleaner for the model, the copies are cleaned
7. Save animation extract settings and Automatically extract animations are kept for the model

### Find and Replace

`t06_find_replace`

1. Open from Hierarchy right-click with the avatar as source
2. Search finds driver and Play Audio strings; empty search and bad pattern are refused
3. Clicking a result selects its state
4. Whole string replaces the whole string, saves; Ctrl+Z
5. Partial replaces only the searched text
6. Regex with a group
7. Repath to scene object
8. Map to parameter for a Parameter Driver
9. Apply to child prefab copies the controller and swaps the scene to the variant
10. Open from Project right-click on a controller

### Prefab Cleaner

`t07_guid_tools`

1. Removes an override of a property that no longer exists: Cancel, Clean, Ctrl+Z
2. Asks about overrides of an object that no longer exists: No keeps them, Yes removes them, Ctrl+Z
3. Prefab and Project targets
4. Open from Project right-click: runs on the selection

### GUID Regenerator

`t07_guid_tools`

1. Popup from the Main Menu: Add, Remove, filled from the selection
2. Cancel changes nothing
3. Regenerate: new GUID, the prefab still uses the material

### Delete GUID Reference Cache

`t07_guid_tools`

1. Cancel keeps the cache, Delete Cache deletes it, then says there is none

### GUID Repair

`t08_guid_repair`

1. Popup from the Main Menu lists the missing GUID and where it is used
2. Ignore moves it to Ignored, Unignore brings it back
3. Pick the asset under Other, Apply: Cancel keeps, Apply rewrites the reference
4. Rescan finds nothing more

### GUID Broken Reference Checker

`t08_guid_repair`

1. From the Main Menu: finds the reference in a prefab the open scene uses
2. Prefab Cleaner and Call material cleaner buttons
3. Closing asks: Keep Open, Close
4. Opening a scene with missing assets offers the check; Not Now
5. Saving it is guarded: ABORT keeps the file (CONTINUE ANYWAY: t99)

### GUID Repair: restore from Git

`t08_guid_repair`

1. A deleted asset is offered from Git history and restored with its GUID

### Constraint Tools: Train

`t09_constraints`

1. Open from Hierarchy right-click with the first bone; pick End
2. Generate one chain, then Generate all missing chains
3. Physics chains slider and Add endpoints
4. Start position: None, Per bone, All
5. Set up constraints: one per moving bone, switched off; Ctrl+Z
6. Build animation writes a clip that animates the bones
7. Build again asks before replacing the clip

### Constraint Tools: Bezier

`t09_constraints`

1. Open from Hierarchy right-click; pick End; Generate rig
2. Moving a handle bends the chain
3. Options: Mode, Constrain, Spacing, Twist; generate again
4. Remove rig: Cancel, Remove, Ctrl+Z

### Constraint Tools: Insertable prop

`t09_constraints`

1. Open from Hierarchy right-click on the socket; pick the prop; Generate
2. Select a handle; Update pair
3. Remove: Cancel, Remove and delete clips
4. Android platform; New controller; New parameters

### Constraint Tools: Dual axis detector, Three axis detector (the same test for each)

`t09_constraints`

1. Open on Source, pick Relative to, change the options, Build; Ctrl+Z

### Constraint Tools: Main Menu

`t09_constraints`

1. Every tab opens in the Main Menu

### Import Presets

`t10_import_presets`

1. Save Import Preset from Project right-click into a new configuration
2. Saving the same name again asks: Cancel, Replace
3. Set Folder Import Presets from right-click: Abort, then Apply reimports the files there
4. A new file in the folder gets the preset; a reimport keeps hand-made settings
5. Folder window from the menu: type a folder, choose None, switching asks, Apply
6. Filters: tags and _word endings make types of their own
7. Tags: add, remove, Restore default tags
8. Main Menu tab: Set Folder, Save, Open Import Preset Library

### PhysBone and Contact Overview

`t11_overview_menu`

1. Open from Hierarchy right-click: counts for PC and Quest, one of each listed
2. Select selects the object
3. Remove empty and duplicate collider entries; Ctrl+Z
4. Rescan follows a change; Use selection

### Menu Tools

`t11_overview_menu`

1. Open from Hierarchy right-click: Parameter budget counts the synced bits
2. Menu manager lists the menu
3. Radial: clicking a toggle writes its parameter; entry state; submenu and Back
4. Move to…: plan, Discard plan
5. Move to… and Apply; Ctrl+Z
6. Radial right-click: Rename Menu Entry; Apply; Ctrl+Z
7. Rename by triple-click in the list
8. Delete key plans a deletion; Apply; Ctrl+Z
9. Add menu
10. Radial right-click: Add New Control, Change order
11. Radial right-click: Add Submenu, Assign Menu Icon, Delete Menu Entry
12. Destructive Move…: greyed out for a menu asset entry, moves a VRCFury toggle; Ctrl+Z
13. Find Unused Params: Remove one, Remove all unused; Ctrl+Z
14. Main Menu tab shows the three tools

### Find Unused Assets

`t12_debug_tools`

1. Right-click a folder: lists only the unused files
2. Clicking an entry selects the file
3. Move to outside Assets is refused
4. Move all: Cancel changes nothing
5. Move all: files keep their subfolder, the unreached state goes; Ctrl+Z brings the state back
6. Unsaved scene: asks to save first; Cancel stops
7. The list changed since: shows the new one, changes nothing
8. Delete all: Cancel, then moves the files to the trash
9. Cancel closes the popup

### Find Null References

`t12_debug_tools`

1. No console errors: scans the scene for missing references and scripts
2. Clicking a result selects its object
3. Run again reads a NullReferenceException with its file and line
4. The location link opens the file in the script editor
5. Copy copies the list as text
6. Open from the menu bar

### Pipeline Manager Detach and Re-attach

`t12_debug_tools`

1. Detach clears the ID and saves it; Ctrl+Z puts it back
2. Re-attach without a login says so and changes nothing
3. Re-attach with a login: checks and puts IDs back
4. Detach with nothing attached says so

### Script Load Guard

`t12_debug_tools`

1. A scene that loads too few objects: window, numbers and script named; Reload From Disk comes back until it loads whole
2. Open Empty Scene
3. The File Loaded Correctly: Cancel keeps the block, Allow Saving lifts it
4. Saving a blocked scene leaves its file as it was
5. Prefab: Close Prefab Mode
6. Turned off: nothing stops the load; on again from the Main Menu

### Refresh Scripts

`t12_debug_tools`

1. Reloads the scripts and reopens the open tool window at its place
2. From the Main Menu

### Stop Auto Game

`t12_debug_tools`

1. On: the Scene view is in front again after Play starts
2. Off: the Game view stays in front
3. No Game view before: closed again when Play ends
4. Toggle in the Main Menu

### Stop all tool scripts

`t12_debug_tools`

1. On: scripts reload, menus are greyed out, windows show a notice
2. Off: tools work again

### Main Menu

`t12_debug_tools`

1. Every tab and sub-tab opens without an error
2. Documentation link

### Avatar Migration Assistant

`t13_migration`

1. Hierarchy right-click on a child fills in the avatar as Source; needs a target
2. The same avatar as target is refused
3. Unmatched object: Manual matching opens; Cancel changes nothing
4. Manual matching: a path that is not on the target blocks Continue
5. Pre-flight: Abort changes nothing
6. Dry run: report, target left as it was
7. Copy: components arrive with their values and point at the target
8. Constraint arrives (upgraded or not) with its source on the target
9. Copy again adds no duplicates; Ctrl+Z takes the copy back
10. A type turned off is not copied; an ignored object neither
11. Common and All lists
12. Manual matching on: lists every object
13. Browse sets the migrated folder
14. Retarget animations: copies with new paths, target points at them, originals unchanged
15. Open from the menu bar and the Main Menu
16. SDK missing notice

### IconCap

`t14_iconcap`

1. Open from the Main Menu; Capture takes a picture of the avatar
2. Save as PNG: the picture shows the avatar on a transparent background
3. Size field: the next capture has that size
4. Save again overwrites the last file with the newest capture
5. Background: Opaque with a colour, back to Transparent
6. Effects: add Colour overlay, Padding and Hue shift; the picture changes; turn off; remove
7. Capture still works after a Ctrl+Z in IconCap
8. Every effect in the menu can be added
9. Camera: field of view, far clip, roll and Reset
10. Lighting and alpha cutout options
11. Capture only selected objects; Isolated item and Clear
12. Restore camera brings the view of the last capture back
13. Presets: save, change, choose it again
14. Jobs: Save job, a taken name is refused, Add to job
15. Jobs: Run asks; Cancel; Run remakes the icons and keeps the old ones
16. Current job: Export and Remove a capture
17. Icon Generator: New, source, prefix, Regenerate
18. Open from the menu bar; an unsaved session asks before closing

### Menu Mockup

`t15_menu_mockup`

1. Open from the menu bar: Edit and Components side by side, ratio shown
2. Every component is added at the bottom by a click
3. Drag a component onto a spot between two blocks; into a Block; Ctrl+Z
4. Drag a block: a gap opens after half a second, then it drops there; Ctrl+Z
5. Drag a block into a Block nests it
6. Side handles: right and bottom, left and top resize; one Ctrl+Z each; Auto size
7. Double-click edits the texts live; Ctrl+Z
8. Double-click a Separator: says it has no text
9. Right-click: Direction, Justify, Align, Grow, Padding change the layout
10. Right-click: Delete removes a block and what is inside; Ctrl+Z
11. Tabs: a click shows a tab, a drop goes on it, right-click > Tab moves it, Delete counts; Ctrl+Z
12. Save Mockup asks for a name; Cancel, a bad name, then saves
13. Save Mockup again updates the same file; a new mockup of that name asks to replace
14. Load brings the blocks and the window size back; Cancel loads nothing
15. Load of a file that is not a mockup
16. New empties the mockup; Ctrl+Z brings it back
17. Closing Edit with unsaved work

### FTEmulator

`t16_ftemulator`

1. Open from the menu bar and as the Main Menu tab
2. Avatar found by itself and chosen by hand; Driver finds Gesture Manager; Start is greyed out in Edit Mode
3. Hardware limits, Behavior and Avatar backend popups; View allowed channels
4. OSC tab: Receive port and Discovery
5. Start in Play Mode; OSC values reach the avatar
6. Rescan; backend summary and Evidence
7. Freeze output keeps the written value; off follows again
8. Active listening off keeps the last value and closes the port; on again
9. Restart connection with a new port and Discovery on
10. Copy diagnostics (OSC tab)
11. Hardware limits block channels while running
12. Debug window, Face Tracking Parameters: search, On / Pause / Manual / Off, typed value, Reset overrides
13. Debug window, Hardware controls: filter, Manual value moves the avatar
14. Debug window, Mappings: a bad formula is refused, Override mapping works, Reset to detected
15. Debug window, Diagnostics: Copy diagnostics
16. Manual tab: Write manual values to the avatar, off and on
17. Playback: Browse, Check validity; a broken file is reported
18. Play, Pause, Stop, Speed
19. Loop starts again at the end; without it playback stops there
20. Gesture playback: Play gesture track writes the gesture; Gesture parameters rows
21. Remap target: search popup sends JawX to another parameter; Not played; Automatic
22. Animation plays with the recording
23. FBT emulation: Read body track, bones, Bind, Start moves the hand, Stop
24. Snapshots: Scrub, New Snapshot, Apply, Clear
25. Snapshots: Rename (OK), Delete asks first
26. Stop ends the session and puts the values back; the port closes
27. Autoplay starts FTEmulator and the recording with Play Mode
28. Leaving Play Mode ends the session

### Script Load Guard - Quit

`t17_quit`

1. Quit Unity Without Saving closes Unity and leaves the file as it was

### AutoSync

`t18_autosync`

1. Turning Sync on from the menu creates the repository, .gitignore and .gitattributes
2. Sync off and on: Git menu and the Main Menu tab
3. Configuration opens from the Tools menu and the Git menu
4. First save commits only the scene; without a remote nothing is pushed
5. A bad remote address is refused
6. Add Remote adds origin
7. Scene save: one commit with only the scene, pushed; a staged file stays staged
8. Prefab save: one commit with only the prefab, pushed
9. Commit title: {files} {branch}, and empty goes back to {time}
10. Branch: Cancel keeps the branch, Don't Save switches, saves go to the new branch
11. Save the project's files as templates; the same name asks Cancel / Replace
12. Apply a template: Keep Current, then Replace with a backup
13. Open Template Folder opens it in the file manager
14. Two remotes: the chosen one gets the push
15. Remove selected remote: Cancel, then Remove
16. Change Remote and Apply both save a new address
17. New commits on the remote are taken in first, then the save is pushed
18. A conflict moves the saves to a new branch, pushes it and says so
19. Detached HEAD: commits without pushing and warns
20. Large file over HTTP: the push is held; Fix Now, show the file, Add to ignore, OK
21. Large files: the ! button, Close, and Do Not Show Again
22. Sync off: a save makes no commit
