# Bugcheck procedures

## Before every prep to push into a mainline release perform the following bugchecks:

    Ctrl-Z bugs (Z)

    1. All actions applied in one user button press or confirmation should be undone in a single CTRL-Z press.
    2. Actions should not grab or overwrite any other action's CTRL-Z, if it is impossible for that action to not break the CTRL-Z history, do not perform that action without a warning popup.
    3. Anything such as files that cannot be undone should be listed in the log to provide users the ability to remove them if desired.

    UI Bugs (U)

    1. Rects that collide or UI elements that draw over eachother. Example being an input field that draws over a control field below it.
    2. Fixed width boxes that will not re-order correctly when the user resizes a window. 
    3. Long text or handles that crowd neighbours
    4. Code comments that have made its way into the UI such as "No X is applied until Y process is done", they cause clutter and do not clarify to the user.
    5. Overlays against IMGUI, such as a radial overlapping an emulated menu. Give IMGUI elements such as the radial menu a fixed size box and do not draw into it.

    Destructive Bugs (D)
    1. Anything that can overwrite or delete something that is not part of the purposeful action of the tool.
    2. Edits to a shared asset that another avatar, prefab, or closed scene uses.
    3. Edits to a prefab or asset that Modular Avatar or VRCFury use.
    4. Wrong keys, such as identifying an avatar by name instead of GUID.
    5. Data loss on apply, anything irreversible.
    6. A planned position that means different things to the planner and the applier (an insert index before removal versus a final position).

    Shared code (S)
    1. The same block exists in two places.
    2. A feature type uses a UI type or a UI call.
    3. A tool calls another tool's type for generic work.

    Docs drift (R)
    1. A path, file name or folder in docs or comments that no longer exists.
    2. A ui-languagespec line number that no longer points at the text.
    3. A rule in one instruction file that contradicts another.

    Log issues (L)
    1. Any action that does not generate a log
    2. Any error that does not generate a log that can be traced back to the exact script that errored.
    3. Excessive log entries from a single action, such as turning on blendshape sync generating a log entry every time it executes a sync.
    

## Perform the following resolution standards:

    (Z)
        For Z bugs, either combine the scripts actions into a single call or edit the data layers once it has been complete so that a single press can undo the whole action taken instead of one action requiring 4 CTRL-Z presses to fully undo.

    (U)
        For U bugs, adhere to standard flexbox and tab based UI design conventions. Give every UI element a little bit of buffer, use collapsing boxes where applicable, and ensure the UI will have all elements available to the user. If a tool requires fixed width and the Main menu cannot accommodate, it is recommended to move that tool into a popup and categorize it appropriately per menustructure.md

    (D)
        Any destructive bugs should be fixed. Prefabs should never be unpacked, a vrcfury prefab should not be directly edited but a new child prefab made from that prefab where our edits are applied, or apply edits as scene overrides instead. If a destructive edit is inevitable due to the nature of a tool, before the script executes a warning should be issued. If GIT is enabled, check that a previous version of that file is cached and notify the user they can use GIT to roll back to that version but CTRL-Z will not function as they expect.

    (S)
        Extract to `Components/` (or a UI component under `UI/Components/`), keeping each caller's own checks and messages. Check `docs/classes_and_components.md` first for an existing one.

    (R)
        Fix in the same commit. `docs/instructions/tools/` rebuilds the filestructure tree and the class glossary, and brings ui-languagespec line numbers up to date.

    (L)
        Any tool executing should generate a single log entry for the script execution, and completion with a summary of what was changed. If an error can be generated without creating a log entry treat that as a critical bug and immediately rectify so that it can be traced back. Any tool should only generate execution and completion, repeating job scripts such as git sync and blendshape sync should only generate once they are turned on or when an exception has occurred. This avoids the log being overcrowded with non contextual information.

## If none of the above can be applied

Append to the end of this file below the break line with what the bug is, and recommended fixes.


---

1. (U1, U2, U3) Overlapping rects, fixed-width boxes that don't reflow, and crowded long text can only be seen by resizing each window in Unity; reading the code finds none for certain. Recommended fix: open each Main Menu tab and popup at its minimum size and at the Main Menu's narrowest docked width, and list what overlaps.

2. (Z1) `UI/Debug/MenuMockupEditWindow.cs`: Ctrl+Z doesn't undo a resize. It usually takes back the previous action instead (after adding a component and resizing it, the component disappears), and Ctrl+Y never brings the new size back. Recommended fix: record before each change in `Resize`, not only when the handle is pressed, and collapse the undo group when the handle is released.

3. (U) `UI/Debug/MenuMockupEditWindow.cs`: each dragged block leaves a half-transparent copy where it was dropped, also after New, until Edit is closed. The copies are not saved. Recommended fix: remove `dragged` from the overlay in `EndDrag`.

4. (D1) `Debug/MenuMockupFile.cs`: Load accepts any `.yml` as an empty mockup, and Save Mockup then overwrites that file without asking. Recommended fix: throw in `MenuMockupFile.Load` when the file has no `root:` key; Load already reports exceptions.

5. (D) `UI/Debug/MenuMockupEditWindow.cs`: closing Edit with unsaved work asks nothing, and the work is gone. Recommended fix: set `hasUnsavedChanges` on each change and implement `SaveChanges`.

6. (U) `UI/Debug/MenuMockupEditWindow.cs`: the Tab key moves the keyboard into a preview, where typed text shows but isn't part of the mockup. Recommended fix: also set `focusable = false` in `IgnorePointer`.

7. (U) `UI/Debug/MenuMockupPreview.cs`: double-clicking a Tabs block's tabs doesn't open Edit Text; only a few pixels above and below them do. Recommended fix: let double-clicks through in the tab's pointer handler, or add Edit Text to the right-click menu.

8. (U1, U3) `UI/Debug/MenuMockupEditWindow.cs`: with many blocks, Edit squashes them to 12 px and the rest falls outside the window with no way to scroll. A block shorter than its control spills over the next one. Recommended fix: put the canvas in a ScrollView and set `flexShrink` to 0 on blocks.

9. (U1) `UI/Debug/MenuMockupEditWindow.cs`: blocks inside a Scroll View or Foldout are drawn below the control, not in it. Recommended fix: add them to the control's own content container, as Tabs does with its content area.

10. (U) `UI/Debug/MenuMockupEditWindow.cs`: a resize sometimes stops short of where the mouse was released (10 of 168 drags). Recommended fix: call `Resize` with the release position in `OnPointerUp`.

11. (U3) Menu Mockup, small: previews turn `\n` into a line break and read rich text tags; Edit Text joins pasted lines into one and cuts off "(comma separated)"; Return doesn't confirm Save Mockup's name; an unknown block type in a file becomes a Block without a message. Recommended fix: turn off rich text and escape parsing on preview labels, use text areas and wider labels in Edit Text, confirm on Return, and log unknown types.

12. (D) `BlendshapeSyncJobs.cs`, `BlendshapeSyncJob.cs`: entering and leaving Play Mode ends every job of the scene, and saving or closing the scene then deletes them from the job file. Nothing is logged. Recommended fix: skip Save, Close and Load while playing or changing mode, load the jobs on `EnteredEditMode`, and don't turn Auto off in `OnPlayModeChanged`.

13. (D) `BlendshapeSyncJobs.cs`: Save drops saved jobs that nobody removed: a second job with the same master, and a job whose missing master came back while the scene was open. Recommended fix: keep track of the entries that were not loaded, always write them back, and load them once their master is found.

14. (D) `BlendshapeSyncJob.cs`: a child in another open scene is lost when that scene closes and the job is saved. Recommended fix: keep the child's last known id, or refuse children from another scene.

15. (Z1, D) `UI/RiryToolsRightClickMenu.cs`: Blendshape Sync with several objects selected makes that many jobs and popups, all with the active object as master. Recommended fix: act only on the first call per click.

16. (Z1) `BlendshapeSyncJob.Sync.cs`: dragging a master slider with Auto on often needs two Ctrl+Z. Recommended fix: let the first pass after the slider is released join the drag's undo group.

17. (Z1) `BlendshapeSyncJob.cs`: after a script reload, Ctrl+Z of an earlier automatic sync doesn't turn Auto off, so the next pass does it again. Recommended fix: serialize `ownGroups`.

18. (D) `BlendshapeSyncJob.cs`: the original weights are taken again when the scene reopens or Unity restarts, from weights that are already synced. Recommended fix: save them with the job.

19. (D, L2) `BlendshapeSyncJobs.cs`: an empty job file blocks saving that scene's jobs without a message. Recommended fix: treat an empty file as no file.

20. (U) `BlendshapeSyncJob.Checks.cs`: a child chosen before the master skips the check for a renderer in two jobs; both jobs then pause, and one stays paused after the other is removed. An old refusal also stays in the info box after a correct choice. Recommended fix: always check the child, refresh every job's plan when jobs change, and clear the message on success.

21. (D) `BlendshapeSyncJobs.cs`: a job whose master is missing can't be removed, and jobs stay as "No master yet" after Prefab Mode closes. Recommended fix: list missing jobs with Remove, and end Prefab Mode's jobs on `prefabStageClosing`.

22. (U, L2) `UI/BlendshapeSync/BlendshapeSyncJobList.cs`: Sync Now and Set All to Original do nothing and say nothing while syncing is paused. Recommended fix: show the pause notice and grey the buttons, as the popup does.

23. (D) `BlendshapeSyncJob.cs`: the Case-sensitive dialog's answer, and Auto turned off by Set All to Original in the list, are only saved with a later save. Recommended fix: call `SaveSoon` after each.

24. (U1, U2) `UI/BlendshapeSync/`: the popup scrolls sideways at 440 px once a Manual link is open, and the Main Menu list cuts off Remove at 362 px. The popup also says the originals are kept while the window is open, which is wrong. Recommended fix: allow the two link fields to shrink, let the buttons wrap, and correct the text.

25. (L3) `BlendshapeSyncJob.cs`: typing a manual link with Auto on logs a warning every half second; Auto turned off by Ctrl+Z isn't logged. Recommended fix: use delayed text fields, and log every change of Auto.

26. (D) `ImportPresets/ImportPresetFolderRules.cs`: after a script reload with Set Folder Import Presets or its popup open, Apply writes `/` for every type on None. The tool then takes its own file for hand-edited, and new files get no preset. Recommended fix: treat an empty configuration as None in `Entries`, `After` and `Marker.Set`; Unity turns a null text into an empty one on reload.

27. (D) `UI/ImportPresets/ImportPresetQuickWindow.cs`: with several folders selected, Apply without any change gives all of them the first folder's presets. Recommended fix: start with Apply to all off when the folders differ, or show "mixed" and leave those types alone.

28. (D) `ImportPresets/ImportPresetMarker.cs`: configurations named like `_Under_`, `'q'` or `A<!--B` can be saved and chosen, but read back differently, so new files get no preset. Recommended fix: don't trim `_`, `'`, `*` and quotes from values, refuse `<!--`, and refuse `* ? < > | "` on every system.

29. (D) `ImportPresets/ImportPresetFolderRules.cs`: a file with two endings (`Body_NormalGL.png`, `Body_normal_v2.png`) misses the preset of its tag, and `Body_normal.fbx` gets none. Recommended fix: in `Effective`, consider only tags and endings with a preset that fits the file's importer, then the plain type.

30. (D, L2) `ImportPresets/ImportPresetLibrary.cs`: a save to a folder that can't be written, or with a name too long, is reported as saved. With a broken `config.json` the file is written but "Could not save" is shown. Recommended fix: check the folder, name and `config.json` first, and that the file exists afterwards.

31. (D) `UI/ImportPresets/ImportPresetDragOverlay.cs`, `ImportPresets/ImportPresetDropChoices.cs`: a drag can use an old preset: after the folder's presets changed, or from a cancelled drag of a file with the same name within a minute. Recommended fix: clear the files and choices when a drag ends without a drop.

32. (U1, L) `UI/ImportPresets/ImportPresetDragOverlay.cs`: the drag box is drawn under the rows below it and can't be seen under the last visible row. Dragging over a folder without presets logs "Could not read". Recommended fix: draw it after all rows, above the folder when there is no room, and check that the file exists.

33. (U) Import Presets: the drag box never appears on Linux, and no window can write a rule that gives the scroll wheel a choice. Recommended fix: offer "any preset" of a configuration in the windows, or let the wheel go through every fitting preset.

34. (U) `UI/ImportPresets/ImportPresetFolderWindow.UI.cs`: the Filters switches don't update the list until something else changes. Recommended fix: call `Scan` after a change.

35. (D) `UI/ImportPresets/ImportPresetFolderWindow.cs`: closing the window or choosing another folder drops unapplied choices without asking. Recommended fix: set `hasUnsavedChanges`, and ask in `Load`.

36. (D, L2) `ImportPresets/ImportPresetPreferences.cs`: a damaged `preferences.yml` reads as no tags without a message, and the next change overwrites it. Recommended fix: warn, keep a copy and use the default tags.

37. (Z3, L1) `UI/ImportPresets/ImportPresetFolderWindow.UI.cs`: adding or removing a tag changes every project, isn't logged and can't be undone; Return doesn't add the typed tag. Recommended fix: log it, accept Return, and add Restore defaults.

38. (D) `ImportPresets/ImportPresetLibrary.cs`: a saved preset also holds what belongs to one asset (user data, AssetBundle name, a model's clip list, material remaps and avatar mapping). Recommended fix: exclude these properties when saving.

39. (L2) `ImportPresets/ImportPresetLibrary.cs`: a preset of the wrong type is logged without the file or folder, and only once a session. Recommended fix: name the file, and log once per import batch.

40. (U3) `UI/ImportPresets/`: long folder names in the popup and long type names in the window are cut off so that they can't be told apart. Recommended fix: shorten paths from the start, widen the labels and add tooltips.

41. (U) `UI/ImportPresets/ImportPresetFolderWindow.UI.cs`, `ImportPresetSaveWindow.UI.cs`: Close throws a NullReferenceException in the Main Menu. Recommended fix: leave Close out there.

42. (L1) `ImportPresets/ImportPresetPostprocessor.cs`: with Unity's Parallel Import on, applied presets aren't logged and the drag choice is ignored. Recommended fix: pass both through files, as pending extractions do.

43. (D) `UI/ImportPresets/ImportPresetSaveWindow.cs`: the chosen configuration is kept by number, so it can become another one when the library changes and scripts reload. Recommended fix: keep its name.

44. (R) `ImportPresets/ImportPresetMarker.cs`: the text in ImportPreset.md says files that already have import settings are never changed, but Apply changes them. `ImportPresetBetterFBX.cs` names a menu path that doesn't exist. Recommended fix: correct both, and accept the old text too, or every existing file counts as hand-edited.

45. (U) Import Presets, small: applying to 50 files freezes Unity for about 11 seconds without a progress bar; Apply acts on the previous folder while another is being typed; the Save sub-tab with nothing selected says "The selected asset is gone"; "Saved" stays after declining Replace; a write-protected ImportPreset.md throws a plain exception; the Stop all notice runs off the edge at 420 px. Recommended fix: a progress bar, and correct each message.

46. (D) `ConstraintTools/InsertableProp/InsertablePropRig.cs`: Update pair makes the drop collider several times too big, and on Android the prop then floats. Recommended fix: in `PropBounds`, use each renderer's local bounds instead of its world bounds.

47. (D) `Components/ConstraintToolSources.cs`, `ConstraintTools/ConstraintTrain/ConstraintTrainPlanner.cs`: Train writes clips that don't work for long chains, without a warning: Unity can't animate more than 16 sources on a constraint. Starts at about 16 bones with 1 physics chain and 12 with 5. Recommended fix: refuse with the longest length possible, or give each bone only the sources it uses.

48. (D) `UI/ConstraintTools/ConstraintTrainWindow.cs`, `ConstraintTools/ConstraintTrain/ConstraintTrainApply.cs`: Build animation after changing Start position or the chains, without setting up again, writes a wrong clip. Recommended fix: compare each bone's sources with the plan and ask to set up again.

49. (D) `ConstraintTools/ConstraintTrain/ConstraintTrainPrefabs.cs`: Save as Prefab Overrides also saves other added objects beside the start named `Rest_` or `Phys1_`. Recommended fix: save only the chains in the slots.

50. (D) `ConstraintTools/ConstraintTrain/ConstraintTrainPrefabs.cs`: Save to `<name>_ROOT.prefab` saves every change on the instance, not only the train. Recommended fix: list the other changes and ask first, or save only the train.

51. (D) `ConstraintTools/ConstraintTrain/ConstraintTrainApply.cs`: once a train is saved to the prefab, Set up constraints refuses to change it. Recommended fix: ask to replace, and replace the sources as an override.

52. (D) `ConstraintTools/ConstraintBezier/ConstraintBezierRig.cs`: with Keep length, bones flip 180° when Anchor End makes the curve much shorter or longer. Recommended fix: aim along the curve's direction.

53. (D) `ConstraintTools/ConstraintBezier/ConstraintBezierRig.cs`: Remove rig leaves empty constraints when a nearer End was chosen, and doesn't find the rig after it or the start bone is renamed; Generate then builds a second one. Recommended fix: find the rig through the constraints below the start.

54. (D) `ConstraintTools/ConstraintBezier/ConstraintBezierRig.cs`: Remove rig leaves the bones bent. Recommended fix: store the pose at Generate and put it back.

55. (D) `ConstraintTools/TiltDetector/TiltDetectorBuilder.cs`: Offset is multiplied by Relative to's scale (0.05 becomes 5 m at scale 100), and with an uneven scale the parameters don't rest at 0.5. Recommended fix: divide by the world scale, and warn when it is uneven.

56. (D) `ConstraintTools/InsertableProp/InsertablePropRig.cs`: Update pair after choosing another Socket leaves the old socket's objects and a second receiver on the same parameter. Recommended fix: look for the pair's objects in the whole avatar.

57. (D) `ConstraintTools/InsertableProp/InsertablePropRig.cs`: on a scaled avatar Entry is in the wrong place, so the prop passes through the socket. Recommended fix: include the prop's world scale.

58. (D) `ConstraintTools/InsertableProp/InsertablePropRig.cs`: renaming the avatar orphans the pair; the window can't remove it and Generate makes a second one. Recommended fix: find the pair by its objects, not the avatar's name.

59. (Z) `ConstraintTools/InsertableProp/InsertablePropAnimator.cs`: each Update or Remove leaves 5 unused blend trees in the controller file, and undoing Generate leaves 4 parameter drivers. Recommended fix: destroy them and register them with Undo.

60. (D) `UI/ConstraintTools/ConstraintTrainWindow.UI.cs`: choosing another Start in the field keeps the earlier chains' slots, and Set up accepts them. Recommended fix: clear them, as the Hierarchy entry does.

61. (L) `UI/ConstraintTools/ConstraintTrainWindow.cs`: Train's messages don't name the chains made or the clip's path. Recommended fix: name them.

62. (U, D) Constraint Tools, small: Insertable prop writes to a write-protected controller, and its Write Defaults choice ignores sub-state machines; its text says "Generate again" where the button is Update pair; the axis detectors don't warn about objects outside the avatar or a very large Offset; cancelling the clip's file panel leaves an empty Assets/RiryTools folder; `ConstraintToolWindow.OpenFromTools` is never called. Recommended fix: check the file attribute, count sub-state machines, use the button's name, add the warnings, make the folder after the choice, and delete the unused method.

63. (D, U) `VRChat/UI/AvatarComponents/PhysBoneOverviewWindow.cs`: the right-click popup takes over the Main Menu's own copy of the tool: the sub-tab switches avatar and is emptied when the popup closes, and closing the Main Menu breaks the popup. Recommended fix: open it as `MenuToolWindow` does, and put that in Components. The same happens in `AnimationPathRepairWindow` (seen live); from code only, in `ControllerCleanerWindow`, `ImportPresetFolderWindow`, `ImportPresetExtractAnimationWindow` and `AutoSyncGitConfigureWindow`.

64. (D) `VRChat/AvatarComponents/PhysBoneOverviewScan.cs`: a scan in Play Mode, also the one after any Ctrl+Z, overwrites the PhysBones' rest pose, so one with Reset When Disabled stays bent. Nothing is saved. Recommended fix: don't scan while playing, and say so in the window.

65. (R, D) `PhysBoneOverviewScan.cs`, `VRChat/UI/AvatarComponents/PhysBoneOverviewWindow.cs`: colliders and contacts are marked wrongly: an EditorOnly collider used by a counted PhysBone reads "not counted"; Local Only contacts and unused colliders aren't marked; colliders outside the avatar are counted but not listed. Recommended fix: count a collider when a counted PhysBone uses it, or when it is global and not EditorOnly, and a contact when it is neither EditorOnly nor Local Only; give the reason on the others.

66. (D) `VRChat/UI/AvatarComponents/PhysBoneOverviewWindow.cs`: the Avatar field takes any object and shows its part as the avatar's result, such as all Excellent for an armature; a prefab asset empties it without a message. Recommended fix: use `AvatarOf` on what is dropped, and say when there is no avatar.

67. (U) `VRChat/UI/AvatarComponents/PhysBoneOverviewWindow.cs`: the right-click entry or Use selection outside any avatar keeps the previous avatar's numbers without a message. Recommended fix: say so and clear them.

68. (U) `VRChat/UI/AvatarComponents/PhysBoneOverviewWindow.cs`: in the light theme Very Poor counts and flagged PhysBones aren't red. Recommended fix: a style with red text instead of a tint.

69. (U3) `VRChat/UI/AvatarComponents/PhysBoneOverviewWindow.cs`: the popup opens at 320 px, where the collision checks and the empty and duplicate counts are cut off. Recommended fix: a minimum of about 440 x 400, and the full text in the tooltip.

70. (U, L) `VRChat/UI/AvatarComponents/PhysBoneOverviewWindow.cs`, `PhysBoneOverviewApply.cs`: changes made elsewhere aren't noticed, so the remove button works from an old list and can log "Removed 0". Recommended fix: scan just before removing, and don't log a removal of 0.

71. (U) `VRChat/UI/AvatarComponents/PhysBoneOverviewWindow.cs`: every Ctrl+Z scans, also while another Main Menu tab is shown (up to 0.26 s on a very large avatar). Recommended fix: mark the list as old and scan when it is next drawn.

72. (D) `AutoSync/AutoSync.cs`: after Sync takes in the remote's commits, Unity still holds the old scene until the push has succeeded. Saving again before that, or after a refused push, silently undoes the remote's changes, and that is committed and pushed. Recommended fix: report the rebase before pushing, also when the push fails, and reload the open scenes it changed.

73. (D) `AutoSync/AutoSyncJob.cs`: saves are lost around a rebase. A save while it runs is overwritten by `rebase --abort`; a script reload while it runs leaves it unfinished, and a later pass's abort then drops the saves since from the branch (they stay in `git reflog`). Recommended fix: rebase outside the working folder (a temporary worktree or `git merge-tree`); at least refuse while `rebase-merge` or `rebase-apply` exists, and abort only a rebase this pass started.

74. (D, L2) `AutoSync/AutoSyncJob.cs`: putting other changed files back after a rebase can leave conflict markers in them and a stash behind, without a message; partly staged files come back fully staged. Recommended fix: as 73; else look for unmerged files and a left-over stash, and show a dialog.

75. (D) `AutoSync/AutoSyncJob.cs`, `UI/AutoSync/AutoSyncConflictNotice.cs`: the Sync Conflict dialog's advice doesn't work: the local branch keeps the commits, so merging says "Already up to date" and the next save there conflicts again. An open Configuration still shows the old branch. Recommended fix: point the local branch at the remote's commit after making the conflict branch, and reload Configuration.

76. (D, L2) `AutoSync/AutoSyncJob.cs`: any failed rebase counts as a conflict, also one stopped by the untracked `.gitignore` Sync itself wrote; when pushing the conflict branch fails there is no dialog. Recommended fix: check for unmerged files, otherwise show Git's reason; commit the two files when Sync creates them; put the push error in the outcome.

77. (D) `Components/GitRunner.cs`, `AutoSync/AutoSync.cs`: a server that doesn't answer stops all commits, and the time limit doesn't end the wait, since Git's helper process keeps the error pipe open. Reloads and branch switches then freeze Unity for 10 s. Recommended fix: stop the whole process tree without waiting for its pipes, and commit and push in separate workers.

78. (D) `AutoSync/AutoSync.cs`: a save whose commit fails (locked index, failing hook, no Git) is never tried again. Recommended fix: put it back in the queue, and create the job inside the error handling.

79. (D) `AutoSync/AutoSyncJob.cs`: a save during your own merge marks the conflicted scene as resolved; during your own rebase it takes the place of your commit. Recommended fix: wait while MERGE_HEAD, CHERRY_PICK_HEAD, `rebase-merge` or `rebase-apply` exists, and say so once.

80. (D, L3) `AutoSync/AutoSync.cs`, `UI/AutoSync/AutoSyncGitConfigureWindow.cs`: the detached HEAD warning, repeated on every save, says to check out a branch, but choosing one in Configuration leaves those commits on no branch. Recommended fix: ask before switching, offer to make a branch from them, and log it once.

81. (D) `AutoSync/AutoSync.cs`: saves made while a push runs are put in one commit, titled with the first one's time. Recommended fix: as 77.

82. (D) `AutoSync/AutoSyncJob.cs`: a moved, renamed or deleted scene stays in Git at its old path, so a moved one is there twice with one GUID. Recommended fix: also commit the removal, and new folders' `.meta` files.

83. (D) `Components/ProcessArguments.cs`: on Linux and macOS an apostrophe or backslash in an argument without spaces breaks the command, so `Assets/it's.unity` is never committed and nothing is logged. Recommended fix: quote anything beyond plain characters, and double backslashes there.

84. (D) `AutoSync/AutoSyncGitTemplates.cs`: without internet, Sync can't be turned on the first time. Recommended fix: include a Unity `.gitignore`, save the built-in files first, and only log a failed download.

85. (D) `UI/AutoSync/AutoSyncGitConfigureWindow.cs`: switching branches with unsaved changes in Prefab Mode asks only after the switch; Save then writes the old branch's prefab over the new one's and commits it. Recommended fix: leave Prefab Mode before `git switch`, and stop on Cancel.

86. (L) `UI/AutoSync/AutoSyncGitConfigureWindow.cs`, `AutoSync/AutoSync.cs`: a password in the remote's address is written to the Console and Editor.log. Recommended fix: remove `user:password@` wherever the address is shown, logged or stored.

87. (D) `UI/AutoSync/AutoSyncGitConfigureWindow.cs`: the chosen template is kept by number, so saving a new one changes which one Apply uses; replacing a hand-edited `.gitignore` keeps no copy. Recommended fix: keep the name, go back to "(keep current file)" after Apply, and save the old file as `.gitignore.bak`.

88. (U) `AutoSync/AutoSyncGitLfsQuery.cs`: the Git LFS line is wrong when `core.sshCommand` has options, the address holds a sign-in, a web page answers 200, or the remote is a local path; a hanging SSH never answers. Recommended fix: run the command through a shell, use the address's sign-in, check the content type, test for local paths first, and read both outputs in the background.

89. (D, U) `AutoSync/AutoSyncGitLargeFiles.cs`: two files of 60 MiB, or one of exactly 100 MiB, aren't held; a large file deleted again but still in an unpushed commit isn't found; removing files damages commit messages that aren't UTF-8 and drops empty commits; a file already pushed stays tracked without a message; the hold is logged on every save. Recommended fix: check the unpushed objects and their sum with `git cat-file --batch-check`, handle commits as bytes, say what stays tracked, offer Push Anyway, and log once.

90. (U, R) AutoSync, small: a repository owned by another user reads "not a Git repository"; a branch on two remotes can't be chosen; remotes can't be removed and "not a url" is accepted; a leading dash shows Git's help text; the warning says HTTPS for http too. Recommended fix: show Git's text, use `git switch --track <remote>/<name>`, add Remove and a check, put `--` before the address, and name the protocol used.

91. (Z, D) `AvatarMigrator/AvatarMigratorCopyRun.cs`: undo then redo breaks a copy: every repointed reference points at the old avatar again, and scale and rotation corrections are lost, since components are added and corrected in one undo group. Recommended fix: start a new undo group between copying and repointing, then collapse them.

92. (D) `AvatarMigrator/AvatarMigratorCopyRun.Prefabs.cs`: child prefabs inside the avatar's own prefab lose their changes (name, material, switched off) and get the avatar root's instead, without a report line: GetPropertyModifications returns the outermost prefab's. Recommended fix: take only the changes whose object belongs to the child prefab, and set the name after them.

93. (D) `AvatarMigrator/AvatarMigratorCopyRun.UpgradeConstraints.cs`: "Upgrade to VRCConstraints" fails for ordinary constraints: the SDK converter's false is taken as failure, but it returns true when there were issues. Recommended fix: go on after false, and report true as a warning.

94. (D) `AvatarMigrator/AvatarMigratorCopyRun.cs`: Copy works in Play Mode but ends in an exception after adding components, with no report and the undo steps not joined. Recommended fix: block Copy, Dry run and Retarget in Play Mode with a message.

95. (D) `AvatarMigrator/AvatarMigratorCopyRun.cs`, `AvatarMigratorCopyRun.Prefabs.cs`: with another armature scale or bone roll, created objects and child prefabs land in the wrong place and size (0.2 m becomes 20 m), and joint anchors aren't scaled. Recommended fix: place them by their pose relative to the avatar root, as CopyTransforms does, and scale joint anchors.

96. (D) `AvatarMigrator/AvatarMigratorCopyRun.CorrectScale.cs`: Parent constraint offsets are scaled although the constraint ignores the source's scale, for Unity and VRC. Recommended fix: leave the offsets as they are.

97. (D) `AvatarMigrator/AvatarMigratorCopyRun.CorrectRotation.cs`: bone roll is corrected wrongly for Rotation, Look At and Position constraints, and not at all for PhysBone colliders, contacts, box colliders and joint axes. Parent and Aim are right. Recommended fix: include the source's roll in the Rotation offset, and rotate positions and axes stored in bone space.

98. (D) `AvatarMigrator/AvatarMigratorMatchObjects.cs`: an object can be matched by position to one that belongs to another (Hat's collider lands on Glasses), without being listed. Recommended fix: skip targets already taken or with a namesake on the source, as the mesh match does.

99. (D) `AvatarMigrator/AvatarMigratorMatchObjects.cs`: two siblings with the same name both go to the first one. Recommended fix: pair same-named siblings in order.

100. (D) `AvatarMigrator/AvatarMigratorCopyRun.RepointReferences.cs`: copying again on Add duplicates PhysBones that list colliders, since they are compared before references to dropped colliders are redirected. Recommended fix: redirect first, and repeat until nothing is dropped.

101. (D) `AvatarMigrator/AvatarMigratorRetargetAnim.cs`: Retarget leaves old paths, unreported, in override clips of synced layers, avatar masks and the source path of VRC Animator Play Audio. Recommended fix: handle all three, or report them.

102. (D) `AvatarMigrator/AvatarMigratorCopyRun.cs`: Replace leaves the old AudioSource (or Rigidbody) beside the new one when another component needs it; Unity logs an error, the report says nothing. Recommended fix: remove dependent components first (RequiredBy exists), and report what stays.

103. (D) `AvatarMigrator/AvatarMigratorCopyRun.cs`: Lights and Unity constraints aren't copied on Add when the target has one, since OncePerObject doesn't know them. Recommended fix: treat them as one-per-object types.

104. (D) `AvatarMigrator/AvatarMigratorCopyRun.TypeRules.cs`: Avatar scale together with Viewpoint moves the viewpoint twice. Recommended fix: scale it only when Viewpoint isn't copied.

105. (D) `AvatarMigrator/AvatarMigratorMatchObjects.cs`: a renamed armature leaves the whole skeleton unmatched, humanoid bones too (typing its path once fills in the rest). Recommended fix: match humanoid bones first whatever the parent, then the same name under the matched parent, then position.

106. (U) `UI/AvatarMigrator/AvatarMigratorMatchWindow.cs`: "Matched by" says "None" for rows filled in automatically, a horizontal scroll bar always shows, and the heading isn't above its column; in the main window at 420 px two labels are cut off. Recommended fix: show the row's automatic method, subtract the scroll bar and spacing from the widths, and widen the labels.

107. (D) `AvatarMigrator/AvatarMigratorCopyRun.CorrectScale.cs`: a target whose root is scaled gets the old world size, so colliders are too small for the avatar. Recommended fix: compare scales without the avatar root, if that is the size wanted.

108. (D) `AvatarMigrator/AvatarMigratorPrefabScope.cs`, `AvatarMigratorCopyRun.Prefabs.cs`: the report says an added object in a prefab wasn't copied though it was; an object removed on the old avatar comes back without a word; prefabs the target already has are skipped with only a count. Recommended fix: correct the line, carry over removals, and list missing components.

109. (D, L) `AvatarMigrator/AvatarMigratorCopyTypes.cs`: a damaged `types.yml` gives an empty or short list without a message, and Copy then copies nothing. Recommended fix: log it and show it in the window.

110. (D, U) `AvatarMigrator/AvatarMigratorCopyRun.TypeRules.cs`, `AvatarMigratorCopyRun.RepointReferences.cs`: descriptor fields that aren't copied (face tracking, "use all tracking keys", viseme dampening, network IDs) aren't mentioned; references to ignored objects are reported as "has no match on the target". Recommended fix: copy the fields or name them, and say that the component wasn't copied.

111. (D) `AvatarMigrator/AvatarMigratorRetargetAnim.cs`: running Retarget again nests Migrated folders, and VRChat's `proxy_` clips are copied too. Recommended fix: leave proxy clips alone, and drop the migrated folder from the path.

112. (L, U) Avatar Migration, small: Dry run marks the scene as unsaved and its tooltip promises a list of what was copied; the report window leaves out "Unpacked prefabs placed"; the last result stays after other avatars are chosen. Recommended fix: mark the scene only after a real run, use the About page's wording, add the line, and clear the result.

113. (U) `UI/RiryToolsMenuBar.cs`: on Linux the menu shows the "&" meant for menu keys ("Avatar Migratio&n Assistant", "Ic&onCap"). Recommended fix: add it on Windows only.

114. (D, L) `Utilities/AttachTo.cs` (Attach To, Invert Global Position): an object inside a prefab variant is never moved in the hierarchy, but the prefab loses its link to the variant; the log says both "not moved under it" and "moved it under it". Unpack stops because the root is the same object after one level. Recommended fix: stop only when the root's source prefab (`GetCorrespondingObjectFromSource`) didn't change either.

115. (D) `UI/Utilities/AttachToWindow.cs`, `Utilities/AttachToAvatarTracker.cs`: in Prefab Mode an object can be moved out of the prefab under a scene avatar's bone, and Auto Save writes the prefab without it. Recommended fix: only use an avatar from the same stage as the objects, and refuse others.

116. (Z) `Utilities/AttachTo.cs`: Ctrl+Z doesn't bring a UI object back to its x and y after a snap, since RecordObject misses the anchored position. Recommended fix: `Undo.RegisterCompleteObjectUndo` for a RectTransform.

117. (D, L) `UI/Components/PrefabReparentPrompt.cs`: an object already under the bone still unpacks its prefab, and the log says it was moved. Recommended fix: leave such objects out of the question and the unpack.

118. (D) `Utilities/AttachToBones.cs`: name matching takes the object nearest the root, so a mesh named "Head", a clothing armature or a copy "Hand_L.001" can win over the bone; without an Avatar on the root, a humanoid pet or outfit inside the avatar supplies all bones. Recommended fix: find the hips first and take only bones below them, prefer names without a number, skip objects with a renderer, and use a child's Animator only when the root has no armature.

119. (D) `Utilities/AttachToBones.cs`: "Left leg" and "Left knee" (MMD and Cats names) both count as the lower leg, so Left Lower Leg points at the thigh and Left Upper Leg is missing. Recommended fix: when a knee, calf, shin or lower leg lies below a "leg", the "leg" is the upper leg.

120. (U) `Utilities/AttachToAvatarTracker.cs`: a selected outfit with its own humanoid Animator replaces the target avatar with itself. Recommended fix: when the last avatar is one of the selected objects, use the one before it.

121. (D, L) `Utilities/AttachTo.cs`: objects held by an active constraint jump back, while the log says "Snapped"; with an active, unlocked Unity constraint the object stays at the bone after Ctrl+Z. Recommended fix: warn in the dialog and in the log, naming the objects.

122. (U) `UI/Utilities/AttachToWindow.cs`: "No bones found under …" is wrong when the avatar or its hips are selected; a prefab asset dropped into Target avatar is ignored without a message. Recommended fix: say that the avatar itself is selected, and show a hint for the asset.

123. (D) `UI/Components/PrefabReparentPrompt.cs`: Unpack inside a variant opened in Prefab Mode turns the variant into a normal prefab, saved by Auto Save, without the dialog saying so. Recommended fix: say that the prefab file loses its base.

124. (L, U) `UI/Utilities/AttachToPrompts.cs`: after "Skip these" the log leaves out the skipped objects ("Snapped  to Head and moved them under it."); the question spreads the names over lines inside its sentence and calls one object "their". Recommended fix: keep the full list for "Snapped", name what was moved and skipped, and list the names below the question.

125. (D) `UI/IconCap/IconCapWindow.cs`, `IconCap/IconCapData.cs`: after a script reload an exported icon isn't the one captured: the image is gone, so the scene as it is now is rendered, without a message. Recommended fix: keep the image in a Temp file or serialized bytes.

126. (D) `IconCap/IconGenerator.cs`: a duplicated Icon Generator overwrites, renames or moves the original's icons, without reporting a problem. Recommended fix: accept an Output only if its import mark names this generator.

127. (Z) `UI/IconCap/IconCapEffectStackGUI.cs`: + Add effect can't be undone in a capture's stack; Ctrl+Z undoes the action before it. Recommended fix: record the window in the menu's callback.

128. (D) `IconCap/IconCapRenderer.cs`: glass, transparent textures, particles, shadow-only objects and LODs come out black or solid, and a UI canvas in front is drawn over the icon. Recommended fix: draw on black and on white and work out alpha from the difference; turn canvases off.

129. (D) `IconCap/Shaders/IconCapEffects.shader`: effect colours come out too light in Linear projects, since `_Tint` and `_Colour` aren't declared as Color properties; Invert, Contrast, Brightness and Posterize work on linear values. Recommended fix: declare both, and do those four in sRGB.

130. (D) `IconCap/IconCapFiles.cs`, `UI/IconCap/IconCapWindow.cs`: Run with another scene open replaces the icons with that scene's objects and logs success. Recommended fix: save the renderers' ids also when Capture only selected is off, and report missing ones.

131. (D) `UI/IconCap/IconCapWindow.cs`, `IconCap/IconCapRenderer.cs`: deleting the isolated item captures the whole avatar instead, without a message, and Clear is grey. Recommended fix: treat a missing item as a problem.

132. (L) `UI/IconCap/IconCapWindow.UI.cs`: Add to job throws every time (GUILayout error and NullReferenceException), though the job is written. Recommended fix: `delayCall`, as the other buttons do.

133. (D, Z) `UI/IconCap/IconCapEffectStackGUI.cs`, `IconCapWindow.UI.cs`, `IconCap/IconCapData.cs`: a missing material or HDRI is forgotten just by showing it, with an undo step of its own; a material inside another file loads that file's main one. Recommended fix: write the GUID only on change, and keep the local file id.

134. (D) `UI/IconCap/IconCapWindow.cs`, `IconCap/IconCapFiles.cs`: work is lost without asking: closing the window drops captures and settings, Save job over a damaged `.iconcap.json` deletes the old jobs, and a Run that fails halfway leaves some icons replaced and unlogged. Recommended fix: `hasUnsavedChanges`; refuse when the file can't be read; write temporary files first, roll back and log.

135. (D) `UI/IconCap/IconCapWindow.cs`, `IconCap/IconCapRenderer.cs`: memory is never given back: 128 MB per 4096 capture until Unity restarts, a hidden camera per reload, three RenderTextures per failed render. Recommended fix: destroy images and camera, and release textures in `finally`.

136. (D) `IconCap/IconCapFiles.cs`: Run gives icons the wrong texture when an effect cycles several. Recommended fix: save the index in the entry.

137. (U, L) `UI/IconCap/IconCapWindow.cs`: Save job stays grey when the export folder ends in "/"; a cancelled Save as PNG still creates the folder; a read-only folder or very long name gives only a raw exception; cancelling "Replace it?" isn't logged. Recommended fix: remove the slash in `FullPath`, create the folder on writing, and log each.

138. (D) `IconCap/IconCapFiles.cs`: on Linux names Windows can't use are written, and one starting with "." is ignored by Unity; a 4096 icon imports at 2048 with Alpha Is Transparency off. Recommended fix: a fixed list of forbidden characters, and set both import settings.

139. (U) `UI/IconCap/IconCapWindow.cs`: Restore camera is wrong in 2D mode or after the field of view changed. Recommended fix: turn 2D off and restore the saved field of view.

140. (U) IconCap, small: a job name wider than the window scrolls it sideways; thick outlines on thin lines show spikes; Sharpen draws a light rim; non-square textures are stretched. Recommended fix: shorten the name with a tooltip, sample more directions, sharpen premultiplied colour, and fit the texture.

141. (U) `UI/IconCap/IconCapWindow.cs`: the preview renders about four times a second while nothing changes, also when scrolled out of view; generator results stay old after a source is updated outside Unity, and a deleted source leaves the list as the window draws. Recommended fix: render only on change, and add `imageContentsHash` to the key.

142. (L, U) IconCap, missing messages: Regenerate logs no count or undo note; a damaged preset stays chosen though not applied; a capture in a never-saved scene can't be found after a reload; Through generator shows effects that Capture doesn't save. Recommended fix: log or show each.

143. (D) `Components/MaterialShaderProperties.cs` (Material Cleaner, Broken References): with a shader file Unity can't parse, Clean empties the whole material: such a shader has an empty name and no properties, so every entry counts as unused. Recommended fix: ShaderOf returns null also when the name is empty, or when the shader has errors and no properties.

144. (D) `Components/MaterialShaderProperties.cs`: a material variant is judged by the old copy of its parent's shader until it is drawn, so Clean can remove an override in use. Recommended fix: go up `material.parent` to the root and use its shader.

145. (D) `Utilities/MaterialCleaner.cs`: Clean broken overrides removes references to textures that exist but failed to import. Recommended fix: call a slot broken only when its GUID has no file; show the others as "failed to import".

146. (D) `UI/Components/AssetCleanupResults.cs`: Clean all after a project scan changes every material on one click, without asking or saying that settings kept for other shaders are lost. Recommended fix: ask first, and say it in a tooltip on Clean and Clean all; the text comes from the window, since Controller Cleaner shares the button.

147. (L) `UI/Utilities/MaterialCleanerWindow.cs`, `UI/Components/RiryToolGUI.cs`: a cancelled scan looks complete ("40 material(s) in the project" of 355). Recommended fix: ProgressEach returns false when cancelled; show and log "cancelled: 40 of 355".

148. (U) `UI/Utilities/MaterialCleanerWindow.cs`, `Utilities/MaterialCleaner.cs`: the list is out of date after Ctrl+Z, and the broken texture warning after Clean. Recommended fix: scan the listed materials again on undo and redo, and each cleaned one after Clean.

149. (U) `UI/Components/AssetCleanupResults.cs`: a skipped material reads "Clean", next to a button of that name. Recommended fix: show "shader missing" and "nothing unused".

150. (R) `Components/ReferencedAssets.cs`: Scan scene materials misses the skybox, materials in animation clips and a prefab open in Prefab Mode. Recommended fix: add each scene's skybox, the prefab stage's objects and the clips' dependencies.

151. (D) `Utilities/MaterialCleaner.cs`: unused integer properties (m_Ints) are never found; further materials inside a `.mat` or `.asset` file are left out of the project scan, and the scene scan shows them with the main material's path. Recommended fix: add m_Ints, list all materials of a file, and add the name when it isn't the main asset.

152. (D, L) `UI/Utilities/MaterialCleanerWindow.cs`: when the shader was changed after the scan, Clean removes something else than the list shows, or logs "Removed 0". Recommended fix: scan again before cleaning and show the new list if it differs; don't log materials with 0 removed.

153. (L) `UI/Utilities/MaterialCleanerWindow.cs`: one failing material stops Clean all, and the error doesn't name it. Recommended fix: put the try inside the loop, and log the path.

154. (D) `Utilities/MaterialCleaner.cs`: a change made to the file outside Unity after the scan is overwritten when it wasn't imported yet. Recommended fix: import the file before reading a material that isn't dirty.

155. (U) `UI/Utilities/MaterialCleanerWindow.cs`, `UI/Components/AssetCleanupResults.cs`: below 300 px the scan buttons are cut off; at 320 px materials with the same name can't be told apart; with 355 rows a repaint takes 75 ms. Recommended fix: a minimum width of 320, the full path on the tooltip's first line, and draw only the rows in view.

156. (U) `UI/RiryToolsRightClickMenu.cs`, `UI/Utilities/MaterialCleanerWindow.cs`: right-click with several materials takes only one and keeps the old scan's rows, with their Clean buttons; the entry is active without a material. Recommended fix: scan the selected materials when opened this way, and grey the entry when none is selected.

157. (D) `GuidTools/GuidToolReferenceRepair.cs`: redirecting an instance's missing prefab or model source loses all its overrides (name, position, materials), and the window says nothing is broken: only `m_SourcePrefab` is rewritten, not the overrides' own `target` lines. Recommended fix: keep those lines out of the list, but in Apply replace every place of a redirected GUID in the file.

158. (D) `GuidTools/GuidToolBrokenReferenceSaveGuard.cs`: ABORT when the save comes from a scene change or from quitting loses the edits, because Unity goes on without saving. Recommended fix: in those two cases save anyway and warn in the Console, or say on the button that the changes will be lost.

159. (D) `GuidTools/GuidToolRegenerate.cs`: Regenerate loses the references in file types it doesn't know (`.scenetemplate`, `.brush`, `.tss`, `.mesh`) and reports success; the checker has the same gap. Recommended fix: also read every file that starts with `%YAML`, and add `.tss`.

160. (D) `GuidTools/GuidToolRegenerate.Scan.cs`, `GuidTools/GuidToolBytes.cs`: GUIDs in upper case, which Unity accepts, are not found, so Regenerate loses those references; a GUID inside a longer hex text is rewritten; UTF-16 text files are skipped without a word. Recommended fix: compare without regard to case, require a non-hex character on both sides, and log skipped files.

161. (D) `UI/GuidTools/GuidToolBrokenReferenceWindow.cs`, `GuidTools/GuidToolReferenceRepair.cs`: a redirect to another kind of object, a model's own material or a sprite of a sheet says "repaired" but leaves the slot empty with the old GUID gone; a single name match is chosen beforehand even when its type is wrong. Recommended fix: write the picked object's own file ID and type, refuse a target without a fitting object, choose only ledger and same-GUID matches beforehand, and leave out name matches of another type.

162. (D) `GuidTools/GuidToolUnusedOverrides.cs`: Prefab Cleaner removes overrides in use when their field was renamed with FormerlySerializedAs, and those of a missing script; in a prefab file this can't be undone. Recommended fix: a path is used when a field has that former name; leave a missing script's overrides alone.

163. (D) `GuidTools/GuidToolReferenceRepair.cs`: redirects inside an animator controller are skipped when the same Apply also restores a file, since the second Scan leaves controllers out. Recommended fix: pass the intoControllers value on.

164. (D, L) `UI/GuidTools/GuidToolBrokenReferenceWindow.cs`, `GuidTools/GuidToolReferenceRepair.cs`: Apply with a prefab open in Prefab Mode closes it halfway; with Auto Save off, Discard loses the repair and the log says "0 file(s)". Recommended fix: don't reload scenes when no file on disk changed, and read the prefab's path first.

165. (D, L) `GuidTools/GuidToolUnusedOverrides.cs`: Prefab Cleaner says "No unused overrides were found" when the last top object of a scene has none, skips a closed scene without a word, logs a prefab with a missing script as cleaned though Unity refused to save it, and counts nested prefabs twice. Recommended fix: `any |=` in Find, name the closed scenes, check SaveAsPrefabAsset's result, and count each instance once.

166. (U) `GuidTools/GuidToolBrokenReferenceMonitor.cs`: some scenes ask at every opening although the checker then finds nothing, because the prompt counts GUIDs the checker leaves out. Recommended fix: use the checker's filter.

167. (U) `GuidTools/GuidToolBrokenReferenceMonitor.cs`: Do Not Show Again can't be turned back on. Recommended fix: a reset in the Broken References window or Debug Tools.

168. (D) `GuidTools/GuidToolBrokenReferenceSaveGuard.cs`: Save As, and saving by script to a new path, is not guarded, because the scene is looked up under its new path. Recommended fix: when no open scene has the path, check the scene being saved (the active one, or the changed ones).

169. (U) `GuidTools/GuidToolBrokenReferenceSaveGuard.cs`: with Prefab Mode's Auto Save on, the three-click warning comes back at every edit. Recommended fix: ask once per opened prefab.

170. (U) `GuidTools/GuidToolRegenerate.Scan.cs`: a scene with baked lighting can't get a new GUID, and the advice to reserialize as text can't work for LightingData. Recommended fix: for that file say "clear the baked lighting, regenerate, bake again".

171. (U) `UI/GuidTools/GuidToolBrokenReferenceWindow.cs`: after a script reload or on entering Play Mode the window is empty without a message. Recommended fix: scan again, or show "Click Rescan".

172. (U) `UI/GuidTools/GuidToolBrokenReferenceWindow.cs`: 220 missing references need 220 clicks, each repaint takes 0.22 to 0.28 s, and long "Restore" lines are cut off. Recommended fix: a button that chooses all Git restores, draw only the rows in view, and wrap the line.

173. (L) `GuidTools/GuidToolReferenceRepair.cs`: 220 restored assets are logged as "repaired references in 440 file(s)"; the progress bar says "Regenerating GUIDs" during a repair; a finished scan, Ignore, Unignore and a stop because of Force Text aren't logged. Recommended fix: count restored assets and rewritten files apart, name the repair in the progress bar, and log the rest.

174. (D, U) `UI/GuidTools/GuidToolBrokenReferenceWindow.cs`, `GuidTools/GuidToolRemapLedger.cs`, `UI/GuidTools/GuidToolPrefabCleanerWindow.cs`, `UI/GuidTools/GuidToolRegeneratePrompts.cs`: an out-of-date list restores a file whose GUID is back already, as a second copy; Save in the close question only keeps the window open; an asset regenerated and later deleted is listed without its old name; the Prefab Cleaner popup takes one of several selected prefabs; a failed Regenerate doesn't say that everything was put back. Recommended fix: check each GUID again before restoring, call the button Keep Open, look names up through the ledger's chain, list all selected prefabs, and say so in the dialog.

175. (R) `GuidTools/GuidToolReferenceRepair.cs`: the checker never looks in `.meta` files, so a model's missing external material isn't listed. Recommended fix: scan the `.meta` files of the models in use too.

176. (S) `GuidTools/GuidToolReferenceCache.cs`: the cache saves almost nothing, since every other file is read in full at each run anyway. Recommended fix: remove the cache and Delete GUID Reference Cache.

177. (S) `UI/GuidTools/GuidToolsWindow.cs`: nothing opens this window. Recommended fix: remove it.

178. (U) `GuidTools/GuidToolBrokenReferenceSaveGuard.cs`, `UI/GuidTools/GuidToolRegeneratePrompts.cs`: the abort message names a menu that doesn't exist (Tools > RiryTools > GUID Tools), and the dialog calls an `.asmdef` in its list "not Unity references". Recommended fix: "Tools > RiryTools > General Tools > PopUp Tools > GUID Broken Reference Checker", and "are text files or assembly definitions".

179. (D) `VRChat/MenuTool/MenuToolApply.cs`: deleting, renaming, moving or giving an icon to a native control that a VRCFury Move rule shows in another submenu changes a different control: the menu is taken from where it is shown, the index from where it is stored. Recommended fix: use `entry.OwnerMenu` with `entry.OwnerIndex` everywhere.

180. (D) `VRChat/MenuTool/MenuToolApply.cs`: Ctrl+Z after an Apply that adds a VRCFury rule between two removals from one menu brings a control back damaged (a submenu without its type or menu). Recommended fix: `Undo.RegisterCompleteObjectUndo` in place of `Undo.RecordObject` on menu assets.

181. (D, L) `VRChat/MenuTool/MenuToolApply.cs`, `VRChat/UI/MenuTool/MenuToolWindow.cs`: an Apply that fails halfway keeps the changes made so far and shows only Unity's exception, for example with an avatar name ending in a space or a dot, or a new menu named "con". Recommended fix: catch it, revert the undo group, log and show it; clean the names used for files.

182. (D) `VRChat/UI/MenuTool/MenuToolWindow.cs`: Apply works in Play Mode, where the changes and the plan are lost afterwards. Recommended fix: switch Apply off in Play Mode.

183. (D) `VRChat/MenuTool/MenuToolApply.cs`: a VRCFury item dragged down in its own submenu lands one place too low. Recommended fix: in AddRule take one off the index when moving down within a menu.

184. (D) `VRChat/MenuTool/MenuToolScanner.cs`, `VRChat/MenuTool/MenuToolScanner.VRCFury.cs`: Find Unused Params lists parameters in use by a synced layer's own motions and behaviours, Animator Override Controllers, Animator Play Audio, and VRCFury Toggles without a menu path or with a global parameter; Remove all deletes them without asking. Recommended fix: read those places, and ask before Remove all.

185. (U) `VRChat/MenuTool/MenuToolUnusedParamsScan.cs`: Remove all has to be clicked twice, since an animator parameter counts as declared until its Expression Parameter is gone. Recommended fix: work both lists out together.

186. (D) `VRChat/MenuTool/MenuToolUnusedParamsScan.cs`: with Expression Parameters shared by two avatars, one only the other avatar uses is listed as unused, without a word. Recommended fix: name the other avatars in the open scenes that use the asset.

187. (D) `VRChat/MenuTool/MenuToolPlanner.cs`: of two controls with the same path only the first can be changed; Delete, Rename and the icon on the second change the first. Recommended fix: find the entry by its menu asset and index, or refuse a path that isn't unique.

188. (D) `VRChat/UI/MenuTool/MenuToolWindow.cs`: the Writes list stays when another avatar is chosen, and Set as entry state saves it for that avatar. Recommended fix: clear the writes when the avatar changes.

189. (D) `VRChat/MenuTool/MenuToolPlanner.cs`: menu assets in packages and read-only files are changed without a warning. Recommended fix: refuse them, or name the file before Apply.

190. (D) `VRChat/MenuTool/MenuToolApply.cs`: VRCFury Set Icon and Reorder rules on a single control don't follow it when it is renamed or moved, and old Reorder rules stay behind. Recommended fix: let RepathVrcfury rewrite rules for any control, not only submenus.

191. (D, U) `VRChat/MenuTool/MenuToolScanner.cs`: on an avatar without a VRCFury component a ninth control is accepted, though nothing pages it. Recommended fix: check for a VRCFury component on the avatar, not only for the package.

192. (D) `VRChat/MenuTool/MenuToolScanner.VRCFury.cs`, `VRChat/MenuTool/MenuToolVrcfuryMenu.cs`: the preview differs from VRCFury's build: the order after a Move rule, the SPS menu's entries, a Security Lock nothing uses, sliders counted as 8 bits in place of 7, and Toggles without a menu path not counted. Recommended fix: follow VRCFury's current rules in each.

193. (U) `VRChat/MenuTool/GestureManager/GestureManagerRadial.cs`: the radial doesn't show that a Toggle is on, because RemoveRunning takes Gesture Manager's mark out with its animation. Recommended fix: keep a mark that doesn't move.

194. (U) `VRChat/UI/MenuTool/MenuToolWindow.cs`: docked in the default layout, the radial has 286 px and needs 300, so it never shows; Add New Control, Assign Menu Icon and Change order are only on it. Recommended fix: let the radial shrink, and add these entries to the list's right-click menu.

195. (U) `VRChat/MenuTool/MenuToolScanner.Native.cs`: double-click and Select always choose the root menu asset, not the submenu's. Recommended fix: select `entry.OwnerMenu`.

196. (D, U) `VRChat/UI/MenuTool/MenuToolManagerTree.cs`, `VRChat/UI/MenuTool/MenuToolBudgetTree.cs`: rows are remembered by number, so after a delete an open submenu folds and the selection moves to the next row, which a second Delete then deletes. Recommended fix: remember rows by path and source.

197. (U) `VRChat/MenuTool/MenuToolRichText.cs`, `VRChat/UI/MenuTool/MenuToolWindow.cs`: closing rich text tags show in the plan, Last clicked and the submenu column, since their slash is escaped before tags are taken out. Recommended fix: strip tags first.

198. (U) `VRChat/UI/MenuTool/MenuToolWindow.cs`: Escape in the icon picker still plans the icon clicked last, and None can't be chosen, so an icon can't be removed. Recommended fix: plan the icon only when the picker closes with a choice, and accept None.

199. (U) `VRChat/UI/MenuTool/MenuToolWindow.cs`: "Rename with Move Menu Item (VRCFury)" is cut at the minimum width; the list covers the lower edge of the buttons; Quick Actions is covered with 7 or 8 controls; a reorder reads "B → B" and a move to <NULL> nothing after the arrow; the Apply question can name the wrong menu; Rename then Move and Destructive Move of a Toggle give false warnings. Recommended fix: size the column by its text, leave the buttons their height, say "reordered" and "removed", list the menus really changed, and compare with the plan's final paths.

200. (U) `VRChat/MenuTool/MenuToolIconPreset.cs`: Apply menu_icon leaves an Android override above 256 px. Recommended fix: lower the platform overrides too.

201. (D, U) `VRChat/MenuTool/MenuToolApply.cs`, `VRChat/UI/MenuTool/MenuToolWindow.cs`, `VRChat/MenuTool/MenuToolAvatarKeys.cs`: one drag in Change order can plan nine moves where one is enough; a menu used in two slots changes in both while the preview shows one; Save As of a scene loses the plan; plan files of deleted avatars stay; after a restart an open window has no avatar. Recommended fix: plan only the controls moved, show both slots, carry the plan to the new scene, delete old files, and keep the avatar's id.

202. (L) `VRChat/UI/MenuTool/MenuToolWindow.cs`: Cancel in its questions, Discard plan, and Set and Reset entry state aren't logged. Recommended fix: one RiryLog.Info each.

203. (D) `VRChat/AnimatorTools/BehaviourFindReplace.cs`: an empty Search finds every string, also empty ones, and Apply overwrites them all without asking. Recommended fix: refuse an empty search in Search() and say why.

204. (D) `VRChat/UI/AnimatorTools/BehaviourFindReplaceWindow.cs`: a Map to parameter chosen for an earlier search beats Replace with in the next one, without its hint. Recommended fix: clear mapChosen on every search the user starts.

205. (D) `VRChat/AnimatorTools/BehaviourFindReplaceApply.cs`, `VRChat/UI/AnimatorTools/BehaviourFindReplaceWindow.cs`: Apply works from an old list: it changes strings edited since the search, a driver row that moved into a removed one's place, and the last search's strings after Search was edited; after Ctrl+Z the lists stay as they were. Recommended fix: skip a string that no longer equals `hit.Value` and say so, clear the list when Search is edited, and search again after undo and redo.

206. (D) `VRChat/AnimatorTools/BehaviourFindReplaceUsers.cs`, `VRChat/UI/AnimatorTools/BehaviourFindReplaceWindow.cs`: a controller shared by two avatars in one scene is changed without a question, since files are counted, not users; an unsaved scene counts as none. Recommended fix: also look for other users in the open scenes, and ask when there is one.

207. (D) `VRChat/AnimatorTools/BehaviourFindReplaceChildPrefab.cs`: Apply to child prefab reports success while the avatar keeps the old strings: when its controller is a scene override, when the outfit's prefab is nested in the avatar's, and when avatar and outfit share a controller. Recommended fix: point every use at the copies, scene overrides included, and override nested references in the outer child prefab, or refuse beforehand.

208. (D) `VRChat/UI/AnimatorTools/BehaviourFindReplaceWindow.cs`: the list stays usable after its avatar was deleted or another scene was opened, and Apply still changes the controller. Recommended fix: clear the list when the source is destroyed.

209. (D, L) `VRChat/AnimatorTools/BehaviourFindReplaceChildPrefab.cs`: when the child prefab can't be saved (for example a missing script), the controller copies stay behind and aren't named; each try adds another. Recommended fix: delete the files made in this run, or name them with the error.

210. (D) `VRChat/AnimatorTools/BehaviourFindReplaceApply.cs`: repathing to an object outside the avatar writes the Replace with text into Source Path. Recommended fix: refuse, and say the object isn't under the avatar or the Full Controller's root object.

211. (D, L) `VRChat/AnimatorTools/BehaviourFindReplace.cs`, `VRChat/AnimatorTools/BehaviourFindReplaceApply.cs`: a slow regular expression stops Apply halfway with a raw exception, and a search leaves out strings that take too long without a word. Recommended fix: work out all new values before writing any, log a failure, and report the strings left out.

212. (U) `VRChat/AnimatorTools/BehaviourFindReplace.cs`: a result inside a sub-state machine isn't opened in the Animator window, since `AddBreadCrumb` takes two parameters in this Unity version. Recommended fix: look for the version with (Object, Boolean).

213. (U) `VRChat/AnimatorTools/BehaviourFindReplaceApply.cs`: with Partial or Regex and an empty Replace with, Apply does nothing and doesn't say why, so text can't be removed. Recommended fix: allow an empty replacement for these two, or switch Apply off with a hint.

214. (D) `VRChat/AnimatorTools/BehaviourFindReplace.cs`: behaviours a synced layer puts in place of the original aren't found. Recommended fix: read them with GetOverrideBehaviours, as Controller Cleaner does.

215. (D) `VRChat/AnimatorTools/BehaviourFindReplace.cs`, `VRChat/UI/AnimatorTools/BehaviourFindReplaceWindow.cs`: Animator Override Controllers are left out without a note, and refused as Source without a message. Recommended fix: search the controller below them, or say they were left out.

216. (D, L) `VRChat/AnimatorTools/BehaviourFindReplaceApply.cs`: the changed controllers aren't saved to disk, a child prefab's copies included, and nothing says so. Recommended fix: save them, or say in the log that the project must be saved.

217. (D) `VRChat/UI/AnimatorTools/BehaviourFindReplaceWindow.cs`: for a controller in a package the question names neither the package nor the controller, and a write-protected controller is overwritten at the next save. Recommended fix: name both, and check for write protection.

218. (U) `VRChat/UI/AnimatorTools/BehaviourFindReplaceWindow.cs`, `VRChat/AnimatorTools/BehaviourFindReplace.cs`: the lists are hard to read: rows are cut off and scroll sideways, stay about 160 px high in a large window, and look the same for states with one name in different sub-state machines. Recommended fix: wrap the rows, add the sub-state machine path, and let the lists grow.

219. (U) `VRChat/UI/AnimatorTools/BehaviourFindReplaceWindow.cs`: every menu click opens another popup on top of the last. Recommended fix: reuse the open one.

220. (D) `VRChat/AnimatorTools/BehaviourFindReplaceChildPrefab.cs`: swapping an avatar for the child prefab loses its name in the scene. Recommended fix: keep the name and set it again after the swap.

221. (Z) `VRChat/UI/AnimatorTools/BehaviourFindReplaceWindow.cs`, `VRChat/AnimatorTools/BehaviourFindReplaceChildPrefab.cs`: updating the scene for two prefabs takes three Ctrl+Z. Recommended fix: one undo group for all swaps.

222. (D) `AnimatorTools/CleanAnimationKeys.cs`: a bone that holds still is removed whatever its pose, so a bent finger goes straight and a bone hidden with scale 0 shows again, with every Keep rule on and no warning. Recommended fix: keep constant values that differ from the rest pose; without a rig to compare with, keep them or name them in Preview; never remove a constant scale other than 1 by default.

223. (D) `AnimatorTools/CleanAnimationKeys.cs`: an "off" animation of zero shapekeys is emptied, so with Write Defaults off the toggle stays on. Recommended fix: keep a zero curve when another animation of the same controller sets that shapekey; at the least warn about animations that end up empty.

224. (D) `AnimatorTools/CleanAnimationKeys.cs`: bone movement below 0.001 with flat tangents is removed, which is 4 cm under an armature with scale 100. Recommended fix: compare the unrounded values with a much smaller limit.

225. (D) `AnimatorTools/CleanAnimationKeys.cs`: an animation gets shorter when its longest curves are removed (1 s when all go), so loops run faster and exit times shift, without a message. Recommended fix: keep the first and last key of one removable curve, or name the new length in Preview and the question.

226. (D) `AnimatorTools/CleanAnimationKeys.cs`: still bones with a key on every frame aren't removed, since more than two key times count as movement; with that rule off, bones that move and come back go too. Recommended fix: count mid-keys only when a value differs.

227. (D, U) `UI/AnimatorTools/CleanAnimationKeysWindow.cs`: the menu entries take over the Main Menu's copy: it opens as a narrow popup titled with its class name, and closing it empties the tab. Recommended fix: skip windows with hideFlags HideAndDontSave (as in bug 63).

228. (L, U) `UI/AnimatorTools/CleanAnimationKeysWindow.cs`: opening Preview logs a NullReferenceException, since the list is built before the foldout is read. Recommended fix: build it after the Foldout call.

229. (D, U) `UI/AnimatorTools/CleanAnimationKeysWindow.cs`: the question counts animations that are then skipped, and Preview's line for a skipped one is cut to one of its several lines. Recommended fix: use TryValidateEditableClip in Clean() too, and a short reason in Preview.

230. (D) `UI/AnimatorTools/CleanAnimationKeysWindow.cs`: animations past 64 are left out without a word. Recommended fix: say how many, or lift the limit.

231. (U, D) `UI/AnimatorTools/CleanAnimationKeysWindow.cs`: Preview keeps old lines after an animation is edited or deleted; a deleted animation can't be taken off the list; the empty row's picker adds every animation clicked. Recommended fix: drop missing animations on each draw, rebuild Preview on project changes, and take only the picker's last choice.

232. (D) `AnimatorTools/CleanAnimationKeys.cs`: write-protected animations and ones in packages are changed without a word. Recommended fix: skip write-protected files with a reason, and name packages in the question.

233. (D, U) `AnimatorTools/CleanAnimationKeys.cs`, `UI/AnimatorTools/CleanAnimationKeysWhitelistWindow.cs`, `UI/AnimatorTools/CleanAnimationKeysWindow.cs`: the whitelist knows bare names only: one entry keeps every bone and shapekey of that name, rows look the same for different bones, and an entry in other letter case protects nothing. Recommended fix: show path and kind, tell bones and shapekeys apart, and mark entries that match nothing.

234. (U) `UI/AnimatorTools/CleanAnimationKeysWhitelistWindow.cs`: opened for a second animation, the window keeps the first one's title, and its list doesn't follow a changed rule. Recommended fix: set titleContent on every Open, and refresh when the owner changes.

235. (D) `AnimatorTools/CleanAnimationKeys.cs`: Clean saves at once but Ctrl+Z doesn't, so the file on disk stays cleaned until the project is saved. Recommended fix: save the animations again after undo and redo, or say that the project must be saved.

236. (U) `UI/AnimatorTools/CleanAnimationKeysWindow.cs`: dragging several animations onto the list adds one. Recommended fix: accept every dragged animation on the whole list.

237. (Z) `UI/AnimatorTools/CleanAnimationKeysWindow.cs`, `AnimatorTools/CleanAnimationKeys.cs`: an animation added by a menu entry isn't an undo step and is lost with another action's Ctrl+Z; a Clean that removes nothing leaves an empty step. Recommended fix: record Add, and start no group when there is nothing to remove.

238. (U) `UI/AnimatorTools/CleanAnimationKeysWindow.cs`: with Preview open the whitelist shrinks to one and a half rows, the lists stay 150 px high in a large window, and long names are cut without a tooltip. Recommended fix: a smallest height for the whitelist, and lists that grow.

239. (U) `UI/AnimatorTools/CleanAnimationKeysButton.cs`: Clean Keys covers Dopesheet and Curves at the Animation window's default pane width (300 px). Recommended fix: place it at the bar's left edge.

240. (U) `UI/AnimatorTools/CleanAnimationKeysWindow.cs`: after a script reload an empty message box stands above Clean, since the saved text turns from null into "". Recommended fix: use string.IsNullOrEmpty.

241. (D) `UI/AnimatorTools/CleanAnimationKeysWindow.cs`: Configure stays open when Extract Animation is closed; its changes are no longer saved, and the menu entries then add animations to it. Recommended fix: close it with its owner.

242. (L) `UI/AnimatorTools/CleanAnimationKeysWindow.cs`, `AnimatorTools/CleanAnimationKeys.cs`: Cancel isn't logged, animations with nothing removed are counted as cleaned, and the question is asked for 0 curves. Recommended fix: log Cancel, count only changed animations, and say that there is nothing to remove.

243. (D) `Components/ControllerCleanerScan.cs`: with several controllers in one file, cleaning one deletes the others' states, transitions and blend trees; GUID Tools' offer does the same. Recommended fix: mark what every AnimatorController in the file uses, and list only what none of them reaches.

244. (D) `Components/ControllerCleanerScan.cs`: a behaviour that only another file uses, or a blend tree that only a prefab, scene or other component uses, is deleted, and that file then points to nothing. (Blend trees another controller or blend tree file plays are copied into it first.) Recommended fix: look for such files before Clean, and leave those parts out.

245. (D) `UI/AnimatorTools/ControllerCleanerWindow.cs`, `Components/ControllerCleanerClean.cs`: Clean trusts the old list and deletes parts that are in use again, for example after Ctrl+Z. Recommended fix: scan again when Clean is pressed, before the question, and remove only that.

246. (D, U) `UI/AnimatorTools/ControllerCleanerWindow.cs`, `Components/ControllerCleanerClean.cs`: after Ctrl+Z the row still says "Clean", and the file on disk stays cleaned until the project is saved. Recommended fix: scan and save the listed controllers again on undo and redo.

247. (U) `Components/ControllerCleanerClean.cs`: on a controller with 5000 states Clean takes 12 s and Ctrl+Z 13 s, without a progress bar, since DropEmptyTransitions rewrites every transition list. Recommended fix: write a list only when it holds an empty slot, and record only those objects for undo.

248. (D) `Components/ControllerCleanerClean.cs`: write-protected controllers and ones in packages are changed without a word. Recommended fix: skip write-protected files with a reason, and name or refuse packages.

249. (L, D) `UI/AnimatorTools/ControllerCleanerWindow.cs`, `UI/Components/RiryToolGUI.cs`: a cancelled scan is shown and logged as complete. Recommended fix: let ProgressEach return whether it was cancelled, and say "stopped after n of m".

250. (D, U) `UI/AnimatorTools/ControllerCleanerWindow.cs`: the right-click entry takes over the Main Menu's copy, and closing it empties the tab. Recommended fix: skip windows with hideFlags HideAndDontSave (as in bug 63).

251. (D) `Components/ControllerCleanerScan.cs`: a transition that leads to an unused state counts as used, so a second scan and Clean are needed. Recommended fix: count it only when its state or state machine is reached.

252. (U) `UI/AnimatorTools/ControllerCleanerWindow.cs`, `Components/ReferencedAssets.cs`: the right-click entry is greyed out for override controllers and for avatars whose controllers are only in the avatar's layers; a prefab in Prefab Mode isn't scanned; a second controller in a file and controllers inside other assets aren't listed. Recommended fix: use the override's base, offer the avatar's controllers, read the open prefab, and load every controller in a file.

253. (L) `UI/AnimatorTools/ControllerCleanerWindow.cs`, `UI/GuidTools/GuidToolBrokenReferenceWindow.cs`: when one controller fails the rest aren't cleaned, and the log doesn't name them. Recommended fix: catch per controller, go on, and name the ones that failed.

254. (U, L) `UI/AnimatorTools/ControllerCleanerWindow.cs`, `UI/Components/AssetCleanupResults.cs`: nothing shows what will be removed before Clean; rows with unused parts aren't first; unnamed transitions are logged as " (AnimatorStateTransition)"; Cancel isn't logged. Recommended fix: the first names in the tooltip and the question, those rows first, transitions named by their two ends, long lists shortened, and Cancel logged.

255. (D) `Components/ControllerCleanerClean.cs`: Clean adds an empty entry to the file for each sub-state machine without transitions, so it differs beyond the removed parts. Recommended fix: write a list only when it holds an empty slot.

256. (S) `UI/AnimatorTools/ControllerCleanerWindow.cs`, `UI/GuidTools/GuidToolBrokenReferenceWindow.cs`: the loop that cleans a list, makes the undo step and logs exists twice. Recommended fix: one shared method.

257. (D) `UI/ImportPresets/ImportPresetExtractAnimationWindow.cs`: a Destination typed without Enter is ignored when Extract is pressed: the clips go to the old folder and replace those there. Recommended fix: end text editing before Extract, as Save Import Preset does.

258. (D) `ImportPresets/ImportPresetOwnedFiles.cs`, `ImportPresets/ImportPresetAnimations.cs`: a clip with unsaved changes counts as unchanged, so an automatic run replaces it and clears its undo steps; the button does so without asking. Recommended fix: count a clip that is dirty as edited.

259. (D) `ImportPresets/ImportPresetOwnedFiles.cs`, `ImportPresets/ImportPresetAnimations.cs`: a clip brought back with Ctrl+Z is replaced by the next Extract without a question, and its file stays the new one until the project is saved. Recommended fix: as in 258, and save the clips again after undo and redo.

260. (D) `ImportPresets/ImportPresetAnimations.cs`: clip names that become the same file name are numbered by their order in the model, so adding or removing a clip swaps the contents of two files. Recommended fix: keep each file's clip name and ID in owned.txt, and give new names the free number.

261. (D) `UI/ImportPresets/ImportPresetExtractAnimationWindow.cs`: after any undo or redo each open window writes its own settings to the settings file, which overwrites or deletes changes made by another window or by Git. Recommended fix: save only when this window's settings changed, and read the file again when it changed on disk.

262. (Z) `ImportPresets/ImportPresetAnimations.cs`: an automatic run leaves an empty undo step, so the user's next Ctrl+Z does nothing; so does the button when it only makes new clips. Recommended fix: no undo group in automatic runs, and one for the button only when a clip is replaced or cleaned.

263. (D, R) `ImportPresets/ImportPresetPostprocessor.cs`: Automatically extract animations doesn't run when the model file changes, or on a first import into a folder without import presets, and the window doesn't say so. Recommended fix: run it in both cases, or say in the tooltip when it runs.

264. (D) `ImportPresets/ImportPresetAnimations.cs`: when automatic extraction fails, or the model is renamed right after the import, the model stays Generic without its preset, and nothing says so or tries again. Recommended fix: apply the preset in a finally block, log it, and keep the model's GUID in the marker.

265. (D) `UI/ImportPresets/ImportPresetExtractAnimationWindow.cs`, `ImportPresets/ImportPresetAnimationExtraction.cs`: the default Destination is saved as a full path, so clips go to the old folder after a rename; the settings file doesn't follow a renamed, moved or deleted model, and a new model of the old name takes it. Recommended fix: save an empty Destination for the default, and move or delete the file with the model.

266. (D) `ImportPresets/ImportPresetAnimationExtraction.cs`: two models of one name in a folder (Body.fbx, Body.obj) share a settings file. Recommended fix: keep the extension in its name, and still read the old name.

267. (D, L) `ImportPresets/ImportPresetFolderRules.cs`: Apply extracts again without logging it, and one failing model stops the rest. Recommended fix: catch per model, log each result, and name the ones that failed.

268. (D, L) `ImportPresets/ImportPresetAnimations.cs`: a Destination that is a file, starts with a dot or ends with "~", and very long clip names, are found too late: stray folders, clips Unity ignores, or Unity's own error; clips written before a failure then count as edited. Recommended fix: refuse them in DestinationProblem, use the error of AssetFolders.Ensure, shorten file names, and record each clip when it is written.

269. (D) `ImportPresets/ImportPresetAnimations.cs`: the question about replacing gives a number but no names and has no Cancel (Escape means Keep); with Import Animation off it isn't asked, so edited clips can't be replaced; Replace also overwrites files that aren't animations. Recommended fix: ask after the Generic import, list the first names, add Cancel, and name files that aren't animations.

270. (D, U) `UI/ImportPresets/ImportPresetExtractAnimationWindow.cs`: the right-click entry takes over the Main Menu's copy under its class name, and closing it loses unsaved settings. Recommended fix: skip windows with hideFlags HideAndDontSave (as in bug 63).

271. (L) `ImportPresets/ImportPresetAnimations.cs`, `UI/ImportPresets/ImportPresetExtractAnimationWindow.cs`: every line ends with "Ctrl+Z doesn't undo writing the clips", also when it brings replaced clips back; cleaning is logged twice; 0 clips is logged as a normal result; writing the settings file isn't logged. Recommended fix: end the line according to the run, drop the separate cleaning line, warn for 0 clips, and log the settings file.

272. (D) `UI/ImportPresets/ImportPresetExtractAnimationWindow.cs`, `ImportPresets/ImportPresetAnimationExtraction.cs`, `ImportPresets/ImportPresetAnimations.cs`: a changed Destination and unsaved cleaning options are lost when another model is selected; turning cleaning off deletes the saved whitelist; write-protected clips and settings files are overwritten. Recommended fix: save whatever differs from the defaults, keep the options when cleaning is off, and skip write-protected files with a reason.

273. (U) `UI/RiryToolsRightClickMenu.cs`, `ImportPresets/ImportPresetAnimations.cs`: the right-click entry is greyed out for models with Import Animation off or without a rig, which the tool can extract; of several selected models one is taken without a word. Recommended fix: allow every model file, and say which one was taken.

274. (U) `UI/ImportPresets/ImportPresetExtractAnimationWindow.cs`, `ImportPresets/ImportPresetAnimations.cs`: a trailing slash or a backslash in Destination is refused though the folder exists; long folders are cut without a tooltip or a Browse button; Configure is empty for a model never extracted; nothing in the window says that automatic runs don't clean while Save is off. Recommended fix: trim slashes and accept backslashes, add a tooltip and Browse, list the model's own clips in Configure, and show a line under the checkbox.

275. (D) `ImportPresets/ImportPresetOwnedFiles.cs`: clips are recognised by size and file time, so after a Git checkout every clip counts as edited, and on another computer as not made by the tool. Recommended fix: compare a checksum of the contents.

276. (D) `Components/AnimationBindingPaths.cs`, `AnimatorTools/AnimationPathRepairApply.cs`: Repair deletes a curve without a word when the target already has one of the same property, or when several rows go to one object; the log says "Moved". Avatar Migration uses the same method (from code). Recommended fix: look for a curve at the target first, name it in the row, and leave that path unless the user agrees to overwrite.

277. (D) `AnimatorTools/AnimationPathRepairApply.cs`, `AnimatorTools/AnimationPathRepairScan.cs`: Repair moves every curve on a path, also ones that work, and rows are done one after another, so two objects with swapped names lose a curve. Recommended fix: move only the row's broken curves, and work out all new paths before writing each clip once.

278. (U, D) `AnimatorTools/AnimationPathRepairScan.cs`, `UI/AnimatorTools/AnimationPathRepairWindow.cs`: an object that is there but lacks the animated component is shown as a missing path; the tool offers the same path, Repair changes nothing and logs a wrong reason, and an object picked without the component gives no warning. Recommended fix: name the missing component, leave out such targets, and don't count the row.

279. (D) `AnimatorTools/AnimationPathRepairScan.cs`: paths that work are reported as broken: Unity constraints on VRChat constraints and the other way round, "/" in an object's name, Box Collider on a VRC Station and Animator parameters in VRCFury controllers, and parameters and muscles in relative Merge Animators (Modular Avatar not installed, from the tool's part only). Recommended fix: accept these, and compare with the list of real object paths instead of Transform.Find.

280. (D) `UI/AnimatorTools/AnimationPathRepairWindow.cs`: Repair with an out-of-date list moves a path that is right by now. Recommended fix: look each path up again just before moving it.

281. (D) `UI/AnimatorTools/AnimationPathRepairWindow.cs`, `AnimatorTools/AnimationPathRepairScan.cs`: "Leave as is" is reset to the suggestion by every Repair and every undo or redo in Unity, so the next Repair moves that path. Recommended fix: remember the choice per path and use it after a new scan.

282. (D, U) `AnimatorTools/AnimationPathRepairScan.cs`: the preselected suggestion is often wrong: of several objects with one name the first in the alphabet, "Armature" for "Arm", an unrelated object for a broken path on the root; real renames ("Shirt_Old" to "Shirt") find nothing, and of two siblings with one name only the last is listed. Recommended fix: preselect only a single exact name with the right components, rank by shared parent folders, compare names both ways, skip empty names, and key the list by object.

283. (D, U) `AnimatorTools/AnimationPathRepairScan.cs`, `UI/AnimatorTools/AnimationPathRepairWindow.cs`: other uses of a clip are hidden: a path wrong in only one use isn't listed, a row names only the first Full Controller, and Repair can break another avatar that uses the clip. Recommended fix: name every use in the row, list paths wrong in some uses, and say when another avatar in the open scenes uses the clip.

284. (D) `AnimatorTools/AnimationPathRepairApply.cs`: with VRCFury's Root bindings always apply to avatar, choosing the Full Controller's own object writes an empty path, which animates the whole avatar; with a rule that deletes everything or starts with "/" the written path isn't read. Recommended fix: write "/" and the full path, and check each new path with Resolves before offering it.

285. (R, U) `AnimatorTools/AnimationPathRepairScan.cs`: missing blendshapes, material slots and material properties aren't reported. Recommended fix: check them, or say in the window that only objects and components are checked.

286. (R, U) `AnimatorTools/AnimationPathRepairScan.cs`, `UI/AnimatorTools/AnimationPathRepairWindow.cs`: VRCFury features other than Full Controller and the Animator's own controller aren't checked, and any object can be dropped into Avatar; "0 clip(s) checked, 0 path(s) reach nothing" then looks like a good result. Layers with Customize off and Full Controllers on EditorOnly objects are checked. Recommended fix: check the missing ones, warn when no clips were found, and take the avatar of a dropped child.

287. (U) `AnimatorTools/AnimationPathRepairScan.cs`, `UI/AnimatorTools/AnimationPathRepairWindow.cs`: with 1000 objects and 600 broken paths a scan takes 4.5 to 5.5 s without a progress bar, and every undo in Unity takes 3.9 s while the list is open. Recommended fix: build the object list once per scan, and scan after an undo only when a listed clip or the avatar changed.

288. (D, U) `UI/AnimatorTools/AnimationPathRepairWindow.cs`: the hierarchy entry keeps clips chosen earlier in the Project window and checks those; a folder without clips leaves the window on the avatar's controllers. Recommended fix: empty the clip list in OpenForSelection, and say when the selection has no clips.

289. (D, Z) `UI/AnimatorTools/AnimationPathRepairWindow.cs`, `AnimatorTools/AnimationPathRepairApply.cs`: after Ctrl+Z the file on disk stays repaired until the project is saved, if it was saved after Repair; Clear, Avatar and the choices in the rows can't be undone. Recommended fix: save the clips after Repair, undo and redo, and set the window's settings with RiryToolGUI.Set.

290. (D) `AnimatorTools/AnimationPathRepairScan.cs`: write-protected clips are changed and their files become writable; clips in packages are offered for repair (from code only). Recommended fix: treat both as read-only, with the reason in the window.

291. (D, U) `UI/AnimatorTools/AnimationPathRepairWindow.cs`: when a listed object or clip is deleted, rows and the Repair button disappear and every repaint logs errors until the next Scan. Recommended fix: skip deleted items when drawing, and scan again when the hierarchy or project changes.

292. (U, L) `UI/AnimatorTools/AnimationPathRepairWindow.cs`: Move to opens as nested menus, one per object level; long paths are cut at the end without a full tooltip; with a long list nothing shows which rows are ready; there is no minimum size; a prefab dropped into Avatar empties the field without a word; "Moved 3 path(s)" is logged for two paths in two clips; the tooltips of Move to ("closest", "best first") and Or pick ("Any object") and the Clips label ("VRCFury, Modular Avatar") promise more than the tool does. Recommended fix: a flat list, paths cut at the front with full tooltips, ready rows first, a minSize, paths and clips counted apart, and texts that say "same or similar name", "needs the component the clip animates" and "VRCFury Full Controllers, Modular Avatar Merge Animators".

293. (D, L) `Utilities/RefreshScripts.cs`: windows are closed before it is known whether scripts will reload. When a script doesn't compile they stay gone without a warning until it does; a second run in that time loses the first windows for good; in Play Mode with Recompile After Finished Playing they stay away until it ends; when Unity quits first they are gone after the restart. Recommended fix for 293 to 300: close nothing in Run, since a plain reload already redraws the windows with the new code; warn when scripts don't compile.

294. (D) `Utilities/RefreshScripts.cs`, `UI/GuidTools/GuidToolTargetsWindow.cs`: GUID Repair reopens as the GUID Regenerator under the title "GUID Repair", with the button "Regenerate GUID". Recommended fix: as in 293, or reopen it by its Open method.

295. (D, U) `Utilities/RefreshScripts.cs`: popups reopen without their Open method: AutoSync's Configuration and the Set Folder Import Presets popup throw a NullReferenceException on each repaint, Save Import Preset says its asset is gone, Find Null References, Find scripts that reference this and Broken References are empty, Extract Animation's Configure loses its link, and Large Files would list 0 files (from code). Recommended fix: as in 293, or reopen only windows that can start empty.

296. (D, L) `Utilities/RefreshScripts.cs`: Find Unused Assets, the Avatar Migration report and the Blendshape Sync job popup don't come back but are counted as reopened. Recommended fix: as in 293, or count a window only if it still exists on the next update.

297. (D) `Utilities/RefreshScripts.cs`: work in the windows is lost without a question: Menu Mockup's blocks and file name, Avatar Migration's source, the Clean Animation Keys whitelist, IconCap's preset name; the Main Menu and Constraint Tools return on their first tab. Recommended fix: as in 293, or ask first.

298. (U) `Utilities/RefreshScripts.cs`: docked windows, tabs and popups return as separate floating windows; one hidden behind a tab then covers it, and a maximised one fills the screen. Recommended fix: as in 293, or dock them again and use ShowUtility for popups.

299. (U) `Utilities/RefreshScripts.cs`: each run makes normal windows 1 px higher; only the last window keeps its name in the desktop's title bar; focus, stacking order and a window's own icon are lost. Recommended fix: as in 293, or restore size, order, focus and icon.

300. (Z) `Utilities/RefreshScripts.cs`: undo steps of the closed windows stay, so the first Ctrl+Z presses do nothing. Recommended fix: as in 293, or Undo.ClearUndo before Close.

301. (L) `Utilities/RefreshScripts.cs`: no completion entry in the log when no RiryTools window was open. Recommended fix: save the mark also with an empty list.

302. (U) `UI/RiryToolsMainMenu.cs`: the Refresh Scripts button has no tooltip, and nothing says that it closes windows with unsaved work. Recommended fix: a tooltip with what the tool does after 293 is decided.

303. (D) `Components/SerializedReferences.cs`: Unity freezes for good and fills the memory when a component's [SerializeReference] data points back at itself: Each goes round in circles. Seen with Find Null References, with Find scripts that reference this and with plain File > Save, through GUID Tools' check on saving (the scene isn't written, so unsaved work is lost; not with Stop all tool scripts on). From code only, the same in Avatar Migration, `ReferencedAssets` and the rest of GUID Tools. Recommended fix: remember the managedReferenceIds visited and don't enter one twice.

304. (R) `Debug/FindNullReferences.cs`: the component that threw is not looked at: an error in its Update gives "No empty or missing references found" although it has empty fields. Recommended fix: use the entry's instanceID and the class of the first project frame, and give the scene scan its own text.

305. (D) `Debug/FindNullReferences.cs`: Debug.LogError with a context, or a method that takes a Component, lists hundreds of unrelated empty fields (517 on the demo avatar), some twice; 200 such errors with 2000 objects freeze Unity for 28 s. Recommended fix: skip Debug lines and base types, scan each component once, and limit the hits.

306. (R) `Debug/FindNullReferences.cs`: a wrong file and line, or none, for scripts in folders with round brackets, for DLLs and for Debug.LogError(e). Recommended fix: a pattern that allows brackets, also read "in file:line", and say when there is no source.

307. (R) `Debug/FindNullReferences.cs`: errors hidden by the Console's Error button or search text are reported as "No NullReferenceException in the Console". Recommended fix: set the flag and search text while reading, then put them back.

308. (R) `Debug/FindNullReferences.cs`: UnassignedReferenceException, MissingReferenceException and MissingComponentException aren't read, while any log line, warning or compile error with the word NullReferenceException is. Recommended fix: match on the exception names.

309. (R) `Debug/FindNullReferences.cs`: an open prefab (Prefab Mode) and DontDestroyOnLoad objects aren't scanned, though the title says "whole scene scanned". Recommended fix: scan them too, and name what was scanned.

310. (D) `Debug/FindNullReferences.cs`: false "null" entries for public fields Unity never saves (readonly, nested arrays and lists, Version), components just added by a script, and [SerializeReference] fields left empty on purpose. Recommended fix: count a field only if FindProperty knows it.

311. (R) `Debug/FindNullReferences.cs`: objects whose prefab asset was deleted, [SerializeReference] data whose class is gone, and empty [SerializeReference] fields in lists and nested classes aren't found. Recommended fix: use Unity's own checks (PrefabUtility, SerializationUtility) and walk the properties.

312. (U) `Debug/FindNullReferences.cs`: elements of any list with a "type" choice are named like VRChat layers ("Fire layer"), without the list's name or number. Recommended fix: do this only for VRCAvatarDescriptor.

313. (U) `UI/Debug/FindNullReferencesWindow.cs`: hits and file lines can't be clicked, and long lines are cut without a tooltip, so different hits look the same. Recommended fix: links that select the object and open the file, and wrapped lines.

314. (U) `UI/Debug/FindNullReferencesWindow.cs`: the window is blank after a script reload or theme switch; each run opens one more window on top of the last; the list goes out of date and can't be run again from the window. Recommended fix: one window, results that are kept, and a Run again button.

315. (L, U) `Debug/FindNullReferences.cs`, `UI/RiryToolsMainMenu.cs`: the log says "1 report(s)" when there was no error; "Nothing found from the log" stands under a location that was found; the source line is wrong when the file changed since; the Main Menu button has no tooltip. Recommended fix: count errors and hits, reword the title, say when the file is newer than the error, and add a tooltip.

316. (U, L) `UI/RiryToolsRightClickMenu.cs`: the Hierarchy's right-click with several objects opens one identical popup, with one log line, per selected top-level object, and each searches everything again. Recommended fix: run once through `EditorApplication.delayCall`.

317. (R) `UI/Utilities/FindReferencingScriptsWindow.cs`: "No component in its avatar references it." can read as safe to delete: other scene objects, other avatars and animation paths aren't searched, and objects in no avatar get the same text. Recommended fix: name what was searched and that animation paths aren't.

318. (R) `Components/AvatarRoot.cs`: without a descriptor, an Animator inside another one (a prop) counts as the avatar root, so references above it are missed. Recommended fix: without a descriptor, take the topmost Animator.

319. (U) `UI/Utilities/FindReferencingScriptsWindow.cs`: the popup is blank without a word after a script reload, a scene change, Play Mode, leaving Prefab Mode or deleting the object; it lists references removed since; popups pile up. Recommended fix: one window that keeps its objects, a line when they are gone, and a Search again button.

320. (R) `Utilities/FindReferencingScripts.cs`: a component's own field named m_GameObject is skipped. Recommended fix: skip only the top-level m_GameObject.

321. (U) `UI/Utilities/FindReferencingScriptsWindow.cs`: the popup scrolls sideways at its normal width. Recommended fix: wrap or shorten the rows, with the full text in the tooltip.

322. (U) `UI/Utilities/FindReferencingScriptsWindow.cs`, `Utilities/FindReferencingScripts.cs`: different hits look the same (several components of one type, objects of one name), field names are Unity's raw ones, and VRCFury rows don't name the feature. Recommended fix: the object's path in the tooltip, a number for several components, and the Inspector's names.

323. (U) `UI/Utilities/FindReferencingScriptsWindow.cs`: rows can't be reached by keyboard. Recommended fix: focusable buttons.

324. (L) `UI/Utilities/FindReferencingScriptsWindow.cs`: the log line names every selected object, however many there are. Recommended fix: the first few names and the count.

325. (D) `Utilities/FindUnusedAssetsScan.cs`: files in use are listed as unused, so Delete all can remove them: files only the Project Settings use (build scenes, icon, cursor, preloaded assets, default presets), files loaded by name or path (Resources, StreamingAssets, link.xml, csc.rsp, .compute, AssetBundle names, lilToon's .lilblock, a package's package.json), VRCFury entries that hold only the GUID as text, and pictures in a folder a Sprite Atlas packs. Recommended fix: read the GUIDs in ProjectSettings as text, never list these kinds of file, count everything in a referenced folder as used, and say in the popup what can't be recognised.

326. (D) `UI/Utilities/FindUnusedAssetsWindow.cs`, `Utilities/FindUnusedAssets.cs`: Move all and Delete all trust the list made when the popup opened: a file put to use since, another file at a listed path and a state connected since are trashed or removed. Recommended fix: scan again on the button and compare by GUID.

327. (D) `Utilities/FindUnusedAssetsScan.cs`: a clip is listed although its own controller file uses it elsewhere: in a behaviour on a reached state, in a second controller in the file, or in a leftover blend tree. Recommended fix: check every reference in the file.

328. (D) `Utilities/FindUnusedAssetsScan.cs`: uses in unsaved scenes, prefabs and assets aren't seen or mentioned, so a new avatar's FX controller, menu and parameters are listed. Recommended fix: ask to save first.

329. (D) `Utilities/FindUnusedAssetsApply.cs`: each removed state leaves an empty entry in every synced layer. Recommended fix: remove those entries.

330. (D) `UI/Utilities/FindUnusedAssetsWindow.cs`: states are removed even when their clip then can't be moved or trashed. Recommended fix: the files first, then the states of those that went.

331. (D, Z) `UI/Utilities/FindUnusedAssetsWindow.cs`: Delete all's question doesn't say that states are removed too; after Ctrl+Z they point to clips in the trash. Recommended fix: name the number of files and states in the question, and that Ctrl+Z restores only the states.

332. (D, U, L) `Utilities/FindUnusedAssetsApply.cs`, `UI/Utilities/FindUnusedAssetsWindow.cs`: Move to accepts names it can't use: nothing moves, but states are gone and stray folders stay; "Assets/..." gives Assets/Assets/...; files already under the target are logged as moved. Recommended fix: check the name fully first, take off "Assets/", create the target once, and count real moves.

333. (U) `Utilities/FindUnusedAssetsApply.cs`: Move all freezes Unity without a progress bar, 39 s for 1000 small files. Recommended fix: AssetDatabase.StartAssetEditing and StopAssetEditing around the moves (200 files took 0.16 s instead of 7.8 s), and a progress bar.

334. (Z) `Utilities/FindUnusedAssetsApply.cs`: Move all and Delete all leave an empty undo step when no states are removed, so the first Ctrl+Z does nothing. Recommended fix: return at once when there is nothing to remove.

335. (U) `UI/Utilities/FindUnusedAssetsWindow.cs`: a script reload or theme switch closes the popup without a word. Recommended fix: keep the folder and offer a new scan.

336. (R) `UI/Utilities/FindUnusedAssetsWindow.cs`, `Utilities/FindUnusedAssetsScan.cs`: "Every file in this folder is referenced by something in the project." also shows for empty folders, folders with only scripts and files that only use each other, and nothing says that a second run can find more. Recommended fix: reword, and repeat the scan with the unused files left out.

337. (U, D) `UI/Utilities/FindUnusedAssetsWindow.cs`: single files can't be left out, though the avatar's own scene and main prefab are listed when nothing references them; the list's height is fixed; long paths scroll sideways; rows can't be reached by keyboard; 5000 rows take up to 0.7 s per draw; popups pile up. Recommended fix: a tick per row, a list that grows and draws only what shows, paths cut at the front, and one window.

338. (D) `Utilities/FindUnusedAssetsScan.cs`: folders in Packages can be scanned, and Move all or Delete all would change the package (moving from code only). Recommended fix: accept only folders in Assets.

339. (L) `UI/Utilities/FindUnusedAssetsWindow.cs`: the files moved or trashed aren't listed in the log, though it can't be undone; Cancel isn't logged; states and errors stand on one line; Move all asks nothing when no states are affected. Recommended fix: one entry with a line per file, and a question with the number of files.

340. (D) `Debug/PipelineManagerAttach.cs`, `UI/Debug/PipelineManagerAttachPrompts.cs`: after Detach the scene file still holds the avatar IDs until the scene is saved, and the dialog doesn't say so; a package exported right away holds them. Recommended fix: say it in the dialog, or offer to save.

341. (D) `Debug/PipelineManagerAttach.cs`: prefab assets keep their IDs and go along with an exported scene, and the dialog doesn't say so. Recommended fix: list the prefabs that still hold an ID.

342. (U, D) `UI/Debug/PipelineManagerAttachPrompts.cs`: a script reload while Re-attach asks VRChat leaves the progress bar standing, and Unity takes no clicks. Recommended fix: lock reloads during the check, clear the bar before a reload, or use no modal bar.

343. (D, R) `Debug/PipelineManagerAttach.cs`, `UI/Debug/PipelineManagerAttachPrompts.cs`: "VRChat did not find this avatar", with the advice to change the ID by hand, also shows for no connection, too many requests and an expired login; world IDs are detached but looked up as avatars. Recommended fix: only a 404 is "not found", otherwise "couldn't be checked, try again"; leave world IDs or look them up as worlds.

344. (D) `Debug/PipelineManagerAttach.cs`: a second Detach replaces an object's saved ID without a word when it has another one by then, as after the SDK's Build & Test (from code). Recommended fix: keep both, or ask.

345. (D, L) `Debug/PipelineManagerAttach.cs`, `UI/Debug/PipelineManagerAttachPrompts.cs`: an error leaves the work half done without a dialog: a damaged saved file of one scene stops the rest, and in Play Mode both entries stop with an exception after one manager. Recommended fix: grey out in Play Mode, and catch errors per scene.

346. (D, R) `Debug/PipelineManagerAttach.cs`: after unpacking a prefab instance or making the object into a prefab, its saved ID isn't found, and the message says the object is gone. Recommended fix: fall back to the saved path.

347. (R) `Debug/PipelineManagerAttach.cs`, `UI/Debug/PipelineManagerAttachPrompts.cs`: after Save As or duplicating the scene the saved IDs aren't found, and the message doesn't say why. Recommended fix: name the scenes that have saved IDs.

348. (U) `UI/Debug/PipelineManagerAttachPrompts.cs`, `Debug/PipelineManagerAttach.cs`: Re-attach's wait has no Cancel, the bar stands at half, and IDs are asked one after another, up to 30 s each (from code). Recommended fix: a cancellable bar with the count.

349. (R, D) `Debug/PipelineManagerAttach.cs`: nothing says that an open prefab or a scene that isn't loaded was left out. Recommended fix: a line for each in the dialog.

350. (Z) `Debug/PipelineManagerAttach.cs`: Detach and Re-attach leave an empty undo step when nothing was changed. Recommended fix: start the group only when there is something to change.

351. (U) `UI/Debug/PipelineManagerAttachPrompts.cs`: with many failed IDs the dialog is taller than the screen and OK can't be reached; "Ctrl+Z undoes it" also shows when nothing changed; a scene without a name gives ": not saved yet". Recommended fix: the first ten in the dialog and the rest in the log, the sentence only after a change, and "Untitled".

352. (R, D) `Debug/PipelineManagerAttach.cs`: saved IDs stay for ever and go along when the project folder is shared. Recommended fix: say it in the dialog, and offer to forget them.

353. (L) `Debug/PipelineManagerAttach.cs`, `UI/Debug/PipelineManagerAttachPrompts.cs`: the Console text holds the user's full path and the avatar IDs; the endings "Log in" and "No saved avatar IDs" aren't logged. Recommended fix: the path from the project folder, IDs only in the dialog, and one entry per ending.

354. (D, U, S) `Debug/PipelineManagerAttach.cs`, `UI/RiryToolsMainMenu.cs`: an ID override stays on prefab instances that had none; a renamed SDK field would read as "No attached Pipeline Manager" (from code); the two Main Menu buttons have no tooltip; FileFor repeats the method in `BlendshapeSyncJobs`. Recommended fix: revert the override when the prefab has the same value, warn when the field is missing, add tooltips, and share the method.

355. (U, R) `Utilities/StopAutoGame.cs`: after Play Mode starts the focus often goes to the wrong window: `EditorWindow.hasFocus` is true for the front tab of every dock and every floating window, all are focused, and the last one wins (from the Inspector or the Game view to the Scene view, from the Scene view to an open Profiler). Recommended fix for 355, 356 and 358 to 360: on ExitingEditMode save `EditorWindow.focusedWindow` and the front tabs; on EnteredPlayMode, in delayCall, stop unless a Game view has the focus and isn't set to Play Maximized; bring covered tabs back with ShowTab and focus only the saved window.

356. (U) `Utilities/StopAutoGame.cs`: with Unity's own Play Unfocused the tool moves focus that Unity would have left alone, and brings Unity in front of another application. Recommended fix: as in 355.

357. (D, U) `Utilities/StopAutoGame.cs`: Game views that Play Mode didn't open are closed: one the user opens during Play Mode, and the user's own when the saved answer is from an earlier run. Recommended fix: save the ID of the one new Game view and close only that; erase the key at the end and when the tool is turned off.

358. (U) `Utilities/StopAutoGame.cs`: a click in the first 0.2 to 0.5 s of Play Mode is taken back. Recommended fix: as in 355.

359. (U, R) `Utilities/StopAutoGame.cs`: the 100 ms delay was 0.17 to 1.02 s in 101 runs, and the Game view shows meanwhile. Recommended fix: as in 355.

360. (U) `Utilities/StopAutoGame.cs`: with Play Maximized the tool does nothing or focuses a floating window. Recommended fix: as in 355.

361. (U) `Utilities/StopAutoGame.cs`: the Game view Play Mode opened stays when Unity is closed during Play Mode, or when the tool or Stop all tool scripts is switched during Play Mode. Recommended fix: clean up at the next start, or mention Unity's own preference Create Game View On Play, which avoids opening one.

362. (U) `Utilities/StopAutoGame.cs`: a popup shown with ShowPopup loses the focus and closes. Recommended fix: as in 355.

363. (S, R) `Utilities/StopAutoGame.cs`, `UI/RiryToolsMainMenu.cs`: the previouslyFocused check can never matter, and the Main Menu tooltip doesn't mention closing Game views. Recommended fix: remove the check, and add "If none was open, Game views are closed when Play Mode ends."

364. (D) `UI/Debug/ScriptLoadGuardFailureWindow.cs`: Reload From Disk and Open Empty Scene drop unsaved work in other open scenes without asking. Recommended fix: replace only the blocked scene, or ask first with `EditorSceneManager.SaveModifiedScenesIfUserWantsTo`.

365. (D) `UI/Debug/ScriptLoadGuardFailureWindow.cs`: Close Prefab Mode lifts the block before Unity asks to save, so choosing Save there overwrites the good prefab, while the log says "nothing broken was saved". Recommended fix: clear the stage's changed mark, leave Prefab Mode, then lift the block.

366. (D) `Debug/ScriptLoadGuard.cs`: when the script that breaks the load throws in `sceneOpened` or `delayCall`, the guard's own check never runs, and the next save overwrites the file. Recommended fix: note the path in `sceneOpening`, and check it in `EditorApplication.update` until it is done.

367. (D) `Debug/ScriptLoadGuard.cs`: losses at the start of Unity, after a script reload and after Play Mode aren't noticed. Recommended fix: check the open files after each reload and on EnteredEditMode.

368. (D) `Debug/ScriptLoadGuard.cs`, `Debug/ScriptLoadGuardSaveBlocker.cs`: a save before the check overwrites the file unnoticed (Prefab Auto Save, a script that opens and saves at once). Recommended fix: count the file in `sceneOpening`, and check in the save blocker when a file not yet checked is saved.

369. (D) `Debug/ScriptLoadGuard.cs`: prefab instances hide the loss: the file counts one for each, but all their children count as loaded, so a scene can lose all its own objects without an alarm. Recommended fix: count the loaded objects the same way as the file.

370. (U) `UI/Debug/ScriptLoadGuardFailureWindow.cs`: "Remove or update the script (or its package), then reload" can't work, since Unity doesn't compile while the window is open. Recommended fix: a button that closes the scene, refreshes and opens it again after compiling, or a text that says to open an empty scene first.

371. (R, L) `Debug/ScriptLoadGuard.cs`: after Play Mode without domain reload the log event no longer arrives, so the script is never named until the next script reload. Recommended fix: subscribe again on EnteredEditMode.

372. (R) `Debug/ScriptLoadGuard.cs`: the suspect is often missing or wrong: lambdas, nested and generic types aren't read, and for prefabs an unrelated error from up to 5 seconds before is blamed. Recommended fix: a wider pattern, and older errors marked as such.

373. (D) `Debug/ScriptLoadGuardSaveBlocker.cs`, `Debug/ScriptLoadGuard.cs`: the block hangs on the path: Save As over another good scene is allowed, and renaming the file loses the block. Recommended fix: use the GUID, and refuse to save a blocked scene to any path.

374. (D, U, L) `Debug/ScriptLoadGuard.cs`, `UI/Debug/ScriptLoadGuardFailureWindow.cs`: Allow Saving also ignores later failed loads of that file until a script reload; with two blocked scenes the window names the second, reloads the first and closes the second without a word; the guard lists its own message as an error of the load. Recommended fix: allow only this load, reload all blocked scenes and name them, and leave out the tool's own messages.

375. (U) `UI/Debug/ScriptLoadGuardFailureWindow.cs`: on Linux the window stays unpainted until the mouse moves over it, while Unity's menus don't answer. No sure fix found.

376. (U) `UI/Debug/ScriptLoadGuardFailureWindow.cs`: with Auto Save on, Close Prefab Mode first shows Unity's "Saving Failed" dialog. Recommended fix: as in 365.

377. (D, S) `Components/StopAllToolScripts.cs`: says "stopped" while every hook still runs when Unity can't reload scripts: with a compile error until it is fixed, and in Play Mode with Recompile After Finished Playing until it ends (AutoSync still commits, FTEmulator keeps its ports open). Turned off with a compile error, it says the scripts run again while almost none do. Hooks check the switch only when they are installed. Recommended fix: check it inside the handlers and stop running tools by an event; at the least, log that it takes effect later.

378. (D, L) `Components/StopAllToolScripts.cs`: turned on in Play Mode with that preference, the switch is lost if Unity crashes, since Unity writes EditorUserSettings later. Recommended fix: write it at once to a small file of its own in UserSettings/RiryTools that `Active` also reads.

379. (D, S) `UI/Components/RiryToolUndoWindow.cs`, `BlendshapeSync/BlendshapeSyncJob.cs`: while stopped, any Undo or Redo makes open tool windows write files: Extract Animation its settings file beside the model (and `git add --force`), Menu Tools its plan, Blendshape Sync its jobs. Recommended fix: return in the undo handlers while `StopAllToolScripts.Active`.

380. (S, L) `UI/Debug/MenuMockupEditWindow.cs`, `UI/Debug/MenuMockupComponentsWindow.cs`: Menu Mockup isn't stopped; both windows work and Save Mockup writes its file. Recommended fix: in CreateGUI, show only an IMGUIContainer with `RiryToolGUI.Stopped()` while active.

381. (U, L) `Components/StopAllToolScripts.cs`: when a tool freezes Unity at its start, the switch can only be turned on by editing UserSettings/EditorUserSettings.asset. Recommended fix: also accept a marker file, as in 378.

382. (S, L) `UI/RiryToolsMenuBar.cs`, `UI/RiryToolsRightClickMenu.cs`: without the VRChat SDK, 15 entries that only say "VRCSDK not found" aren't greyed out while stopped. Recommended fix: validators that return `!StopAllToolScripts.Active`.

383. (U) `Components/StopAllToolScripts.cs`, `AutoSync/AutoSync.cs`: scenes and prefabs saved while stopped aren't committed until saved again, and files imported meanwhile never get their folder presets. Recommended fix: AutoSync commits what changed when the switch is turned off; the page says it for imports.

384. (D) `BlendshapeSync/BlendshapeSyncJobs.cs`: a job whose scene is closed while stopped stays without a master, and is loaded a second time when the scene opens again. Recommended fix: with 21, end jobs whose master is gone when jobs start.

385. (U) `UI/RiryToolsMenuBar.cs`, `UI/RiryToolsMainMenu.cs`: while stopped, Stop Auto Game and Script Load Guard lose their check mark, the Main Menu has no Documentation link, and nothing is logged when Unity starts with the switch on. Recommended fix: set the check mark before returning false, draw the link in the stopped view, and log one line at the start.

386. (D, Z, L) `UI/RiryToolsRightClickMenu.cs`: Invert Global Position's right-click runs once per selected object. With two objects both end up where they started, or under the other bone but at the old place, while the log says "Mirrored" twice; three objects need three dialogs and three Ctrl+Z. Recommended fix: as in 316, run once through `EditorApplication.delayCall`.

387. (D, R) `Utilities/InvertGlobalPosition.cs`: an object that isn't symmetric along its own x axis points the wrong way on the other side (a pen whose length is its local x). Recommended fix: turn an object whose mesh is symmetric across y or z but not x by 180 degrees, or offer it in the dialog.

388. (Z) `UI/Utilities/InvertGlobalPositionPrompts.cs`: a refused run leaves an empty undo step and drops the redo history. Recommended fix: check that there is something to mirror before opening the undo group.

389. (D) `UI/Utilities/InvertGlobalPositionPrompts.cs`: a selected bone is moved like a prop without a warning (Hand.R is offered LowerArm.L), which breaks the skeleton. Recommended fix: leave out objects that are a humanoid bone or have one below them, and say so.

390. (D, U) `Utilities/InvertGlobalPosition.cs`, `Components/AvatarRoot.cs`: objects under bones outside the humanoid map (ears, shoulder pads) are mirrored but not offered the other side's bone; under palm and twist bones the wrong one is offered; with the Animator on a child of the descriptor nothing is offered; without a descriptor a prop with its own Animator is taken for the avatar. Recommended fix: look for the counterpart by name or mirrored position first, then use the humanoid map.

391. (Z) `Utilities/InvertGlobalPosition.cs`: after No, Ctrl+Z doesn't bring a UI object back to its x and y. Recommended fix: as in 116.

392. (U, S) `UI/Utilities/InvertGlobalPositionPrompts.cs`: with about 53 objects or more the dialog is taller than a 1080 screen, and Yes and No can't be reached. Recommended fix: Attach To's list of at most 10 names.

393. (D, L) `Utilities/InvertGlobalPosition.cs`: objects held by a locked, active constraint jump back, while the log says "Mirrored". Recommended fix: as in 121.

394. (D) `Utilities/InvertGlobalPosition.cs`: while recording in the Animation window, Yes leaves keys on the old path, and the object is misplaced after recording. Recommended fix: refuse while `AnimationMode.InAnimationMode()`, with a message.

395. (L, U) `UI/Utilities/InvertGlobalPositionPrompts.cs`: the log doesn't say what was moved, skipped or left out, and reports skinned meshes as mirrored though nothing visible changes; an object selected together with the avatar root is refused. Recommended fix: one line with all four, leave out skinned meshes and say why, and take the avatar root out before the top level is chosen.

396. (R) `Utilities/InvertGlobalPosition.cs`: the mirror uses the avatar root, not the hands, so with a posed arm or a model turned under its root the object isn't at the other hand, and nothing says so. Recommended fix: say it in the dialog.

397. (R) `UI/Components/PrefabReparentPrompt.cs`: "position, rotation and scale stay the same" isn't true for a rotated object under an unevenly scaled bone. Recommended fix: add that it can be distorted there.

398. (D) `Utilities/InvertGlobalPosition.cs`: with an avatar root rotated inside an unevenly scaled parent, the mirrored position is wrong. Recommended fix: reflect in the plane through the root with the normal `root.right`.
