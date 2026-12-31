# Bugs that need human review

Known bugs whose fix may cause a regression, needs significant rework or needs a decision. None of these is fixed. Bugs with small fixes are in [bugcheck.md](bugcheck.md); numbers are shared between the two files, and a new bug takes the next free number after the highest in both.

Categories (Z, U, D, S, R, L) are explained in `bugcheck.md`. Each bug ends with why it needs review:

| Reason | Bugs |
| --- | --- |
| Regression risk: the fix changes results, files or behaviour that work now | 43 |
| Significant rework | 37 |
| Decision needed: there is more than one way, or something is added or removed | 26 |

## Menu Mockup

**8.** (U1, U3) `UI/Debug/MenuMockupEditWindow.cs`: with many blocks, Edit squashes them to 12 px and the rest falls outside the window with no way to scroll. A block shorter than its control spills over the next one. Recommended fix: put the canvas in a ScrollView and set `flexShrink` to 0 on blocks.

**Review:** Significant rework: the canvas moves into a scroll view, which changes sizing, dragging and saved layouts.

## Blendshape Sync

**12.** (D) `BlendshapeSyncJobs.cs`, `BlendshapeSyncJob.cs`: entering and leaving Play Mode ends every job of the scene, and saving or closing the scene then deletes them from the job file. Nothing is logged. Recommended fix: skip Save, Close and Load while playing or changing mode, load the jobs on `EnteredEditMode`, and don't turn Auto off in `OnPlayModeChanged`.

**Review:** Significant rework: changes when jobs are saved, ended and loaded.

**13.** (D) `BlendshapeSyncJobs.cs`: Save drops saved jobs that nobody removed: a second job with the same master, and a job whose missing master came back while the scene was open. Recommended fix: keep track of the entries that were not loaded, always write them back, and load them once their master is found.

**Review:** Significant rework: changes how the job file is written.

**14.** (D) `BlendshapeSyncJob.cs`: a child in another open scene is lost when that scene closes and the job is saved. Recommended fix: keep the child's last known id, or refuse children from another scene.

**Review:** Decision needed: keep a child from another scene, or refuse it?

**18.** (D) `BlendshapeSyncJob.cs`: the original weights are taken again when the scene reopens or Unity restarts, from weights that are already synced. Recommended fix: save them with the job.

**Review:** Regression risk: changes the job file, also for jobs saved before.

**21.** (D) `BlendshapeSyncJobs.cs`: a job whose master is missing can't be removed, and jobs stay as "No master yet" after Prefab Mode closes. Recommended fix: list missing jobs with Remove, and end Prefab Mode's jobs on `prefabStageClosing`.

**Review:** Significant rework: new list entries, and changes when jobs end.

**384.** (D) `BlendshapeSync/BlendshapeSyncJobs.cs`: a job whose scene is closed while stopped stays without a master, and is loaded a second time when the scene opens again. Recommended fix: with 21, end jobs whose master is gone when jobs start.

**Review:** Significant rework: as 21.

## Import Presets

**28.** (D) `ImportPresets/ImportPresetMarker.cs`: configurations named like `_Under_`, `'q'` or `A<!--B` can be saved and chosen, but read back differently, so new files get no preset. Recommended fix: don't trim `_`, `'`, `*` and quotes from values, refuse `<!--`, and refuse `* ? < > | "` on every system.

**Review:** Regression risk: existing ImportPreset.md files would be read differently.

**29.** (D) `ImportPresets/ImportPresetFolderRules.cs`: a file with two endings (`Body_NormalGL.png`, `Body_normal_v2.png`) misses the preset of its tag, and `Body_normal.fbx` gets none. Recommended fix: in `Effective`, consider only tags and endings with a preset that fits the file's importer, then the plain type.

**Review:** Regression risk: new files in existing folders would get other presets.

**33.** (U) Import Presets: the drag box never appears on Linux, and no window can write a rule that gives the scroll wheel a choice. Recommended fix: offer "any preset" of a configuration in the windows, or let the wheel go through every fitting preset.

**Review:** Decision needed: a new "any preset" choice, or a change to the scroll wheel?

**38.** (D) `ImportPresets/ImportPresetLibrary.cs`: a saved preset also holds what belongs to one asset (user data, AssetBundle name, a model's clip list, material remaps and avatar mapping). Recommended fix: exclude these properties when saving.

**Review:** Regression risk: presets would no longer carry these settings, which some users may rely on.

**42.** (L1) `ImportPresets/ImportPresetPostprocessor.cs`: with Unity's Parallel Import on, applied presets aren't logged and the drag choice is ignored. Recommended fix: pass both through files, as pending extractions do.

**Review:** Significant rework: data has to pass between import processes.

**44.** (R) `ImportPresets/ImportPresetMarker.cs`: the text in ImportPreset.md says files that already have import settings are never changed, but Apply changes them. `ImportPresetBetterFBX.cs` names a menu path that doesn't exist. Recommended fix: correct both, and accept the old text too, or every existing file counts as hand-edited.

**Review:** Regression risk: existing files would count as hand-edited if the old text is not accepted.

## Constraint Tools

**47.** (D) `Components/ConstraintToolSources.cs`, `ConstraintTools/ConstraintTrain/ConstraintTrainPlanner.cs`: Train writes clips that don't work for long chains, without a warning: Unity can't animate more than 16 sources on a constraint. Starts at about 16 bones with 1 physics chain and 12 with 5. Recommended fix: refuse with the longest length possible, or give each bone only the sources it uses.

**Review:** Decision needed: refuse long chains, or rework the planner?

**50.** (D) `ConstraintTools/ConstraintTrain/ConstraintTrainPrefabs.cs`: Save to `<name>_ROOT.prefab` saves every change on the instance, not only the train. Recommended fix: list the other changes and ask first, or save only the train.

**Review:** Decision needed: ask first, or save only the train?

**51.** (D) `ConstraintTools/ConstraintTrain/ConstraintTrainApply.cs`: once a train is saved to the prefab, Set up constraints refuses to change it. Recommended fix: ask to replace, and replace the sources as an override.

**Review:** Regression risk: replaces sources of a saved prefab as an override.

**52.** (D) `ConstraintTools/ConstraintBezier/ConstraintBezierRig.cs`: with Keep length, bones flip 180° when Anchor End makes the curve much shorter or longer. Recommended fix: aim along the curve's direction.

**Review:** Regression risk: changes the pose of existing curves when they are generated again.

**53.** (D) `ConstraintTools/ConstraintBezier/ConstraintBezierRig.cs`: Remove rig leaves empty constraints when a nearer End was chosen, and doesn't find the rig after it or the start bone is renamed; Generate then builds a second one. Recommended fix: find the rig through the constraints below the start.

**Review:** Regression risk: changes how existing rigs are recognised.

**54.** (D) `ConstraintTools/ConstraintBezier/ConstraintBezierRig.cs`: Remove rig leaves the bones bent. Recommended fix: store the pose at Generate and put it back.

**Review:** Significant rework: needs a place to store the pose.

**58.** (D) `ConstraintTools/InsertableProp/InsertablePropRig.cs`: renaming the avatar orphans the pair; the window can't remove it and Generate makes a second one. Recommended fix: find the pair by its objects, not the avatar's name.

**Review:** Regression risk: changes how existing pairs are recognised.

## AutoSync

**72.** (D) `AutoSync/AutoSync.cs`: after Sync takes in the remote's commits, Unity still holds the old scene until the push has succeeded. Saving again before that, or after a refused push, silently undoes the remote's changes, and that is committed and pushed. Recommended fix: report the rebase before pushing, also when the push fails, and reload the open scenes it changed.

**Review:** Regression risk: changes the order of rebase, reload and push; mistakes lose saved work.

**73.** (D) `AutoSync/AutoSyncJob.cs`: saves are lost around a rebase. A save while it runs is overwritten by `rebase --abort`; a script reload while it runs leaves it unfinished, and a later pass's abort then drops the saves since from the branch (they stay in `git reflog`). Recommended fix: rebase outside the working folder (a temporary worktree or `git merge-tree`); at least refuse while `rebase-merge` or `rebase-apply` exists, and abort only a rebase this pass started.

**Review:** Significant rework: the rebase moves out of the working folder.

**74.** (D, L2) `AutoSync/AutoSyncJob.cs`: putting other changed files back after a rebase can leave conflict markers in them and a stash behind, without a message; partly staged files come back fully staged. Recommended fix: as 73; else look for unmerged files and a left-over stash, and show a dialog.

**Review:** Significant rework: depends on 73.

**75.** (D) `AutoSync/AutoSyncJob.cs`, `UI/AutoSync/AutoSyncConflictNotice.cs`: the Sync Conflict dialog's advice doesn't work: the local branch keeps the commits, so merging says "Already up to date" and the next save there conflicts again. An open Configuration still shows the old branch. Recommended fix: point the local branch at the remote's commit after making the conflict branch, and reload Configuration.

**Review:** Regression risk: moves the local branch.

**76.** (D, L2) `AutoSync/AutoSyncJob.cs`: any failed rebase counts as a conflict, also one stopped by the untracked `.gitignore` Sync itself wrote; when pushing the conflict branch fails there is no dialog. Recommended fix: check for unmerged files, otherwise show Git's reason; commit the two files when Sync creates them; put the push error in the outcome.

**Review:** Regression risk: changes what counts as a conflict and what is committed.

**77.** (D) `Components/GitRunner.cs`, `AutoSync/AutoSync.cs`: a server that doesn't answer stops all commits, and the time limit doesn't end the wait, since Git's helper process keeps the error pipe open. Reloads and branch switches then freeze Unity for 10 s. Recommended fix: stop the whole process tree without waiting for its pipes, and commit and push in separate workers.

**Review:** Significant rework: commit and push in separate workers.

**79.** (D) `AutoSync/AutoSyncJob.cs`: a save during your own merge marks the conflicted scene as resolved; during your own rebase it takes the place of your commit. Recommended fix: wait while MERGE_HEAD, CHERRY_PICK_HEAD, `rebase-merge` or `rebase-apply` exists, and say so once.

**Review:** Regression risk: holds commits back during your own merge or rebase.

**80.** (D, L3) `AutoSync/AutoSync.cs`, `UI/AutoSync/AutoSyncGitConfigureWindow.cs`: the detached HEAD warning, repeated on every save, says to check out a branch, but choosing one in Configuration leaves those commits on no branch. Recommended fix: ask before switching, offer to make a branch from them, and log it once.

**Review:** Decision needed: what should happen to the commits when switching?

**81.** (D) `AutoSync/AutoSync.cs`: saves made while a push runs are put in one commit, titled with the first one's time. Recommended fix: as 77.

**Review:** Significant rework: depends on 77.

**82.** (D) `AutoSync/AutoSyncJob.cs`: a moved, renamed or deleted scene stays in Git at its old path, so a moved one is there twice with one GUID. Recommended fix: also commit the removal, and new folders' `.meta` files.

**Review:** Regression risk: commits removals of files.

**88.** (U) `AutoSync/AutoSyncGitLfsQuery.cs`: the Git LFS line is wrong when `core.sshCommand` has options, the address holds a sign-in, a web page answers 200, or the remote is a local path; a hanging SSH never answers. Recommended fix: run the command through a shell, use the address's sign-in, check the content type, test for local paths first, and read both outputs in the background.

**Review:** Significant rework: the server query is rewritten.

**89.** (D, U) `AutoSync/AutoSyncGitLargeFiles.cs`: two files of 60 MiB, or one of exactly 100 MiB, aren't held; a large file deleted again but still in an unpushed commit isn't found; removing files damages commit messages that aren't UTF-8 and drops empty commits; a file already pushed stays tracked without a message; the hold is logged on every save. Recommended fix: check the unpushed objects and their sum with `git cat-file --batch-check`, handle commits as bytes, say what stays tracked, offer Push Anyway, and log once.

**Review:** Significant rework: a new check of unpushed objects and a Push Anyway button.

## Avatar Migration

**95.** (D) `AvatarMigrator/AvatarMigratorCopyRun.cs`, `AvatarMigratorCopyRun.Prefabs.cs`: with another armature scale or bone roll, created objects and child prefabs land in the wrong place and size (0.2 m becomes 20 m), and joint anchors aren't scaled. Recommended fix: place them by their pose relative to the avatar root, as CopyTransforms does, and scale joint anchors.

**Review:** Regression risk: changes where copied objects land.

**97.** (D) `AvatarMigrator/AvatarMigratorCopyRun.CorrectRotation.cs`: bone roll is corrected wrongly for Rotation, Look At and Position constraints, and not at all for PhysBone colliders, contacts, box colliders and joint axes. Parent and Aim are right. Recommended fix: include the source's roll in the Rotation offset, and rotate positions and axes stored in bone space.

**Review:** Significant rework: new rotation corrections for several component types.

**100.** (D) `AvatarMigrator/AvatarMigratorCopyRun.RepointReferences.cs`: copying again on Add duplicates PhysBones that list colliders, since they are compared before references to dropped colliders are redirected. Recommended fix: redirect first, and repeat until nothing is dropped.

**Review:** Regression risk: changes the order of redirecting and comparing.

**101.** (D) `AvatarMigrator/AvatarMigratorRetargetAnim.cs`: Retarget leaves old paths, unreported, in override clips of synced layers, avatar masks and the source path of VRC Animator Play Audio. Recommended fix: handle all three, or report them.

**Review:** Significant rework: handle three more places, or only report them?

**102.** (D) `AvatarMigrator/AvatarMigratorCopyRun.cs`: Replace leaves the old AudioSource (or Rigidbody) beside the new one when another component needs it; Unity logs an error, the report says nothing. Recommended fix: remove dependent components first (RequiredBy exists), and report what stays.

**Review:** Regression risk: removes components from the target.

**105.** (D) `AvatarMigrator/AvatarMigratorMatchObjects.cs`: a renamed armature leaves the whole skeleton unmatched, humanoid bones too (typing its path once fills in the rest). Recommended fix: match humanoid bones first whatever the parent, then the same name under the matched parent, then position.

**Review:** Regression risk: changes which bones are matched.

**107.** (D) `AvatarMigrator/AvatarMigratorCopyRun.CorrectScale.cs`: a target whose root is scaled gets the old world size, so colliders are too small for the avatar. Recommended fix: compare scales without the avatar root, if that is the size wanted.

**Review:** Decision needed: which size is wanted when the target root is scaled?

**108.** (D) `AvatarMigrator/AvatarMigratorPrefabScope.cs`, `AvatarMigratorCopyRun.Prefabs.cs`: the report says an added object in a prefab wasn't copied though it was; an object removed on the old avatar comes back without a word; prefabs the target already has are skipped with only a count. Recommended fix: correct the line, carry over removals, and list missing components.

**Review:** Regression risk: would remove objects on the target.

## Attach To

**114.** (D, L) `Utilities/AttachTo.cs` (Attach To, Invert Global Position): an object inside a prefab variant is never moved in the hierarchy, but the prefab loses its link to the variant; the log says both "not moved under it" and "moved it under it". Unpack stops because the root is the same object after one level. Recommended fix: stop only when the root's source prefab (`GetCorrespondingObjectFromSource`) didn't change either.

**Review:** Regression risk: unpacks more prefab levels than now.

**118.** (D) `Utilities/AttachToBones.cs`: name matching takes the object nearest the root, so a mesh named "Head", a clothing armature or a copy "Hand_L.001" can win over the bone; without an Avatar on the root, a humanoid pet or outfit inside the avatar supplies all bones. Recommended fix: find the hips first and take only bones below them, prefer names without a number, skip objects with a renderer, and use a child's Animator only when the root has no armature.

**Review:** Regression risk: changes which bones are found.

**119.** (D) `Utilities/AttachToBones.cs`: "Left leg" and "Left knee" (MMD and Cats names) both count as the lower leg, so Left Lower Leg points at the thigh and Left Upper Leg is missing. Recommended fix: when a knee, calf, shin or lower leg lies below a "leg", the "leg" is the upper leg.

**Review:** Regression risk: changes which bones are found.

## IconCap

**128.** (D) `IconCap/IconCapRenderer.cs`: glass, transparent textures, particles, shadow-only objects and LODs come out black or solid, and a UI canvas in front is drawn over the icon. Recommended fix: draw on black and on white and work out alpha from the difference; turn canvases off.

**Review:** Significant rework: every icon is rendered twice and looks different.

**129.** (D) `IconCap/Shaders/IconCapEffects.shader`: effect colours come out too light in Linear projects, since `_Tint` and `_Colour` aren't declared as Color properties; Invert, Contrast, Brightness and Posterize work on linear values. Recommended fix: declare both, and do those four in sRGB.

**Review:** Regression risk: existing presets give other colours.

**130.** (D) `IconCap/IconCapFiles.cs`, `UI/IconCap/IconCapWindow.cs`: Run with another scene open replaces the icons with that scene's objects and logs success. Recommended fix: save the renderers' ids also when Capture only selected is off, and report missing ones.

**Review:** Regression risk: changes the saved job file.

**140.** (U) IconCap, small: a job name wider than the window scrolls it sideways; thick outlines on thin lines show spikes; Sharpen draws a light rim; non-square textures are stretched. Recommended fix: shorten the name with a tooltip, sample more directions, sharpen premultiplied colour, and fit the texture.

**Review:** Regression risk: changes the look of outlines and Sharpen.

## GUID Tools

**157.** (D) `GuidTools/GuidToolReferenceRepair.cs`: redirecting an instance's missing prefab or model source loses all its overrides (name, position, materials), and the window says nothing is broken: only `m_SourcePrefab` is rewritten, not the overrides' own `target` lines. Recommended fix: keep those lines out of the list, but in Apply replace every place of a redirected GUID in the file.

**Review:** Significant rework: rewrites more places in scene and prefab files.

**158.** (D) `GuidTools/GuidToolBrokenReferenceSaveGuard.cs`: ABORT when the save comes from a scene change or from quitting loses the edits, because Unity goes on without saving. Recommended fix: in those two cases save anyway and warn in the Console, or say on the button that the changes will be lost.

**Review:** Decision needed: save anyway, or let the edits go with a warning?

**161.** (D) `UI/GuidTools/GuidToolBrokenReferenceWindow.cs`, `GuidTools/GuidToolReferenceRepair.cs`: a redirect to another kind of object, a model's own material or a sprite of a sheet says "repaired" but leaves the slot empty with the old GUID gone; a single name match is chosen beforehand even when its type is wrong. Recommended fix: write the picked object's own file ID and type, refuse a target without a fitting object, choose only ledger and same-GUID matches beforehand, and leave out name matches of another type.

**Review:** Significant rework: writes another file ID and type into references.

**176.** (S) `GuidTools/GuidToolReferenceCache.cs`: the cache saves almost nothing, since every other file is read in full at each run anyway. Recommended fix: remove the cache and Delete GUID Reference Cache.

**Review:** Decision needed: removes the cache and its menu entry.

## Menu Tools

**190.** (D) `VRChat/MenuTool/MenuToolApply.cs`: VRCFury Set Icon and Reorder rules on a single control don't follow it when it is renamed or moved, and old Reorder rules stay behind. Recommended fix: let RepathVrcfury rewrite rules for any control, not only submenus.

**Review:** Regression risk: rewrites VRCFury rules the user made.

**192.** (D) `VRChat/MenuTool/MenuToolScanner.VRCFury.cs`, `VRChat/MenuTool/MenuToolVrcfuryMenu.cs`: the preview differs from VRCFury's build: the order after a Move rule, the SPS menu's entries, a Security Lock nothing uses, sliders counted as 8 bits in place of 7, and Toggles without a menu path not counted. Recommended fix: follow VRCFury's current rules in each.

**Review:** Significant rework: follow VRCFury's build in five places.

**194.** (U) `VRChat/UI/MenuTool/MenuToolWindow.cs`: docked in the default layout, the radial has 286 px and needs 300, so it never shows; Add New Control, Assign Menu Icon and Change order are only on it. Recommended fix: let the radial shrink, and add these entries to the list's right-click menu.

**Review:** Decision needed: the radial has a fixed size by rule; may it shrink?

**201.** (D, U) `VRChat/MenuTool/MenuToolApply.cs`, `VRChat/UI/MenuTool/MenuToolWindow.cs`, `VRChat/MenuTool/MenuToolAvatarKeys.cs`: one drag in Change order can plan nine moves where one is enough; a menu used in two slots changes in both while the preview shows one; Save As of a scene loses the plan; plan files of deleted avatars stay; after a restart an open window has no avatar. Recommended fix: plan only the controls moved, show both slots, carry the plan to the new scene, delete old files, and keep the avatar's id.

**Review:** Significant rework: the plan format and its scene handling change.

## Find and Replace

**207.** (D) `VRChat/AnimatorTools/BehaviourFindReplaceChildPrefab.cs`: Apply to child prefab reports success while the avatar keeps the old strings: when its controller is a scene override, when the outfit's prefab is nested in the avatar's, and when avatar and outfit share a controller. Recommended fix: point every use at the copies, scene overrides included, and override nested references in the outer child prefab, or refuse beforehand.

**Review:** Significant rework: how child prefabs and overrides are pointed at the copies.

## Clean Animation Keys

**222.** (D) `AnimatorTools/CleanAnimationKeys.cs`: a bone that holds still is removed whatever its pose, so a bent finger goes straight and a bone hidden with scale 0 shows again, with every Keep rule on and no warning. Recommended fix: keep constant values that differ from the rest pose; without a rig to compare with, keep them or name them in Preview; never remove a constant scale other than 1 by default.

**Review:** Regression risk: changes what is removed by default.

**223.** (D) `AnimatorTools/CleanAnimationKeys.cs`: an "off" animation of zero shapekeys is emptied, so with Write Defaults off the toggle stays on. Recommended fix: keep a zero curve when another animation of the same controller sets that shapekey; at the least warn about animations that end up empty.

**Review:** Regression risk: changes what is removed by default.

**224.** (D) `AnimatorTools/CleanAnimationKeys.cs`: bone movement below 0.001 with flat tangents is removed, which is 4 cm under an armature with scale 100. Recommended fix: compare the unrounded values with a much smaller limit.

**Review:** Regression risk: changes what is removed by default.

**225.** (D) `AnimatorTools/CleanAnimationKeys.cs`: an animation gets shorter when its longest curves are removed (1 s when all go), so loops run faster and exit times shift, without a message. Recommended fix: keep the first and last key of one removable curve, or name the new length in Preview and the question.

**Review:** Decision needed: keep the length, or only tell the user?

**226.** (D) `AnimatorTools/CleanAnimationKeys.cs`: still bones with a key on every frame aren't removed, since more than two key times count as movement; with that rule off, bones that move and come back go too. Recommended fix: count mid-keys only when a value differs.

**Review:** Regression risk: changes what is removed by default.

**233.** (D, U) `AnimatorTools/CleanAnimationKeys.cs`, `UI/AnimatorTools/CleanAnimationKeysWhitelistWindow.cs`, `UI/AnimatorTools/CleanAnimationKeysWindow.cs`: the whitelist knows bare names only: one entry keeps every bone and shapekey of that name, rows look the same for different bones, and an entry in other letter case protects nothing. Recommended fix: show path and kind, tell bones and shapekeys apart, and mark entries that match nothing.

**Review:** Regression risk: changes the saved whitelist.

## Controller Cleaner

**244.** (D) `Components/ControllerCleanerScan.cs`: a behaviour that only another file uses, or a blend tree that only a prefab, scene or other component uses, is deleted, and that file then points to nothing. (Blend trees another controller or blend tree file plays are copied into it first.) Recommended fix: look for such files before Clean, and leave those parts out.

**Review:** Decision needed: leave in what only a prefab, scene or other component uses?

## Extract Animations

**260.** (D) `ImportPresets/ImportPresetAnimations.cs`: clip names that become the same file name are numbered by their order in the model, so adding or removing a clip swaps the contents of two files. Recommended fix: keep each file's clip name and ID in owned.txt, and give new names the free number.

**Review:** Regression risk: changes owned.txt, also for clips already extracted.

**263.** (D, R) `ImportPresets/ImportPresetPostprocessor.cs`: Automatically extract animations doesn't run when the model file changes, or on a first import into a folder without import presets, and the window doesn't say so. Recommended fix: run it in both cases, or say in the tooltip when it runs.

**Review:** Decision needed: run automatically in more cases, or only say when it runs?

**265.** (D) `UI/ImportPresets/ImportPresetExtractAnimationWindow.cs`, `ImportPresets/ImportPresetAnimationExtraction.cs`: the default Destination is saved as a full path, so clips go to the old folder after a rename; the settings file doesn't follow a renamed, moved or deleted model, and a new model of the old name takes it. Recommended fix: save an empty Destination for the default, and move or delete the file with the model.

**Review:** Regression risk: changes where clips go and moves settings files.

**266.** (D) `ImportPresets/ImportPresetAnimationExtraction.cs`: two models of one name in a folder (Body.fbx, Body.obj) share a settings file. Recommended fix: keep the extension in its name, and still read the old name.

**Review:** Regression risk: renames the settings files.

**275.** (D) `ImportPresets/ImportPresetOwnedFiles.cs`: clips are recognised by size and file time, so after a Git checkout every clip counts as edited, and on another computer as not made by the tool. Recommended fix: compare a checksum of the contents.

**Review:** Regression risk: clips already extracted have no checksum yet.

## Animation Path Repair

**276.** (D) `Components/AnimationBindingPaths.cs`, `AnimatorTools/AnimationPathRepairApply.cs`: Repair deletes a curve without a word when the target already has one of the same property, or when several rows go to one object; the log says "Moved". Avatar Migration uses the same method (from code). Recommended fix: look for a curve at the target first, name it in the row, and leave that path unless the user agrees to overwrite.

**Review:** Regression risk: shared with Avatar Migration.

**277.** (D) `AnimatorTools/AnimationPathRepairApply.cs`, `AnimatorTools/AnimationPathRepairScan.cs`: Repair moves every curve on a path, also ones that work, and rows are done one after another, so two objects with swapped names lose a curve. Recommended fix: move only the row's broken curves, and work out all new paths before writing each clip once.

**Review:** Significant rework: all paths are worked out before writing.

**279.** (D) `AnimatorTools/AnimationPathRepairScan.cs`: paths that work are reported as broken: Unity constraints on VRChat constraints and the other way round, "/" in an object's name, Box Collider on a VRC Station and Animator parameters in VRCFury controllers, and parameters and muscles in relative Merge Animators (Modular Avatar not installed, from the tool's part only). Recommended fix: accept these, and compare with the list of real object paths instead of Transform.Find.

**Review:** Significant rework: the check for broken paths is replaced.

**282.** (D, U) `AnimatorTools/AnimationPathRepairScan.cs`: the preselected suggestion is often wrong: of several objects with one name the first in the alphabet, "Armature" for "Arm", an unrelated object for a broken path on the root; real renames ("Shirt_Old" to "Shirt") find nothing, and of two siblings with one name only the last is listed. Recommended fix: preselect only a single exact name with the right components, rank by shared parent folders, compare names both ways, skip empty names, and key the list by object.

**Review:** Significant rework: the ranking of suggestions is replaced.

**283.** (D, U) `AnimatorTools/AnimationPathRepairScan.cs`, `UI/AnimatorTools/AnimationPathRepairWindow.cs`: other uses of a clip are hidden: a path wrong in only one use isn't listed, a row names only the first Full Controller, and Repair can break another avatar that uses the clip. Recommended fix: name every use in the row, list paths wrong in some uses, and say when another avatar in the open scenes uses the clip.

**Review:** Significant rework: every use of a clip has to be found and shown.

**286.** (R, U) `AnimatorTools/AnimationPathRepairScan.cs`, `UI/AnimatorTools/AnimationPathRepairWindow.cs`: VRCFury features other than Full Controller and the Animator's own controller aren't checked, and any object can be dropped into Avatar; "0 clip(s) checked, 0 path(s) reach nothing" then looks like a good result. Layers with Customize off and Full Controllers on EditorOnly objects are checked. Recommended fix: check the missing ones, warn when no clips were found, and take the avatar of a dropped child.

**Review:** Significant rework: checks more VRCFury features.

## Refresh Scripts

**293.** (D, L) `Utilities/RefreshScripts.cs`: windows are closed before it is known whether scripts will reload. When a script doesn't compile they stay gone without a warning until it does; a second run in that time loses the first windows for good; in Play Mode with Recompile After Finished Playing they stay away until it ends; when Unity quits first they are gone after the restart. Recommended fix for 293 to 300: close nothing in Run, since a plain reload already redraws the windows with the new code; warn when scripts don't compile.

**Review:** Decision needed: should the tool still close and reopen windows at all?

**294.** (D) `Utilities/RefreshScripts.cs`, `UI/GuidTools/GuidToolTargetsWindow.cs`: GUID Repair reopens as the GUID Regenerator under the title "GUID Repair", with the button "Regenerate GUID". Recommended fix: as in 293, or reopen it by its Open method.

**Review:** Decision needed: with 293.

**295.** (D, U) `Utilities/RefreshScripts.cs`: popups reopen without their Open method: AutoSync's Configuration and the Set Folder Import Presets popup throw a NullReferenceException on each repaint, Save Import Preset says its asset is gone, Find Null References, Find scripts that reference this and Broken References are empty, Extract Animation's Configure loses its link, and Large Files would list 0 files (from code). Recommended fix: as in 293, or reopen only windows that can start empty.

**Review:** Decision needed: with 293.

**296.** (D, L) `Utilities/RefreshScripts.cs`: Find Unused Assets, the Avatar Migration report and the Blendshape Sync job popup don't come back but are counted as reopened. Recommended fix: as in 293, or count a window only if it still exists on the next update.

**Review:** Decision needed: with 293.

**297.** (D) `Utilities/RefreshScripts.cs`: work in the windows is lost without a question: Menu Mockup's blocks and file name, Avatar Migration's source, the Clean Animation Keys whitelist, IconCap's preset name; the Main Menu and Constraint Tools return on their first tab. Recommended fix: as in 293, or ask first.

**Review:** Decision needed: with 293.

**298.** (U) `Utilities/RefreshScripts.cs`: docked windows, tabs and popups return as separate floating windows; one hidden behind a tab then covers it, and a maximised one fills the screen. Recommended fix: as in 293, or dock them again and use ShowUtility for popups.

**Review:** Decision needed: with 293.

**299.** (U) `Utilities/RefreshScripts.cs`: each run makes normal windows 1 px higher; only the last window keeps its name in the desktop's title bar; focus, stacking order and a window's own icon are lost. Recommended fix: as in 293, or restore size, order, focus and icon.

**Review:** Decision needed: with 293.

**300.** (Z) `Utilities/RefreshScripts.cs`: undo steps of the closed windows stay, so the first Ctrl+Z presses do nothing. Recommended fix: as in 293, or Undo.ClearUndo before Close.

**Review:** Decision needed: with 293.

**302.** (U) `UI/RiryToolsMainMenu.cs`: the Refresh Scripts button has no tooltip, and nothing says that it closes windows with unsaved work. Recommended fix: a tooltip with what the tool does after 293 is decided.

**Review:** Decision needed: text depends on 293.

## Find Null References

**311.** (R) `Debug/FindNullReferences.cs`: objects whose prefab asset was deleted, [SerializeReference] data whose class is gone, and empty [SerializeReference] fields in lists and nested classes aren't found. Recommended fix: use Unity's own checks (PrefabUtility, SerializationUtility) and walk the properties.

**Review:** Significant rework: the scan walks all properties.

## Find scripts that reference this

**318.** (R) `Components/AvatarRoot.cs`: without a descriptor, an Animator inside another one (a prop) counts as the avatar root, so references above it are missed. Recommended fix: without a descriptor, take the topmost Animator.

**Review:** Regression risk: the avatar root is shared by six tools.

## Find Unused Assets

**325.** (D) `Utilities/FindUnusedAssetsScan.cs`: files in use are listed as unused, so Delete all can remove them: files only the Project Settings use (build scenes, icon, cursor, preloaded assets, default presets), files loaded by name or path (Resources, StreamingAssets, link.xml, csc.rsp, .compute, AssetBundle names, lilToon's .lilblock, a package's package.json), VRCFury entries that hold only the GUID as text, and pictures in a folder a Sprite Atlas packs. Recommended fix: read the GUIDs in ProjectSettings as text, never list these kinds of file, count everything in a referenced folder as used, and say in the popup what can't be recognised.

**Review:** Significant rework: several new sources of use have to be read.

**337.** (U, D) `UI/Utilities/FindUnusedAssetsWindow.cs`: single files can't be left out, though the avatar's own scene and main prefab are listed when nothing references them; the list's height is fixed; long paths scroll sideways; rows can't be reached by keyboard; 5000 rows take up to 0.7 s per draw; popups pile up. Recommended fix: a tick per row, a list that grows and draws only what shows, paths cut at the front, and one window.

**Review:** Significant rework: a new list with a tick per row.

## Stop Auto Game

**355.** (U, R) `Utilities/StopAutoGame.cs`: after Play Mode starts the focus often goes to the wrong window: `EditorWindow.hasFocus` is true for the front tab of every dock and every floating window, all are focused, and the last one wins (from the Inspector or the Game view to the Scene view, from the Scene view to an open Profiler). Recommended fix for 355, 356 and 358 to 360: on ExitingEditMode save `EditorWindow.focusedWindow` and the front tabs; on EnteredPlayMode, in delayCall, stop unless a Game view has the focus and isn't set to Play Maximized; bring covered tabs back with ShowTab and focus only the saved window.

**Review:** Significant rework: the focus handling is replaced.

**356.** (U) `Utilities/StopAutoGame.cs`: with Unity's own Play Unfocused the tool moves focus that Unity would have left alone, and brings Unity in front of another application. Recommended fix: as in 355.

**Review:** Significant rework: with 355.

**357.** (D, U) `Utilities/StopAutoGame.cs`: Game views that Play Mode didn't open are closed: one the user opens during Play Mode, and the user's own when the saved answer is from an earlier run. Recommended fix: save the ID of the one new Game view and close only that; erase the key at the end and when the tool is turned off.

**Review:** Significant rework: with 355.

**358.** (U) `Utilities/StopAutoGame.cs`: a click in the first 0.2 to 0.5 s of Play Mode is taken back. Recommended fix: as in 355.

**Review:** Significant rework: with 355.

**359.** (U, R) `Utilities/StopAutoGame.cs`: the 100 ms delay was 0.17 to 1.02 s in 101 runs, and the Game view shows meanwhile. Recommended fix: as in 355.

**Review:** Significant rework: with 355.

**360.** (U) `Utilities/StopAutoGame.cs`: with Play Maximized the tool does nothing or focuses a floating window. Recommended fix: as in 355.

**Review:** Significant rework: with 355.

**361.** (U) `Utilities/StopAutoGame.cs`: the Game view Play Mode opened stays when Unity is closed during Play Mode, or when the tool or Stop all tool scripts is switched during Play Mode. Recommended fix: clean up at the next start, or mention Unity's own preference Create Game View On Play, which avoids opening one.

**Review:** Decision needed: clean up at the next start, or point to Unity's own preference?

**362.** (U) `Utilities/StopAutoGame.cs`: a popup shown with ShowPopup loses the focus and closes. Recommended fix: as in 355.

**Review:** Significant rework: with 355.

## Script Load Guard

**366.** (D) `Debug/ScriptLoadGuard.cs`: when the script that breaks the load throws in `sceneOpened` or `delayCall`, the guard's own check never runs, and the next save overwrites the file. Recommended fix: note the path in `sceneOpening`, and check it in `EditorApplication.update` until it is done.

**Review:** Regression risk: a wrong check blocks saving of good files.

**367.** (D) `Debug/ScriptLoadGuard.cs`: losses at the start of Unity, after a script reload and after Play Mode aren't noticed. Recommended fix: check the open files after each reload and on EnteredEditMode.

**Review:** Regression risk: as 366.

**368.** (D) `Debug/ScriptLoadGuard.cs`, `Debug/ScriptLoadGuardSaveBlocker.cs`: a save before the check overwrites the file unnoticed (Prefab Auto Save, a script that opens and saves at once). Recommended fix: count the file in `sceneOpening`, and check in the save blocker when a file not yet checked is saved.

**Review:** Regression risk: as 366.

**369.** (D) `Debug/ScriptLoadGuard.cs`: prefab instances hide the loss: the file counts one for each, but all their children count as loaded, so a scene can lose all its own objects without an alarm. Recommended fix: count the loaded objects the same way as the file.

**Review:** Regression risk: as 366.

**370.** (U) `UI/Debug/ScriptLoadGuardFailureWindow.cs`: "Remove or update the script (or its package), then reload" can't work, since Unity doesn't compile while the window is open. Recommended fix: a button that closes the scene, refreshes and opens it again after compiling, or a text that says to open an empty scene first.

**Review:** Decision needed: a new button, or only a better text?

**373.** (D) `Debug/ScriptLoadGuardSaveBlocker.cs`, `Debug/ScriptLoadGuard.cs`: the block hangs on the path: Save As over another good scene is allowed, and renaming the file loses the block. Recommended fix: use the GUID, and refuse to save a blocked scene to any path.

**Review:** Regression risk: refuses more saves than now.

**375.** (U) `UI/Debug/ScriptLoadGuardFailureWindow.cs`: on Linux the window stays unpainted until the mouse moves over it, while Unity's menus don't answer. No sure fix found.

**Review:** Decision needed: no sure fix found.

## Stop all tool scripts

**377.** (D, S) `Components/StopAllToolScripts.cs`: says "stopped" while every hook still runs when Unity can't reload scripts: with a compile error until it is fixed, and in Play Mode with Recompile After Finished Playing until it ends (AutoSync still commits, FTEmulator keeps its ports open). Turned off with a compile error, it says the scripts run again while almost none do. Hooks check the switch only when they are installed. Recommended fix: check it inside the handlers and stop running tools by an event; at the least, log that it takes effect later.

**Review:** Significant rework: the switch is checked in every handler.

**383.** (U) `Components/StopAllToolScripts.cs`, `AutoSync/AutoSync.cs`: scenes and prefabs saved while stopped aren't committed until saved again, and files imported meanwhile never get their folder presets. Recommended fix: AutoSync commits what changed when the switch is turned off; the page says it for imports.

**Review:** Decision needed: should AutoSync commit when the switch is turned off?

## Invert Global Position

**387.** (D, R) `Utilities/InvertGlobalPosition.cs`: an object that isn't symmetric along its own x axis points the wrong way on the other side (a pen whose length is its local x). Recommended fix: turn an object whose mesh is symmetric across y or z but not x by 180 degrees, or offer it in the dialog.

**Review:** Decision needed: turn such objects by itself, offer it, or only document it?

**390.** (D, U) `Utilities/InvertGlobalPosition.cs`, `Components/AvatarRoot.cs`: objects under bones outside the humanoid map (ears, shoulder pads) are mirrored but not offered the other side's bone; under palm and twist bones the wrong one is offered; with the Animator on a child of the descriptor nothing is offered; without a descriptor a prop with its own Animator is taken for the avatar. Recommended fix: look for the counterpart by name or mirrored position first, then use the humanoid map.

**Review:** Regression risk: the avatar root is shared by six tools, and the bone lookup is replaced.
