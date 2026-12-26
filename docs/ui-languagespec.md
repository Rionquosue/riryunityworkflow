# UI language spec

Where the text of every UI element is written, for translating the UI. Source
paths are relative to `com.riry.rirytools/Editor/`, except those starting with
`com.riry.ftemulator/` (FTEmulator's own package). Each file lists only the
lines that write UI text, grouped by method, with the kind of text and its line
numbers on `betastaging`. Line numbers drift as files change; method names
don't.

## Kinds of text

1. **Menu entries:** `[MenuItem]` paths, and the `const string` menu paths at
   the top of `UI/RiryToolsMenuBar.cs` and `UI/RiryToolsRightClickMenu.cs`.
   Unity reads them when scripts compile, so a language change needs a script
   reload.
2. **Window titles, tabs and toolbars, labels, field labels, buttons, toggles,
   foldouts, help boxes, tooltips, context menu items, dialogs, progress bars,
   notifications:** text written in the UI call itself.
3. **Text shown through a variable:** text written here and handed to a UI call
   elsewhere: `Title` and `DisplayName` constants, status and error messages,
   validation messages, Menu Tools scan notes and plan errors, and exception
   messages a window shows.

Not listed: UI calls whose text is only a variable, a symbol (`x`, `▾`, `≡`,
`›`) or runtime data (names, paths, values); `RiryLog` and `Debug.Log` messages;
settings keys, file contents and other strings the user never sees as UI.

## Main Menu and menus

### `UI/Components/RiryToolGUI.cs`

| Method | Text |
|---|---|
| `Stopped` | Help boxes (1, line 17) |

### `UI/RiryToolsMainMenu.cs`

| Method | Text |
|---|---|
| `RiryToolsMainMenu` | Tabs and toolbars (4, lines 29-43: ToolsTabs with `RiryLog.PhysBoneOverview`, AnimatorTabs with `AnimationPathRepair.Title`) |
| `Open` | Window titles (1, line 101) |
| `OnGUI` | Buttons (1, line 107) |
| `DrawTab` | Toggles (3, lines 183-273), Help boxes (6, lines 185-240: PhysBone and Contact Overview's VRCSDK notice, line 198), Buttons (14, lines 234-261: PopUp Tools' labels passed to `PopUpButton`; Pipeline Manager Detach and Re-attach from `PipelineManagerAttach`'s titles, lines 251-252) |
| `DrawStopToggle` | Toggles (1, line 115) |
| `DrawDocumentationLink` | Buttons (1, line 156) |

### `UI/RiryToolsMenuBar.cs`

| Method | Text |
|---|---|
| `attributes and constants` | Menu entries (45, lines 25-80: paths built from `GeneralTools`, `PopUpTools`, `ConstraintTool`, `PipelineManagerAttach`'s titles, `AnimationPathRepair.Title` and `RiryLog.PhysBoneOverview`) |
| `VrcSdkMissing` | Dialogs (1, line 303) |
| `FTEmulatorUnavailable` | Text shown through a variable (1, line 368), Dialogs (1, line 376) |
| `FTEmulatorToolsItem` | Dialogs (1, line 376) |

### `UI/RiryToolsRightClickMenu.cs`

| Method | Text |
|---|---|
| `attributes and constants` | Menu entries (25, lines 28-59: paths built from `GeneralToolsAssets`, `GeneralToolsHierarchy`, `AnimationPathRepair.Title` and `RiryLog.PhysBoneOverview`) |

### `Components/StopAllToolScripts.cs`

| Method | Text |
|---|---|
| `StopAllToolScripts` | Text shown through a variable (1, line 17) |

## Animator Tools: Clean Animation Keys

### `UI/AnimatorTools/CleanAnimationKeysButton.cs`

| Method | Text |
|---|---|
| `InstallButton` | Tooltips (1, line 84) |

### `UI/AnimatorTools/CleanAnimationKeysWhitelistWindow.cs`

| Method | Text |
|---|---|
| `OnGUI` | Help boxes (1, line 64), Buttons (1, line 76) |
| `Open` | Window titles (1, line 26) |

### `UI/AnimatorTools/CleanAnimationKeysWindow.cs`

| Method | Text |
|---|---|
| `OnGUI` | Labels (3, lines 211-222), Toggles (4, lines 227-233), Buttons (1, line 245), Help boxes (1, line 218) |
| `DrawPreview` | Labels (1, line 264) |
| `DrawAnimations` | Buttons (1, line 318) |
| `DrawWhitelist` | Buttons (1, line 375) |
| `Clean` | Dialogs (2, lines 458-476), Text shown through a variable (1, line 451) |

### `AnimatorTools/CleanAnimationKeys.cs`

| Method | Text |
|---|---|
| `CleanAnimationKeys` | Text shown through a variable (1, line 17) |
| `Clean` | Text shown through a variable (1, line 144) |
| `TryValidateEditableClip` | Text shown through a variable (3, lines 309-324) |
| `TryRemoveBindings` | Text shown through a variable (1, line 403) |

## Animator Tools: Controller Cleaner

### `UI/Components/AssetCleanupResults.cs` (shared with Material Cleaner)

| Method | Text |
|---|---|
| `Sources` | Buttons (1, line 26: Scan) |
| `Results` | Labels (2, lines 50-70: the summary line, wrapped; "Clean" or "n unused"), Buttons (2, lines 53-73: Clean all, Clean; each row's asset path is cut from the start to fit, keeping the file name, with the tooltip the window gives, else the full path) |

### `UI/AnimatorTools/ControllerCleanerWindow.cs`

| Method | Text |
|---|---|
| `ControllerCleanerWindow` | Text shown through a variable (1, line 16) |
| `OnGUI` | Text passed to `AssetCleanupResults` (field label, 2 button labels, the summary line; lines 55-61) |
| `Scan` | Console lines (1, line 81: Scanned, with the count of controllers with unused sub-assets) |
| `Clean` | Dialogs (1, line 97), Console lines (2, lines 94-100: nothing to remove, cancelled) |

## Animator Tools: Find and Replace

### `VRChat/UI/AnimatorTools/BehaviourFindReplaceWindow.cs`

| Method | Text |
|---|---|
| `OpenPopup` | Window titles (1, line 51) |
| `OnGUI` | Field labels (5, lines 96-143), Buttons (2, lines 115-134), Help boxes (3, lines 128-154), Labels (4, lines 139-162) |
| `DrawMap` | Field labels (1, line 174), Labels (1, line 185: filled in from the search, drivers take Replace with until changed) |
| `Apply` | Dialogs (2, lines 276-291), Console lines (2, lines 282-294: Apply cancelled) |
| `Search` | Console lines (2, lines 222-240: Search not run (invalid pattern), Searched) |
| `ApplyToChild` | Dialogs (2, lines 355-367), Console lines (6, lines 325-380: nothing to change so no child prefab, changed and files made, swapped, left on the main prefab) |
| `TryApply` | Dialogs (1, line 253) |

### `VRChat/AnimatorTools/BehaviourFindReplaceChildPrefab.cs`

| Method | Text |
|---|---|
| `Make` | Text shown through a variable (3, lines 70-111) |
| `Remap` | Text shown through a variable (1, line 136) |

## Animator Tools: Animation Path Repair

### `UI/AnimatorTools/AnimationPathRepairWindow.cs`

| Method | Text |
|---|---|
| `Show` | Window titles (1, from `AnimationPathRepair.Title`) |
| `OnGUI` | Field labels (1, line 111, with a tooltip), Buttons (4, lines 113-164: Use selection, Clear (with a tooltip), Scan, Repair n path(s)), Labels (4, lines 131-156: the chosen clips (names in the tooltip), the controllers line, the summary), Help boxes (4, lines 142-154) |
| `DrawRow` | Labels (2, lines 179-182: path and clip count (clip names in the tooltip), where its paths start (in full in its tooltip)), Popups (1, line 189: Move to, "Leave as is", "Other: …", line 125-128), Field labels (2, lines 189-192, with tooltips), Help boxes (2, lines 197-199) |
| `Scan` | Console lines (1, line 248: Scanned, with the counts) |
| `Repair` | Console lines (2, lines 255-257: Moved, or that nothing was moved) |

### `AnimatorTools/AnimationPathRepair.cs`

| Method | Text |
|---|---|
| `AnimationPathRepair` | Text shown through a variable (2, lines 14-15: the tool's name, the Undo name) |

### `AnimatorTools/AnimationPathRepairScan.cs`

| Method | Text |
|---|---|
| `FromAvatar`, `FromClips`, `AddVrcfury`, `AddMergeAnimators` | Text shown through a variable (4, lines 49-186: each root's label, "Avatar: ", "Chosen clips", "VRCFury: ", "Modular Avatar: ") |

## Animator Tools: Extract Animations

### `UI/ImportPresets/ImportPresetExtractAnimationWindow.cs`

| Method | Text |
|---|---|
| `OnGUI` | Field labels (2, lines 149-176), Toggles (1, line 183), Buttons (3, lines 179-219), Labels (1, line 194), Help boxes (1, line 163) |
| `SettingsChanged` | Dialogs (1, line 270) |
| `AskReplace` | Dialogs (1, line 282) |
| `Extract` | Dialogs (1, line 298) |

### `ImportPresets/ImportPresetAnimations.cs`

| Method | Text |
|---|---|
| `Extraction.Log` | Console lines (1, lines 154-155: Extracted, with the cleaning, not undoable) |
| `Extract` | Dialogs (1, line 471) |
| `ExtractClips` | Text shown through a variable (1, line 331) |

## Prefab reparent prompt (Attach To and Invert Global Position)

### `UI/Components/PrefabReparentPrompt.cs`

| Method | Text |
|---|---|
| `Ask` | Dialogs (2, lines 31-37: "Move in hierarchy?" and "Unpack prefabs?") |

## Attach To

### `UI/Utilities/AttachToWindow.cs`

| Method | Text |
|---|---|
| `OnGUI` | Field labels (2, lines 43-98), Help boxes (3, lines 49-65), Buttons (1, line 85) |

### `UI/Utilities/AttachToPrompts.cs`

| Method | Text |
|---|---|
| `Attach` | Dialogs (1, line 22), Dialog text passed to `PrefabReparentPrompt.Ask` (1, line 33), Console lines (3, lines 21-42: nothing attached, snapped but not moved, snapped and moved) |

### `Utilities/AttachTo.cs`

| Method | Text |
|---|---|
| `AddBone` | Console lines (1, line 63: added to the bone list, not undoable) |
| `RemoveBone` | Console lines (1, line 71: removed from the bone list, not undoable) |

## Find scripts that reference this

### `UI/Utilities/FindReferencingScriptsWindow.cs`

| Method | Text |
|---|---|
| `Open` | Window titles (1, line 24, `FindReferencingScripts.Title`), Console lines (1, line 26: what was looked for, with each object's count) |
| `OnGUI` | Labels (2, lines 57-60), Links (1, lines 68-70: each result, with a tooltip), Help boxes (1, line 45), Buttons (1, line 49) |

### `Utilities/FindReferencingScripts.cs`

| Method | Text |
|---|---|
| `Title` | Text shown through a variable (1, line 15: the menu entry and the popup's title) |

## Find Unused Assets

### `UI/Utilities/FindUnusedAssetsWindow.cs`

| Method | Text |
|---|---|
| `Open` | Window titles (1, line 75, `FindUnusedAssets.Title`), Console lines (2, lines 70-73: scan cancelled, Scanned with the counts) |
| `OnGUI` | Labels (2, lines 98-103), Links (1, lines 106-110: each asset, with a tooltip), Field labels (1, line 123), Tooltips (1, lines 123-124), Help boxes (1, line 83), Buttons (5, lines 86-140) |
| `MoveAll` | Dialogs (1, line 166), Progress bars (1, line 176) |
| `DeleteAll` | Dialogs (1, line 194) |
| `Report` | Console lines (2, lines 220-223), Dialogs (1, line 224) |
| `SaveFirst` | Text shown through a variable (1, line 39), Dialogs (2, lines 42-45) |
| `StillTheSame` | Dialogs (1, line 158) |

### `Utilities/FindUnusedAssets.cs`

| Method | Text |
|---|---|
| `Title` | Text shown through a variable (1, line 14: the menu entry and the popup's title) |
| `DefaultTarget` | Text shown through a variable (1, line 17: the Move to field's starting value) |

### `Utilities/FindUnusedAssetsApply.cs`

| Method | Text |
|---|---|
| `TargetError` | Text shown through a variable (3, lines 116-120: the Move to warning) |

## Invert Global Position

### `UI/Utilities/InvertGlobalPositionPrompts.cs`

| Method | Text |
|---|---|
| `Run` | Dialogs (2, lines 21-30), Dialog text passed to `PrefabReparentPrompt.Ask` (1, line 52), Console lines (5, lines 20-72: nothing mirrored, mirrored but not moved, mirrored) |

### `Utilities/InvertGlobalPosition.cs`

| Method | Text |
|---|---|
| `UndoName` | Text shown through a variable (1, line 17: the dialogs' title and the menu entry) |

## AutoSync

### `UI/AutoSync/AutoSyncConflictNotice.cs`

| Method | Text |
|---|---|
| `Show` | Dialogs (1, line 18) |

### `UI/AutoSync/AutoSyncGitConfigureWindow.UI.cs`

| Method | Text |
|---|---|
| `Open` | Text shown through a variable (1, line 18) |
| `OnGUI` | Labels (3, lines 28-57), Field labels (7, lines 33-85), Buttons (2, lines 67-111), Help boxes (1, line 106), Console lines (1, line 47: Commit title set) |
| `SaveButton` | Buttons (1, line 119), Dialogs (1, line 123), Console lines (2, lines 125-129: not replaced, saved, not undoable) |

### `UI/AutoSync/AutoSyncGitConfigureWindow.cs`

| Method | Text |
|---|---|
| `SwitchBranch` | Console lines (2, lines 140-149: not switched when the scene save is cancelled, switched and how many scenes were reopened from disk) |
| `SelectRemote` | Console lines (1, line 175) |
| `Apply` | Console lines (1, line 186: nothing to apply) |
| `SaveRemote` | Console lines (1, line 204: remote added or its URL changed, not undoable) |

### `UI/AutoSync/AutoSyncGitLargeFilesWindow.cs`

| Method | Text |
|---|---|
| `Ok` | Console lines (2, lines 42-44: added to .gitignore, not undoable; nothing marked) |

### `UI/AutoSync/AutoSyncGitLargeFilesWindow.UI.cs`

| Method | Text |
|---|---|
| `OnGUI` | Labels (1, line 22), Buttons (1, line 43) |

### `AutoSync/AutoSync.cs`

| Method | Text |
|---|---|
| `CommitNow` | Text shown through a variable (1, line 132) |
| `LargeFileNotice` | Dialogs (1, line 227) |

### `AutoSync/AutoSyncGitActions.cs`

| Method | Text |
|---|---|
| `Guard` | Dialogs (4, lines 35-131) |
| `EnsureTemplates` | Dialogs (1, line 74) |
| `CopyTemplate` | Dialogs (1, line 101), Console lines (4, lines 93-109: already matches, kept, not replaced, written and not undoable) |

### `AutoSync/AutoSyncGitLargeFiles.cs`

| Method | Text |
|---|---|
| `Ignore` | Text shown through a variable (2, lines 65-72) |

### `AutoSync/AutoSyncGitLfs.cs`

| Method | Text |
|---|---|
| `Enable` | Text shown through a variable (1, line 23) |

### `AutoSync/AutoSyncGitTemplates.cs`

| Method | Text |
|---|---|
| `Download` | Progress bars (1, line 118), Text shown through a variable (1, line 131) |

### `AutoSync/AutoSyncJob.cs`

| Method | Text |
|---|---|
| `Open` | Text shown through a variable (2, lines 85-88) |

## Avatar Migration Assistant

### `UI/Components/AssetFolderPanel.cs` (shared with Extract Animations)

| Method | Text |
|---|---|
| `Choose` | Dialogs (1, line 23) |

### `UI/AvatarMigrator/AvatarMigratorMatchWindow.cs`

| Method | Text |
|---|---|
| `AvatarMigratorMatchWindow` | Text shown through a variable (1, line 21) |
| `OnGUI` | Labels (5, lines 132-139), Notifications (1, line 179), Help boxes (1, line 186), Buttons (2, lines 191-194) |

### `UI/AvatarMigrator/AvatarMigratorPreFlightWindow.cs`

| Method | Text |
|---|---|
| `Run` | Window titles (1, line 41) |
| `Test` | Text shown through a variable (3, lines 72-135) |
| `OnGUI` | Labels (2, lines 250-256), Tabs and toolbars (1, line 262), Buttons (2, lines 270-271) |

### `UI/AvatarMigrator/AvatarMigratorRunReportWindow.cs`

| Method | Text |
|---|---|
| `Open` | Console lines (1, line 16: the report's text; a Retarget animations run's summary counts only its files), Window titles (1, line 18) |
| `OnGUI` | Buttons (1, line 46) |

### `UI/AvatarMigrator/AvatarMigratorSdkNoticeWindow.cs`

| Method | Text |
|---|---|
| `OnGUI` | Toggles (1, line 39), Buttons (1, line 41) |

### `UI/AvatarMigrator/AvatarMigratorWindow.cs`

| Method | Text |
|---|---|
| `AvatarMigratorWindow` | Text shown through a variable (2, lines 25-28) |
| `OnGUI` | Buttons (2, lines 150-151) |
| `DrawMatching` | Foldouts (1, line 161), Field labels (1, line 164), Toggles (1, line 167) |
| `DrawCopy` | Foldouts (1, line 175), Labels (1, line 178) |
| `DrawType` | Toggles (19, lines 238-271), Field labels (1, line 241) |
| `DrawIgnore` | Foldouts (1, line 280), Notifications (1, line 290), Toggles (1, line 301) |
| `DrawAnimations` | Foldouts (1, line 308), Labels (2, lines 313-331), Buttons (2, lines 315-344), Toggles (1, line 335), Console lines (2, lines 322-324: Browse set or left the migrated folder) |
| `Problem` | Text shown through a variable (2, lines 367-369) |
| `ShowStep` | Progress bars (1, line 486: each run step's name) |
| `Stop` | Console lines (1, line 500: a run that stopped before changing anything: Cancelled, Aborted, or no migrated folder) |

### `AvatarMigrator/AvatarMigratorCopyRun.UpgradeConstraints.cs`

| Method | Text |
|---|---|
| `ConvertOnCopy` | Text shown through a variable (1, line 118) |

### `AvatarMigrator/AvatarMigratorCopyTypes.cs`

| Method | Text |
|---|---|
| `CopyTemplateIfMissing` | Text shown through a variable (1, line 155) |

## Blendshape Sync

### `UI/BlendshapeSync/BlendshapeSyncJobList.cs`

| Method | Text |
|---|---|
| `Draw` | Help boxes (1, line 17), Tooltips (1, line 35), Buttons (5, lines 42-60), Dialogs (1, line 51) |

### `UI/BlendshapeSync/BlendshapeSyncJobWindow.cs`

| Method | Text |
|---|---|
| `Open` | Window titles (1, line 27) |

### `UI/BlendshapeSync/BlendshapeSyncWindow.UI.cs`

| Method | Text |
|---|---|
| `Draw` | Help boxes (2, lines 19-115), Field labels (1, line 26), Labels (1, line 47), Buttons (3, lines 68-109), Foldouts (1, line 70), Toggles (1, line 85), Tooltips (1, line 92) |
| `DrawManualLinks` | Labels (2, lines 141-147) |

### `UI/BlendshapeSync/BlendshapeSyncWindow.cs`

| Method | Text |
|---|---|
| `AskCaseSensitive` | Dialogs (1, line 19) |

### `BlendshapeSync/BlendshapeSyncJob.cs`

| Method | Text |
|---|---|
| `NeedsMeshes` (constant) | Text shown through a variable (1, line 84) |
| `OnUndoRedo` | Text shown through a variable (1, line 144) |
| `DisplayName` | Text shown through a variable (1, line 274: the default job name) |
| `Auto` | Console lines (1, line 325: automatic sync on or off) |
| `Result` | Text shown through a variable (1, line 419: Ready, before the first pass) |

### `BlendshapeSync/BlendshapeSyncJobs.cs`

| Method | Text |
|---|---|
| `Add` / `Remove` | Console lines (2, lines 73-81: Job added, Job removed) |

### `BlendshapeSync/BlendshapeSyncJob.Checks.cs`

| Method | Text |
|---|---|
| `CanAssign` | Text shown through a variable (2, lines 22-26) |
| `LoopError` | Text shown through a variable (1, line 58) |
| `RendererError` | Text shown through a variable (5, lines 86-93) |

### `BlendshapeSync/BlendshapeSyncJob.Plan.cs`

| Method | Text |
|---|---|
| `BuildPlan` | Text shown through a variable (6, lines 45-95) |

### `BlendshapeSync/BlendshapeSyncJob.Sync.cs`

| Method | Text |
|---|---|
| `Sync` | Text shown through a variable (3, lines 47-92), Console lines (1, line 86: the result of Sync Now) |
| `RestoreOriginals` | Text shown through a variable (2, lines 184-191), Console lines (1, line 187) |

### `Components/BlendshapeNameMatch.cs`

| Method | Text |
|---|---|
| `TryBuildLinks` | Text shown through a variable (5, lines 48-85) |

## Constraint Tools

### `VRChat/ConstraintTools/ConstraintTrain/ConstraintTrainApply.cs`

| Method | Text |
|---|---|
| `GenerationError` | Text shown through a variable (2, lines 23-25) |
| `GenerateChain` | Text shown through a variable (2, lines 35-41) |
| `ConstraintsToReplace` | Text shown through a variable (2, lines 66-79) |
| `SetUpConstraints` | Text shown through a variable (1, line 133) |
| `ClipError` | Text shown through a variable (1, line 164) |

### `VRChat/ConstraintTools/ConstraintBezier/ConstraintBezierRig.cs`

| Method | Text |
|---|---|
| `ChainError` | Text shown through a variable (4, lines 46-53) |
| `Generate` | Text shown through a variable (2, lines 101-209) |
| `PlanRemove` | Text shown through a variable (2, lines 395-421) |
| `Remove` | Text shown through a variable (1, line 442) |

### `VRChat/UI/Components/ConstraintChainSummary.cs`

| Method | Text |
|---|---|
| `Draw` | Labels (1, line 26) |

### `VRChat/UI/ConstraintTools/ConstraintBezierWindow.UI.cs`

| Method | Text |
|---|---|
| `OnGUI` | Help boxes (1, line 22) |
| `DrawChain` | Labels (1, line 41), Tooltips (2, lines 43-45) |
| `DrawOptions` | Labels (1, line 52), Tooltips (5, lines 54-69) |
| `DrawRig` | Labels (3, lines 75-92), Buttons (2, lines 100-104) |

### `VRChat/UI/ConstraintTools/ConstraintBezierWindow.cs`

| Method | Text |
|---|---|
| `RemoveRig` | Dialogs (1, line 89), Text shown through a variable (1, line 93) |

### `VRChat/UI/ConstraintTools/ConstraintToolWindow.cs`

| Method | Text |
|---|---|
| `ConstraintToolWindow` | Text shown through a variable (1, line 15), Tabs and toolbars (1, line 16) |

### `VRChat/UI/ConstraintTools/ConstraintTrainWindow.UI.cs`

| Method | Text |
|---|---|
| `OnGUI` | Help boxes (1, line 24) |
| `DrawRealChain` | Labels (1, line 45), Field labels (2, lines 46-47), Tooltips (1, line 51) |
| `DrawTargets` | Labels (1, line 61), Field labels (1, line 62), Tooltips (3, lines 71-84), Buttons (1, line 111) |
| `DrawChainRow` | Buttons (1, line 125) |
| `DrawTiming` | Labels (1, line 135), Tooltips (2, lines 139-147), Buttons (1, line 141) |
| `DrawPrefabSave` | Help boxes (2, lines 188-193), Buttons (2, lines 190-196) |
| `DrawOutput` | Labels (1, line 201), Tooltips (1, line 203), Buttons (2, lines 207-208) |

### `VRChat/UI/ConstraintTools/ConstraintTrainWindow.cs`

| Method | Text |
|---|---|
| `SaveToPrefab` | Text shown through a variable (4, lines 115-143), Dialogs (2, lines 118-132) |
| `GenerateMissing` | Text shown through a variable (1, line 176) |
| `TryGather` | Text shown through a variable (4, lines 193-250) |
| `SetUpConstraints` | Dialogs (1, line 304) |
| `BuildAnimation` | Dialogs (1, line 338), Text shown through a variable (1, line 343) |

### `VRChat/UI/ConstraintTools/InsertablePropWindow.UI.cs`

| Method | Text |
|---|---|
| `OnGUI` | Help boxes (1, line 25) |
| `DrawPair` | Labels (1, line 47), Tooltips (3, lines 49-54) |
| `DrawOptions` | Labels (1, line 59), Field labels (1, line 60), Tooltips (6, lines 69-84) |
| `DrawAnimator` | Labels (2, lines 91-110), Tooltips (2, lines 95-102), Buttons (2, lines 97-104) |
| `DrawHandles` | Labels (2, lines 118-135), Help boxes (1, line 122), Buttons (1, line 132) |
| `DrawGenerate` | Labels (1, line 144), Buttons (1, line 153) |

### `VRChat/UI/ConstraintTools/InsertablePropWindow.cs`

| Method | Text |
|---|---|
| `GenerateError` | Text shown through a variable (9, lines 93-106) |
| `Generate` | Text shown through a variable (4, lines 122-154), Dialogs (1, line 128) |
| `RemovePair` | Text shown through a variable (2, lines 167-187), Dialogs (1, line 173) |
| `NewController` | Text shown through a variable (1, line 208) |
| `NewParameters` | Text shown through a variable (1, line 221) |

### `VRChat/Components/ConstraintToolChains.cs`

| Method | Text |
|---|---|
| `TryCollectChain` | Text shown through a variable (2, lines 24-29) |

### `VRChat/ConstraintTools/ConstraintTrain/ConstraintTrainChains.cs`

| Method | Text |
|---|---|
| `TryFollowChain` | Text shown through a variable (2, lines 32-44) |
| `AnimationPathError` | Text shown through a variable (2, lines 115-120) |

### `VRChat/ConstraintTools/ConstraintTrain/ConstraintTrainPlanner.cs`

| Method | Text |
|---|---|
| `Validate` | Text shown through a variable (5, lines 88-99) |

### `VRChat/ConstraintTools/ConstraintTrain/ConstraintTrainPrefabs.cs`

| Method | Text |
|---|---|
| `SaveAsRootVariant` | Text shown through a variable (1, line 161) |

### `VRChat/ConstraintTools/InsertableProp/InsertablePropRig.cs`

| Method | Text |
|---|---|
| `AvatarError` | Text shown through a variable (2, lines 330-334) |

### `VRChat/UI/ConstraintTools/TiltDetectorWindow.cs`

| Method | Text |
|---|---|
| `TiltDetectorWindow` | Text shown through a variable (2, lines 15-16: Flat plane and Space choices) |
| `OnGUI` | Help boxes (1, line 78), Labels (3, lines 82-115: the Parameters heading reads Parameters of a further build after a build), Field labels (5, lines 88-96, with tooltips), Buttons (1, line 121) |
| `Build` | Text shown through a variable (2, lines 137-145: Created, with the built parameters; Build failed), Console lines (2, lines 140-146) |

### `VRChat/ConstraintTools/TiltDetector/TiltDetectorBuilder.cs`

| Method | Text |
|---|---|
| `Problem` | Text shown through a variable (7, lines 62-69) |

## PhysBone and Contact Overview

### `VRChat/UI/AvatarComponents/PhysBoneOverviewWindow.cs`

| Method | Text |
|---|---|
| `Open` | Window titles (1, from `PhysBoneOverview.Title`) |
| `OnGUI` | Field labels (1, line 51, with a tooltip), Buttons (3, lines 52-79: Use selection, Scan / Rescan, Remove empty and duplicate collider entries (with a tooltip)), Help boxes (1, line 65), Console lines (1, line 84) |
| `DrawPlatform` | Labels (2, lines 92-103: each count and rank, every rank's limit in the tooltip) |
| `Rank` | Text shown through a variable (1, line 112) |
| `DrawBones` / `DrawColliders` / `DrawContacts` | Foldouts (3, lines 117-141), Labels (3, lines 121-146: each row's text) |
| `Row` | Buttons (1, line 158) |
| `Scan` | Console lines (1, line 172: Scanned, with the counts) |

### `VRChat/AvatarComponents/PhysBoneOverview.cs`

| Method | Text |
|---|---|
| `PhysBoneOverview` | Text shown through a variable (2, lines 17-18: the tool's name from `RiryLog.PhysBoneOverview`, the Undo name) |

### `VRChat/AvatarComponents/PhysBoneOverviewScan.cs`

| Method | Text |
|---|---|
| `Categories` | Text shown through a variable (5, lines 23-27: the count labels) |

## FTEmulator

### `com.riry.ftemulator/Editor/FTEmulator/FBTEmulation/FBTEmulation.cs`

| Method | Text |
|---|---|
| `FBTEmulation` | Text shown through a variable (1, line 21: the sub-tab name) |
| `SolverName` | Text shown through a variable (2, line 54: the Solver row without a running solver) |
| `LoadTrack` | Text shown through a variable (1, line 72: the read error, shown under Read body track) |
| `Start` | Text shown through a variable (5, lines 91-107: why Start FBT emulation did not start) |

### `com.riry.ftemulator/Editor/FTEmulator/FBTEmulation/FBTEmulationBinding.cs`

| Method | Text |
|---|---|
| `SetBone` | Text shown through a variable (1, line 134: the Undo name) |
| `Bind` | Text shown through a variable (4, lines 164-182: three problems, then the Undo name) |

### `com.riry.ftemulator/Editor/FTEmulator/FBTEmulation/FBTEmulationFinalIK.cs`

| Method | Text |
|---|---|
| `Name` | Text shown through a variable (1, line 32: the Solver row) |
| `Create` | Text shown through a variable (2, lines 66-88: why VRIK could not be set up) |

### `com.riry.ftemulator/Editor/FTEmulator/FBTEmulation/FBTEmulationSolver.cs`

| Method | Text |
|---|---|
| `Name` | Text shown through a variable (1, line 33: the Solver row) |

### `com.riry.ftemulator/Editor/FTEmulator/FBTEmulation/FBTEmulationTPose.cs`

| Method | Text |
|---|---|
| `TryGet` | Text shown through a variable (2, lines 20-33: Bind's problems) |

### `com.riry.ftemulator/Editor/FTEmulator/FBTEmulation/FBTEmulationTrack.cs`

| Method | Text |
|---|---|
| `Label` | Text shown through a variable (4, lines 36-38: each device's name in the Binding list) |
| `Parse` | Text shown through a variable (14, lines 101-178: why the body track could not be read) |

### `com.riry.ftemulator/Editor/UI/FTEmulator/FBTEmulationPanel.cs`

| Method | Text |
|---|---|
| `BoneNames` | Text shown through a variable (2, lines 26-27: the popup's first two entries) |
| `Draw` | Labels (8, lines 49-89: Recording, Avatar and Solver through `WrappedField`), Buttons (4, lines 56-105: Read body track, Bind (T pose at the playhead), Stop and Start FBT emulation), Field labels (1, line 82: each device's bone popup), Tooltips (2, lines 82-92), Help boxes (3, lines 63-111: the read problem, Play Mode, the last problem) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulatorRecordingReader.cs`

| Method | Text |
|---|---|
| `FullPath` | Text shown through a variable (2, lines 28-30) |
| `ExtractAttachment` | Text shown through a variable (3, lines 99-106) |
| `ReadJsonl` | Text shown through a variable (8, lines 131-178) |

### `com.riry.ftemulator/Editor/UI/FTEmulator/FTEmulatorDebugWindow.cs`

| Method | Text |
|---|---|
| `FTEmulatorDebugWindow` | Text shown through a variable (1, line 19), Tabs and toolbars (3, lines 24-27: the tabs, All / Mapped / Unmapped, On / Pause / Manual / Off) |
| `DiagnosticsText` | Text shown through a variable (3, lines 65-73) |
| `OnGUI` | Labels (3, lines 131-149), Help boxes (1, line 139) |
| `DrawFace` | Tooltips (4, lines 174-176: why a row's modes can't be used) |
| `DrawGesture` | Labels (1, line 205) |
| `DrawParameterTable` | Labels (5, lines 240-249: Parameter, Remap target, the mode names, Value (0-100), Nothing to list.) |
| `ParameterRow` | Tooltips (2, lines 273-274) |
| `TargetText` | Text shown through a variable (2, lines 294-296: Not played, (automatic)) |
| `OpenTargets` | Text shown through a variable (3, lines 304-305: Automatic, Matched by name, Not played) |
| `DrawFilter` | Toggles (2, lines 335-336) |
| `DrawHardware` | Labels (1, line 351), Text shown through a variable (1, line 353) |
| `DrawTable` | Labels (1, line 383) |
| `DrawRow` | Buttons (1, line 421), Labels (2, lines 429-430) |
| `DrawMappings` | Labels (5, lines 490-512), Field labels (2, lines 513-514), Buttons (2, lines 520-524) |
| `OverrideMapping` | Text shown through a variable (1, line 543) |
| `DrawDiagnostics` | Buttons (1, line 556) |

### `com.riry.ftemulator/Editor/UI/FTEmulator/FTEmulatorSearchPopup.cs`

| Method | Text |
|---|---|
| `OnGUI` | Labels (1, line 77: Nothing matches.) |

### `com.riry.ftemulator/Editor/UI/FTEmulator/FTEmulatorWindow.cs`

| Method | Text |
|---|---|
| `FTEmulatorWindow` | Text shown through a variable (1, line 22), Tabs and toolbars (3, lines 24-27: the mode tabs, behaviors, and the sub-tabs FTEmulator and Snapshots) |
| `Draw` | Tabs and toolbars (1, line 132: the sub-tab strip), Help boxes (2, lines 137-153), Buttons (1, line 138), Text shown through a variable (1, line 151), Labels (1, line 152) |
| `DrawModes` | Console lines (1, line 180: Input switched to … while running) |
| `DrawAvatar` | Field labels (2, lines 196-226), Labels (4, lines 204-239), Buttons (1, line 211), Foldouts (1, line 234), Help boxes (1, line 245) |
| `DrawHardware` | Field labels (2, lines 260-262), Buttons (1, line 271) |
| `DrawControls` | Buttons (4, lines 280-315), Help boxes (1, line 297), Toggles (2, lines 303-307) |
| `DrawOsc` | Labels (6, lines 322-335), Field labels (1, line 324), Toggles (1, line 326), Text shown through a variable (1, line 336), Buttons (2, lines 342-347) |
| `DrawRecording` | Labels (3, lines 356-386), Field labels (2, lines 359-371), Buttons (2, lines 362-379), Dialogs (1, line 365), Foldouts (2, lines 389-394: Gesture playback, FBT emulation) |
| `DrawGesturePlayback` | Toggles (1, line 404), Labels (1, lines 408-409), Buttons (1, line 411), Tooltips (2, lines 405-411) |
| `DrawPlaybackControls` | Buttons (3, lines 429-435: Play, Pause, Stop), Toggles (3, lines 439-455: Loop, Autoplay, each speed), Labels (2, lines 447-451) |
| `DrawSnapshots` | Field labels (1, line 468: Scrub), Labels (3, lines 472-501), Buttons (7, lines 481-534: New Snapshot, Clear, OK, Cancel, Apply, Rename, Delete), Tooltips (3, lines 468-489), Dialogs (1, line 536: Delete snapshot) |
| `DrawManual` | Labels (2, lines 565-572), Toggles (1, line 566) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulator.cs`

| Method | Text |
|---|---|
| `FTEmulator` | Text shown through a variable (1, line 24) |
| `OnEnterPlayMode` | Text shown through a variable (1, line 70) |
| `OnPlayModeChanged` | Text shown through a variable (2, lines 91-94: Play Mode ended, the state shown in the next Play Mode) |
| `OnBeforeReload` | Text shown through a variable (1, line 110) |
| `OnQuitting` | Text shown through a variable (1, line 115) |
| `DriverText` | Text shown through a variable (4, lines 204-208) |
| `FindManagerFor` | Text shown through a variable (4, lines 247-267) |
| `StartChosen` | Text shown through a variable (3, lines 276-287) |
| `AutoplayUpdate` | Text shown through a variable (2, lines 307-312) |
| `Start` | Text shown through a variable (3, lines 325-333) |
| `Shutdown` | Text shown through a variable (4, lines 409-432) |
| `Tick` | Text shown through a variable (3, lines 495-501) |
| `LateTick` | Text shown through a variable (2, lines 529-530) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulatorCatalog.cs`

| Method | Text |
|---|---|
| `LoadFromPackage` | Text shown through a variable (1, line 182) |
| `Parse` | Text shown through a variable (3, lines 213-223) |
| `Root` | Text shown through a variable (1, line 247) |
| `Id` | Text shown through a variable (1, line 254) |
| `Evidence` | Text shown through a variable (1, line 261) |
| `ReadSchema` | Text shown through a variable (4, lines 281-292) |
| `ReadHardware` | Text shown through a variable (10, lines 317-385) |
| `ReadAvatar` | Text shown through a variable (10, lines 420-485) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulatorExpression.cs`

| Method | Text |
|---|---|
| `Compile` | Text shown through a variable (5, lines 62-88) |
| `Next` | Text shown through a variable (2, lines 150-179) |
| `Primary` | Text shown through a variable (8, lines 231-283) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulatorJson.cs`

| Method | Text |
|---|---|
| `Parse` | Text shown through a variable (2, lines 22-23) |
| `Write` | Text shown through a variable (2, lines 162-200) |
| `List` | Text shown through a variable (1, line 240) |
| `Text` | Text shown through a variable (1, line 246) |
| `Number` | Text shown through a variable (1, line 252) |
| `Flag` | Text shown through a variable (1, line 258) |
| `Texts` | Text shown through a variable (1, line 266) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulatorOscCodec.cs`

| Method | Text |
|---|---|
| `TryDecode` | Text shown through a variable (2, lines 47-48) |
| `Element` | Text shown through a variable (5, lines 60-69) |
| `Message` | Text shown through a variable (12, lines 81-127) |
| `TryDecodeNativeFace` | Text shown through a variable (1, line 166) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulatorOscQuery.cs`

| Method | Text |
|---|---|
| `Start` | Text shown through a variable (1, line 188) |
| `StartHttp` | Text shown through a variable (1, line 229) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulatorOscReceiver.cs`

| Method | Text |
|---|---|
| `FTEmulatorPortInUseException` | Text shown through a variable (1, line 15) |
| `Start` | Text shown through a variable (1, line 101) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulatorRecording.cs`

| Method | Text |
|---|---|
| `Status` | Text shown through a variable (3, lines 105-108) |
| `Play` / `Pause` / `Stop` | Console lines (3, lines 182-203: Playback started, paused, stopped) |
| `Advance` | Console lines (1, line 255: Playback finished) |
| `Check` | Text shown through a variable (3, lines 277-287) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulatorGesturePlayback.cs`

| Method | Text |
|---|---|
| `FTEmulatorGesturePlayback` | Text shown through a variable (1, line 16: Gesture playback) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulatorRemap.cs`

| Method | Text |
|---|---|
| `SetTarget` / `SetSource` | Text shown through a variable (2, lines 209-219: the Undo name Remap target) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulatorRemapTargets.cs`

| Method | Text |
|---|---|
| `Collect` | Text shown through a variable (1, line 39: Gesture Manager) |
| `OriginOf` | Text shown through a variable (4, lines 56-62: Expression Parameters, VRCFury, Modular Avatar, Menu) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulatorSnapshots.cs`

| Method | Text |
|---|---|
| `FTEmulatorSnapshots` | Text shown through a variable (1, line 16: Snapshots) |
| `NextName` | Text shown through a variable (1, line 72: Snapshot n) |
| `Capture` | Text shown through a variable (5, lines 92-120), Console lines (1, line 125: Snapshot saved) |
| `Apply` | Text shown through a variable (4, lines 135-157), Console lines (1, lines 158-159: Snapshot applied, or the reason) |
| `Clear` | Console lines (1, line 170: Snapshots cleared) |
| `Rename` | Text shown through a variable (3, lines 181-215), Console lines (1, line 219: Snapshot renamed) |
| `Delete` | Text shown through a variable (1, line 232), Console lines (1, line 237: Snapshot deleted) |

### `com.riry.ftemulator/Editor/FTEmulator/FTEmulatorSession.cs`

| Method | Text |
|---|---|
| `Start` | Text shown through a variable (4, lines 236-245) |
| `SetListening` | Console lines (3, lines 402-409: Active listening on, could not start, off) |
| `SetFrozen` | Console lines (2, line 420: Freeze output on, off) |
| `ResetOverrides` | Console lines (1, lines 513-514: Overrides reset, and that values held by Freeze output or Active listening off stay) |
| `Tick` | Text shown through a variable (2, lines 570-705) |
| `PassthroughProblem` | Text shown through a variable (4, lines 751-757) |
| `Verify` | Text shown through a variable (1, lines 784-785) |
| `Snapshot` | Text shown through a variable (26, lines 861-1021) |
| `OutputRow` | Text shown through a variable (1, line 1029) |
| `StateText` | Text shown through a variable (5, lines 1036-1040) |

### `com.riry.ftemulator/Editor/FTEmulator/GestureManager/FTEmulatorGestureManager.cs`

| Method | Text |
|---|---|
| `Bind` | Text shown through a variable (2, lines 89-90) |

## GUID Tools

### `UI/GuidTools/GuidToolBrokenReferenceWindow.UI.cs`

| Method | Text |
|---|---|
| `OnGUI` | Labels (4, lines 29-86), Buttons (5, lines 33-117, with tooltips), Help boxes (1, line 51), Foldouts (1, line 94) |
| `Header` | Buttons (1, line 128) |
| `DrawLocations` | Foldouts (1, lines 146-147: "n places (n redundant)", from 5 places), Tooltips (1, line 158), Buttons (1, lines 168-170, with tooltips: Material Cleaner on a redundant texture slot) |
| `DrawCandidate` | Labels (1, line 199) |

### `UI/GuidTools/GuidToolBrokenReferenceWindow.cs`

| Method | Text |
|---|---|
| `OpenForOpenScenes` | Dialogs (1, line 53) |
| `Rescan` | Dialogs (1, line 96) |
| `ScrubUnusedOverrides` | Dialogs (2, lines 207-213), Console lines (4, lines 208-228: no unused overrides, cancelled, removed) |
| `OfferControllerCleaner` | Dialogs (1, line 240), Console lines (1, line 243: not run) |
| `ApplyRedirects` | Dialogs (5, lines 253-314), Console lines (6, lines 255-313: not Force Text, cancelled, aborted, cancelled, repaired) |

### `UI/GuidTools/GuidToolBrokenSaveWindow.cs`

| Method | Text |
|---|---|
| `OnGUI` | Labels (2, lines 52-54), Buttons (1, line 60) |

### `UI/GuidTools/GuidToolClearReferenceCache.cs`

| Method | Text |
|---|---|
| `GuidToolClearReferenceCache` | Text shown through a variable (1, line 13) |
| `Run` | Dialogs (4, lines 28-61), Console lines (3, lines 27-53: no cache, cancelled, deleted and not undoable) |

### `UI/GuidTools/GuidToolRegeneratePrompts.cs`

| Method | Text |
|---|---|
| `Progress` | Progress bars (1, line 25) |
| `RegenerateGuids` | Dialogs (5, lines 55-116), Text shown through a variable (1, line 133) |
| `ApplyPatches` | Progress bars (2, lines 155-161) |
| `ReconcileAfterRefresh` | Dialogs (1, line 233) |
| `ConfirmUnusualFiles` | Dialogs (1, line 274) |

### `UI/GuidTools/GuidToolsWindow.cs`

| Method | Text |
|---|---|
| `Open` | Window titles (1, line 12) |
| `OnGUI` | Labels (3, lines 22-56), Help boxes (1, line 23), Buttons (4, lines 30-48) |

### `UI/GuidTools/GuidToolPrefabCleanerWindow.cs`

| Method | Text |
|---|---|
| `GuidToolPrefabCleanerWindow` | Text shown through a variable (3, line 15: Target choices) |
| `Open` | Window titles (1, line 25, `GuidToolUnusedOverrides.Title`) |
| `OnGUI` | Labels (2, lines 43-51), Field labels (2, lines 45-49, with tooltips), Buttons (1, line 55) |

### `UI/GuidTools/GuidToolTargetsWindow.cs`

| Method | Text |
|---|---|
| `RegeneratorTitle` / `RepairTitle` | Text shown through a variable (2, lines 17-18: window titles and the Main Menu's buttons) |
| `Open` | Window titles (1, line 32) |
| `OnGUI` | Labels (2, lines 49-53), Field labels (1, line 69), Buttons (2, lines 64-75) |

### `GuidTools/GuidToolUnusedOverrides.cs`

| Method | Text |
|---|---|
| `Title` | Text shown through a variable (1, line 20: `Prefab Cleaner`, the dialog, popup and menu name) |

### `GuidTools/GuidToolBrokenReferenceMonitor.cs`

| Method | Text |
|---|---|
| `PromptOnOpen` | Dialogs (1, line 104), Console lines (2, lines 108-112: not checked now, prompt turned off) |
| `Prompt` | Dialogs (1, line 127), Console lines (1, line 130: not checked now) |

### `GuidTools/GuidToolBrokenReferenceSaveGuard.cs`

| Method | Text |
|---|---|
| `OnWillSaveAssets` | Console lines (2, lines 34-39: save aborted, saved anyway) |

### `GuidTools/GuidToolReferenceRepair.cs`

| Method | Text |
|---|---|
| `DepthOf` | Text shown through a variable (1, line 141) |
| `Scan` | Progress bars (1, line 204) |
| `Restore` | Text shown through a variable (1, line 676) |
| `FindInHistory` | Progress bars (1, line 966) |

### `GuidTools/GuidToolRegenerate.Patch.cs`

| Method | Text |
|---|---|
| `EnsureWritable` | Text shown through a variable (1, line 276) |

### `GuidTools/GuidToolRegenerate.cs`

| Method | Text |
|---|---|
| `BuildTargets` | Text shown through a variable (2, lines 233-251) |
| `MakeProjectRelative` | Text shown through a variable (1, line 284) |

## IconCap

### `UI/IconCap/IconCapEffectStackGUI.cs`

| Method | Text |
|---|---|
| `IconCapEffectStackGUI` | Labels (1, line 27) |
| `Draw` | Buttons (1, line 44) |
| `DrawElement` | Tooltips (7, lines 123-187) |

### `UI/IconCap/IconCapNamePrompt.cs`

| Method | Text |
|---|---|
| `OnGUI` | Buttons (2, lines 42-45) |

### `UI/IconCap/IconCapWindow.UI.cs`

| Method | Text |
|---|---|
| `DrawTop` | Field labels (2, lines 81-91), Buttons (2, lines 87-92) |
| `DrawPreview` | Field labels (1, line 107) |
| `DrawCaptureStack` | Foldouts (1, line 113) |
| `DrawExport` | Field labels (1, line 121), Buttons (3, lines 122-138) |
| `DrawObjects` | Foldouts (1, line 146), Toggles (1, line 149), Field labels (1, line 171), Buttons (1, line 175) |
| `DrawCamera` | Foldouts (1, line 184), Field labels (3, lines 188-203), Buttons (1, line 204) |
| `DrawBackground` | Foldouts (1, line 212), Field labels (2, lines 216-220), Toggles (1, line 218) |
| `DrawCaptureOptions` | Toggles (7, lines 228-247), Field labels (2, lines 230-234), Labels (1, line 240) |
| `DrawRestore` | Foldouts (1, line 254) |
| `DrawRestoreRow` | Buttons (2, lines 277-278) |
| `DrawGenerator` | Foldouts (2, lines 285-328), Field labels (6, lines 290-323), Buttons (2, lines 291-295), Toggles (1, line 308), Help boxes (1, line 332) |
| `DrawSources` | Labels (1, line 363) |
| `DrawJobs` | Foldouts (1, line 385) |
| `DrawCurrentJob` | Labels (2, lines 423-425), Buttons (4, lines 428-479), Field labels (1, line 469) |
| `DrawSavedJobs` | Buttons (3, lines 519-531) |

### `UI/IconCap/IconCapWindow.cs`

| Method | Text |
|---|---|
| `Open` | Window titles (1, line 78) |
| `ViewCamera` | Text shown through a variable (2, lines 340-348: no Scene View, Scene View not shown yet) |
| `Capture` | Dialogs (1, line 428), Console lines (2, lines 427-438: nothing captured, captured) |
| `ImageOf` | Dialogs (1, line 451) |
| `Export` | Dialogs (1, line 488) |
| `SaveAsPng` | Console lines (1, line 470: cancelled) |
| `Save` | Console lines (1, line 505: saved, not undoable) |
| `RemoveAt` | Console lines (1, line 519: removed, not undoable) |
| `AddToJob` | Console lines (1, line 566: added to the job, not undoable) |
| `SaveJob` | Dialogs (1, line 583), Console lines (3, lines 576-589: cancelled, name taken, saved, not undoable) |
| `Run` | Dialogs (2, lines 601-614), Console lines (2, lines 607-613: not run, some icons not remade) |
| `SavePreset` | Dialogs (1, line 629), Console lines (3, lines 625-636: cancelled, not replaced, saved, not undoable) |
| `ApplyPreset` | Console lines (1, line 658) |
| `NewGenerator` | Console lines (2, lines 670-676: cancelled, created and not undoable) |
| `Regenerate` | Dialogs (1, line 689), Console lines (2, lines 688-691: problems, remade) |

### `IconCap/IconCapEffects.cs`

| Method | Text |
|---|---|
| `IconCapEffects` | Text shown through a variable (1, line 29) |

### `IconCap/IconCapFiles.cs`

| Method | Text |
|---|---|
| `Run` | Progress bars (1, line 159), Console lines (1, line 191: ran the job, not undoable) |

### `IconCap/IconCapRenderer.cs`

| Method | Text |
|---|---|
| `Targets` | Text shown through a variable (4, lines 56-87) |
| `Draws` | Text shown through a variable (1, line 234) |

### `IconCap/IconGenerator.cs`

| Method | Text |
|---|---|
| `Regenerate` | Progress bars (1, line 93) |

## Import Presets

### `UI/ImportPresets/ImportPresetExportProgress.cs`

| Method | Text |
|---|---|
| `Title` | Text shown through a variable (1, line 8) |
| `Show` | Progress bars (1, line 13: "Blender is exporting <file>..." from ImportPresetBetterFBX) |

### `UI/ImportPresets/ImportPresetDragOverlay.cs`

| Method | Text |
|---|---|
| `Draw` | Labels (3, lines 84-94) |

### `UI/ImportPresets/ImportPresetFolderWindow.UI.cs`

| Method | Text |
|---|---|
| `OnGUI` | Field labels (1, line 35), Help boxes (3, lines 59-74), Buttons (3, lines 69-102), Toggles (1, line 85) |
| `DrawTags` | Labels (2, lines 112-122), Toggles (2, lines 116-119), Foldouts (1, line 124), Buttons (1, line 145) |
| `SaveTags` | Text shown through a variable (1, line 172) |
| `DrawBlenderSettings` | Labels (2, lines 180-192), Field labels (1, line 183), Buttons (1, line 184), Tooltips (1, line 195) |

### `UI/ImportPresets/ImportPresetFolderWindow.cs`

| Method | Text |
|---|---|
| `LoadConfigurations` | Text shown through a variable (1, line 59) |
| `Apply` | Text shown through a variable (2, lines 136-140), Console lines (3, lines 130-141: cancelled, hand-edited, set and not undoable) |

### `UI/ImportPresets/ImportPresetQuickWindow.cs`

| Method | Text |
|---|---|
| `Open` | Window titles (1, line 42) |
| `OnGUI` | Toggles (1, line 89), Buttons (2, lines 105-108) |
| `DrawGroup` | Foldouts (1, line 128), Labels (1, line 132) |
| `Apply` | Dialogs (1, line 183), Console lines (3, lines 168-181: cancelled, set and not undoable, hand-edited left unchanged) |

### `UI/ImportPresets/ImportPresetSaveWindow.UI.cs`

| Method | Text |
|---|---|
| `Open` | Window titles (1, line 18) |
| `OnGUI` | Help boxes (1, line 52), Labels (2, lines 56-57), Field labels (3, lines 62-64), Buttons (3, lines 76-87) |

### `UI/ImportPresets/ImportPresetSaveWindow.cs`

| Method | Text |
|---|---|
| `Save` | Dialogs (1, line 29), Text shown through a variable (2, lines 43-49), Console lines (2, lines 33-44: not replaced, saved and not undoable) |

### `ImportPresets/ImportPresetBetterFBX.cs`

| Method | Text |
|---|---|
| `OptionsError` | Text shown through a variable (1, line 92) |
| `Export` | Text shown through a variable (3, lines 191-243) |

### `ImportPresets/ImportPresetFolderRules.cs`

| Method | Text |
|---|---|
| `ConfirmApply` | Dialogs (1, line 357) |

### `ImportPresets/ImportPresetLibrary.cs`

| Method | Text |
|---|---|
| `ValidateName` | Text shown through a variable (5, lines 74-84) |
| `ReadConfig` | Text shown through a variable (1, line 134) |

### `ImportPresets/ImportPresetPreferences.cs`

| Method | Text |
|---|---|
| `ValidateTag` | Text shown through a variable (1, line 116) |

## Material Cleaner

### `UI/Utilities/MaterialCleanerWindow.cs`

| Method | Text |
|---|---|
| `OnGUI` | Text passed to `AssetCleanupResults` (field label, 2 button labels, the summary line; lines 50-60), Help boxes (1, lines 65-66), Buttons (1, line 67), Tooltips (1, line 67) |
| `Scan` | Console lines (1, line 97: Scanned; also through `OpenScanned`) |
| `CleanBroken` | Console lines (1, lines 85-86) |
| `StaleTooltip` | Tooltips (1, line 74: each row's first 10 unused entries, then "and n more") |

### `Utilities/MaterialCleaner.cs`

| Method | Text |
|---|---|
| `MaterialCleaner` | Text shown through a variable (1, line 15) |

## Menu Tools

### `VRChat/UI/MenuTool/MenuToolChangeOrderWindow.cs`

| Method | Text |
|---|---|
| `Title` / `DestructiveTitle` | Text shown through a variable (2, lines 16-17: the popup titles and the radial entries) |
| `OnGUI` | Labels (1, line 51), Help boxes (1, line 53), Buttons (2, lines 64-67) |
| `MakeList` | Labels (4, lines 88-104: "Page n", slot numbers, each control's name with its source as tooltip, the greyed "Next (made by VRCFury)") |

### `VRChat/UI/MenuTool/MenuToolAddMenuDialog.cs`

| Method | Text |
|---|---|
| `OnGUI` | Field labels (5, lines 107-130), Context menu items (1, line 125), Help boxes (1, line 132), Buttons (2, lines 137-140) |

### `VRChat/UI/MenuTool/MenuToolWindow.cs`

| Method | Text |
|---|---|
| `MenuToolWindow` | Text shown through a variable (1, line 22), Tabs and toolbars (1, line 23: Find Unused Params from `MenuToolUnusedParams.Title`) |
| `AddMoveItems` | Context menu items (6, lines 365-391) |
| `OnRadialContext` | Context menu items (11, lines 432-474: with Change order… and Destructive Change order… from `MenuToolChangeOrderWindow.Title` / `DestructiveTitle`, lines 429-433) |
| `DrawWindow` | Help boxes (2, lines 571-592) |
| `DrawHeader` | Buttons (2, lines 650-651) |
| `DrawUnused` | Help boxes (4, lines 666-693: the avatar notice, what unused means, `Notes`, the type mismatch note), Labels (4, lines 675-696: the three headings, each mismatch), Buttons (1, line 703: Remove all unused) |
| `UnusedRow` | Labels (1, line 712: each row's text, also its tooltip), Buttons (2, lines 713-714: Select, Remove) |
| `RemoveUnused` | Console lines (1, line 731) |
| `DrawBudget` | Help boxes (1, line 742), Labels (1, line 747) |
| `DrawSummary` | Labels (2, lines 757-767), Help boxes (1, line 758), Foldouts (1, line 770) |
| `DrawShared` | Foldouts (1, line 797), Tooltips (1, line 802), Buttons (1, line 809) |
| `DrawBlocks` | Foldouts (1, line 816), Labels (1, line 827), Buttons (1, line 831) |
| `DrawMenuChecks` | Foldouts (2, lines 848-876: the two warning boxes' titles), Labels (2, lines 853-879), Links (1, line 861: each asset's name, with a tooltip), Buttons (1, line 881) |
| `ApplyIconPreset` | Dialogs (1, line 891) |
| `DrawNotes` | Foldouts (1, line 915) |
| `DrawManager` | Help boxes (1, line 941), Buttons (3, lines 948-953), Labels (1, line 958) |
| `DrawPlan` | Labels (1, line 974) |
| `ChangePlan` | Buttons (1, line 1008) |
| `DrawRadial` | Help boxes (1, line 1092), Labels (1, line 1114) |
| `DrawBits` | Labels (2, lines 1141-1152), Foldouts (1, line 1154) |
| `DrawEntryState` | Buttons (3, lines 1170-1185) |
| `Discard` | Dialogs (1, line 1262) |
| `ApplyPlan` | Text shown through a variable (1, line 1278), Dialogs (2, lines 1283-1299) |
| `RemoveAllUnused` | Dialogs (1, line 720) |

### `VRChat/MenuTool/MenuToolApply.cs`

| Method | Text |
|---|---|
| `Repath` | Text shown through a variable (1, line 342) |
| `NewRule` | Text shown through a variable (1, line 486) |
| `NewMaObject` | Text shown through a variable (1, line 517) |

### `VRChat/MenuTool/MenuToolBudget.cs`

| Method | Text |
|---|---|
| `Estimate` | Text shown through a variable (1, line 77) |

### `VRChat/MenuTool/MenuToolPlanner.cs`

| Method | Text |
|---|---|
| `Check` | Text shown through a variable (2, lines 100-105) |
| `CheckIcon` | Text shown through a variable (1, line 153) |
| `CheckRename` | Text shown through a variable (1, line 241) |
| `Decide` | Text shown through a variable (1, line 322: the default "choose one" warning) |
| `CheckAdd` | Text shown through a variable (3, lines 287-292: messages passed to Decide) |
| `CheckAddControl` | Text shown through a variable (1, line 316: passed to Decide) |
| `CheckNewItem` | Text shown through a variable (2, lines 400-401) |
| `Ownership` | Text shown through a variable (1, line 452) |
| `IsInstallRoot` | Text shown through a variable (2, lines 480-489) |
| `Destructive` | Text shown through a variable (7, lines 530-571: Destructive Change order's two, then Destructive Move's) |

### `VRChat/MenuTool/MenuToolScanner.ModularAvatar.cs`

| Method | Text |
|---|---|
| `AddModularAvatar` | Text shown through a variable (1, line 44) |
| `AddInstallerContent` | Text shown through a variable (1, line 67) |
| `AddMaItem` | Text shown through a variable (1, line 95) |
| `AddMaParameters` | Text shown through a variable (1, line 152) |

### `VRChat/MenuTool/MenuToolScanner.Native.cs`

| Method | Text |
|---|---|
| `AddMenuAsset` | Text shown through a variable (2, lines 63-85) |

### `VRChat/MenuTool/MenuToolScanner.VRCFury.cs`

| Method | Text |
|---|---|
| `AddVrcfuryFeature` | Text shown through a variable (1, line 202) |
| `AddVrcfuryToggle` | Text shown through a variable (1, line 230) |
| `Declare` | Text shown through a variable (1, line 324) |

### `VRChat/MenuTool/MenuToolScanner.cs`

| Method | Text |
|---|---|
| `Scan` | Text shown through a variable (1, line 84) |
| `CollectParameterUse` | Text shown through a variable (1, line 263) |

### `VRChat/MenuTool/MenuToolVrcfuryMenu.cs`

| Method | Text |
|---|---|
| `Apply` | Text shown through a variable (3, lines 262-273) |

### `VRChat/MenuTool/MenuToolUnusedParams.cs`

| Method | Text |
|---|---|
| `MenuToolUnusedParams` | Text shown through a variable (2, lines 16-17: the tab name, the Undo name) |

### `VRChat/MenuTool/MenuToolUnusedParamsScan.cs`

| Method | Text |
|---|---|
| `Find` | Text shown through a variable (1, line 43: the Modular Avatar note) |

## Debug Tools: Find Null References

### `Debug/FindNullReferences.cs`

| Method | Text |
|---|---|
| `Find` | Text shown through a variable (3, lines 112-113: the whole-scene titles, line 119: Missing script), Console lines (1, line 126) |
| `Scan` | Text shown through a variable (2, lines 310-311: null, missing, empty) |

### `UI/Debug/FindNullReferencesWindow.cs`

| Method | Text |
|---|---|
| `Run` | Window titles (1, line 18) |
| `OnGUI` | Labels (2, lines 46-54), Buttons (2, lines 29-30) |

## Debug Tools: Pipeline Manager Detach and Re-attach

### `UI/Debug/PipelineManagerAttachPrompts.cs`

| Method | Text |
|---|---|
| `SdkMissing` | Text shown through a variable (1, line 13) |
| `Detach` | Dialogs (2, lines 20-32: the SDK-missing and result dialogs), Console lines (2, lines 19-31) |
| `Reattach` | Dialogs (6, lines 52-118), Progress bars (1, line 61), Console lines (6, lines 51-121), Text shown through a variable (1, line 95) |
| `FieldMissing` | Dialogs (1, line 43) |

### `Debug/PipelineManagerAttach.cs`

| Method | Text |
|---|---|
| `DetachTitle` / `ReattachTitle` | Text shown through a variable (2, lines 22-23: menu entries, buttons, dialog titles) |
| `Detach` | Text shown through a variable (2, lines 191-220: each scene's result line) |
| `CheckSaved` | Text shown through a variable (6, lines 315-332: why an ID can't be re-attached) |

## Debug Tools: Menu Mockup

### `UI/Debug/MenuMockupComponentsWindow.cs`

| Method | Text |
|---|---|
| `CreateGUI` | Tooltips (1, line 62) |
| `Load` | Dialogs (1, line 120), Console lines (3, lines 107-119: cancelled, Loaded) |

### `UI/Debug/MenuMockupEditWindow.cs`

| Method | Text |
|---|---|
| `Save` | Dialogs (1, line 699), Console lines (2, lines 694-698: Saved, not undoable) |
| `New` | Console lines (1, line 713: new mockup, Ctrl+Z brings back the previous one) |

### `UI/Debug/MenuMockupNameWindow.cs`

| Method | Text |
|---|---|
| `Open` | Window titles (1, line 23) |
| `OnGUI` | Field labels (1, line 35), Buttons (2, lines 42-47), Console lines (1, line 44: cancelled) |
| `Save` | Dialogs (1, line 57), Console lines (1, line 60: not replaced) |

### `UI/Debug/MenuMockupPreview.cs`

| Method | Text |
|---|---|
| `Create` | Help boxes (1, line 43) |

### `UI/Debug/MenuMockupTextWindow.cs`

| Method | Text |
|---|---|
| `Open` | Window titles (1, line 23) |
| `OnGUI` | Labels (1, line 41) |

### `Debug/MenuMockupTypes.cs`

| Method | Text |
|---|---|
| `MenuMockupTypes` | Tabs and toolbars (1, line 15) |

## Debug Tools: Script Load Guard

### `UI/Debug/ScriptLoadGuardFailureWindow.cs`

| Method | Text |
|---|---|
| `Open` | Window titles (1, line 21) |
| `OnGUI` | Labels (3, lines 36-50), Help boxes (2, lines 41-52) |
| `Finish` | Buttons (3, lines 77-97), Dialogs (1, line 99), Console lines (4, lines 74-103: Prefab Mode closed or reloaded from disk, empty scene opened, quitting, Allow Saving cancelled) |

## Refresh Scripts

### `Utilities/RefreshScripts.cs`

| Method | Text |
|---|---|
| `RefreshScripts` | Text shown through a variable (1, line 20) |
| `Run` | Console lines (1, line 63: Reloading scripts, with the windows closed to reopen) |
| `ReopenWindows` | Console lines (3, lines 86-109: could not reopen, reopened n window(s), not reopened) |

## Shared

### `Components/GestureManagerNotFoundException.cs`

| Method | Text |
|---|---|
| `GestureManagerNotFoundException` | Text shown through a variable (1, line 13) |

### `Components/GitNotInstalledException.cs`

| Method | Text |
|---|---|
| `GitNotInstalledException` | Text shown through a variable (1, line 18) |

### `Components/RiryToolsProjectFolder.cs`

| Method | Text |
|---|---|
| `attributes and constants` | Menu entries (1, line 11) |

### `Components/VrcSdkNotFoundException.cs`

| Method | Text |
|---|---|
| `VrcSdkNotFoundException` | Text shown through a variable (1, line 13) |

