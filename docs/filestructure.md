# File structure

## Repository

`.meta` files are not listed.

- `docs/instructions/`: Working instructions for LLMs while maintaining this repo. Start with `for_agents.md`.
- `.github/workflows/notify-vpm.yml`: starts the VPM build of `com.riry.rirytools` in `rirytools_vpm` on pushes to `main` and `beta` that change `com.riry.rirytools/`.
- `.github/workflows/notify-vpm-ftemulator.yml`: the same for `com.riry.ftemulator`, on pushes that change `com.riry.ftemulator/`.
- `docs/`: not shipped. `variables.md` (every key, path, GUID, symbol, menu path), `ui-languagespec.md` (where each UI element's text lives), `classes_and_components.md` (every type, generated), `datamodels.md` (saved data formats), `menustructure.md` (menus and Main Menu layout), `coding-standards.md`, `functiontests.md` (how the function tests work and what each one checks), `specs/` (specs of tools not built yet), `About/` (`Tools.md`, `CHANGELOG.md`, and a page per tool in `About/Tools/`), `tutorials/` (a page per tool, and a folder per tool with a page per subtool, such as `tutorials/constrainttool/` with `train-rig.md`, `bezier-rig.md`, `Insertable-prop.md`, `dual-axis-detector.md` and `three-axis-detector.md`).
- `com.riry.rirytools/`: Is the extension package. Nothing from it is copied into the user's project.
- `com.riry.ftemulator/`: FTEmulator, its own package (listed in the VPM as `com.riry.ftemulator`). It needs `com.riry.rirytools` and uses its internals (`InternalsVisibleTo`). Only Unity Editor code lives here; the VRCFaceTracking companion (C# module; Python Recorder app and command-line app) is in `Rionquosue/VRCFT-FtEmuCompanion`.

## Rules

1. **Assemblies.** Code is split into three assemblies by folder, so tools needing an optional SDK only compile with it: `Editor/` (Unity only), `Editor/VRChat/` (VRChat SDK) and `Editor/VRChat/MenuTool/GestureManager/` (Gesture Manager). FTEmulator's package has two more: `com.riry.ftemulator/Editor/` (`Riry.RiryTools.Editor.FTEmulator`, VRChat SDK) and `com.riry.ftemulator/Editor/FTEmulator/GestureManager/` (`Riry.RiryTools.Editor.FTEmulator.GestureManager`, Gesture Manager). Code that relies on a dependency goes in that dependency's folder. A tool that needs a dependency for any part of it keeps all of its code in that dependency's folder (Constraint Tools lives entirely in `Editor/VRChat/`).
2. **Logic folders.** A tool's logic is in its own folder, named after the tool (`AutoSync/`, `AvatarMigrator/`, `BlendshapeSync/`, `GuidTools/`, `IconCap/`, `ImportPresets/`, `MenuTool/`, `ConstraintTools/`, `FTEmulator/`). A tool's data files are in folders inside it (`FTEmulator/HardwareProfiles/`, `AvatarProfiles/`, `MappingSchemas/`).
3. **Category folders.** A small tool (a single script with a single job) does not get its own folder. It goes in a category folder: `Debug/` (debugging aids), `Utilities/` (general helpers) or `AnimatorTools/`. A tool the owner places in a category keeps all its files there, even when it has several (Menu Mockup in `Debug/`, Attach To in `Utilities/`).
4. **UI and feature logic.** Give UI and feature logic separate scripts and types. Put windows, panels, controls, dialogs, and progress displays in the owning assembly’s `UI/<ToolOrCategory>/` folder. Keep Main Menu and menu registration scripts directly under `UI/`, and put reusable controls in their own scripts under `UI/Components/`. UI scripts gather input, call feature operations, and present their results. Put feature state, operation validation, planning, execution, and persistence in the tool’s logic folder. Feature types must run without opening or depending on a UI type. Use inputs, results, and progress or cancellation callbacks where needed. A partial type follows the same rule across all its files.
5. **Components.** Code reused by several tools, or by several subtools of one tool, goes in that assembly's `Components/` folder. Shared drawing code goes in `UI/Components/`.
6. **One job per script.** Each script does one job, so no script becomes too large to maintain. Example: a tool that enumerates the avatar hierarchy into a searchable index, then applies changes based on a search of that index, has one script for the index and search, and another for applying the changes.
7. **Names.** File names match the main type they hold. A class split over several files uses `Type.Role.cs` (`BlendshapeSyncJob.Sync.cs`). Every type and file carries its tool's code prefix (below). Exception: a type Unity stores by name in users' assets keeps its name (`IconGenerator`, a ScriptableObject saved as `.asset` files). Reserve `Window`, `Panel`, `Dialog`, `View`, and other UI names for types and files that implement UI. Name feature types for their job. For example, `BlendshapeSyncJob` runs the sync and `BlendshapeSyncWindow` displays and edits it.
8. **Moves.** Always move a file's `.meta` with it (`git mv` both) so its GUID is kept. New files get a `.meta` with a fresh GUID. The namespace is `Riry.RiryTools.Editor` in every folder and does not follow the folder.

### Tool names

Display names are what the user sees (menus, window titles, docs, `docs/variables.md`). Folders and code use the folder and code prefix.

| Display name | Folder | Code prefix |
| --- | --- | --- |
| Attach To | `Utilities/` | `AttachTo`, `AttachToPrompts` |
| Invert Global Position | `Utilities/` | `InvertGlobalPosition` |
| Find scripts that reference this | `Utilities/` | `FindReferencingScripts` |
| Find Unused Assets | `Utilities/` | `FindUnusedAssets`, `FindUnusedAssetsScan`, `FindUnusedAssetsApply` |
| AutoSync | `AutoSync/` | `AutoSync` |
| Avatar Migration Assistant | `AvatarMigrator/` | `AvatarMigrator` |
| Blendshape Sync | `BlendshapeSync/` | `BlendshapeSync` |
| Animation Path Repair | `AnimatorTools/` | `AnimationPathRepair` |
| Clean Animation Keys | `AnimatorTools/` | `CleanAnimationKeys` |
| Controller Cleaner | `AnimatorTools/` | `ControllerCleaner` |
| Constraint Tools (Train, Bezier, Insertable prop, Dual and Three axis detector) | `VRChat/ConstraintTools/` | `ConstraintTool`, `ConstraintTrain`, `ConstraintBezier`, `InsertableProp`, `TiltDetector` |
| Extract Animations | `ImportPresets/` | `ImportPresetAnimation`, `ImportPresetExtractAnimation` |
| Find and Replace | `VRChat/AnimatorTools/` | `BehaviourFindReplace` |
| Find Null References | `Debug/` | `FindNullReferences` |
| Pipeline Manager Detach / Re-attach | `Debug/` | `PipelineManagerAttach` |
| FTEmulator | `com.riry.ftemulator/Editor/FTEmulator/` | `FTEmulator` |
| FBT emulation (FTEmulator's Playback foldout) | `com.riry.ftemulator/Editor/FTEmulator/FBTEmulation/` | `FBTEmulation` |
| GUID Tools | `GuidTools/` | `GuidTool` |
| IconCap | `IconCap/` | `IconCap` |
| Import Presets | `ImportPresets/` | `ImportPreset` |
| Material Cleaner | `Utilities/` | `MaterialCleaner` |
| Menu Mockup | `Debug/` | `MenuMockup` |
| Menu Tools (with Find Unused Params) | `VRChat/MenuTool/` | `MenuTool` |
| PhysBone and Contact Overview | `VRChat/AvatarComponents/` | `PhysBoneOverview` |
| Refresh Scripts | `Utilities/` | `RefreshScripts` |
| Script Load Guard | `Debug/` | `ScriptLoadGuard` |
| Stop all tool scripts | `Components/` | `StopAllToolScripts` |
| Stop Auto Game | `Utilities/` | `StopAutoGame` |

## Entry points

Paths are relative to `com.riry.rirytools/Editor/`.

- **Main Menu:** `UI/RiryToolsMainMenu.cs`. Hosts each tool's window in a tab. VRChat tools are handed to it by `VRChat/UI/RiryToolsVRChatMenus.cs`.
- **Tools > RiryTools menu:** `UI/RiryToolsMenuBar.cs`; the VRChat entries are in `VRChat/UI/RiryToolsVRChatMenus.cs`.
- **Right click menus (Hierarchy, Project):** `UI/RiryToolsRightClickMenu.cs`.
- **Shared code:** `Components/` (logging, paths, project folder, asset folder creation, process arguments, fuzzy search, type lookup, hierarchy paths, avatar roots, serialized reference walks, scene object ids, blendshape names and name matching, referenced assets, animation binding paths, VRCFury features read by name, Controller Cleaner's scan and clean (also used by GUID Tools), animator state-machine walks, Git runner and state, missing-SDK and missing-Git exceptions), `UI/Components/` (`RiryToolGUI`: shared drawing and Undo for window settings; `RiryToolUndoWindow`: the base of windows that refresh after Undo and Redo; `IRiryHostedTool`: tools hosted in a Main Menu tab; `PrefabReparentPrompt`: the Move in hierarchy? and Unpack prefabs? questions; `AssetCleanupResults`: Controller and Material Cleaner's scan buttons and result rows), `VRChat/Components/` (Constraint Tools' chains, sources, generated objects and logged status, shared by Train, Bezier and Insertable prop), `VRChat/UI/Components/` (`ConstraintChainSummary`: Train and Bezier's chain warning and bone list).
- **A tool:** its logic folder and its `UI/<folder>/` window, per the table above.
- **FTEmulator:** `com.riry.ftemulator/Editor/FTEmulator/FTEmulator.cs` (lifecycle, one session), `FTEmulatorSession.cs` (the per-frame pipeline); its Gesture Manager output is `com.riry.ftemulator/Editor/FTEmulator/GestureManager/FTEmulatorGestureManager.cs`. Its data is JSON, found by folder GUID (`FTEmulatorCatalog`). Its windows are in `com.riry.ftemulator/Editor/UI/FTEmulator/`, its menu entry and Main Menu hosting in `com.riry.ftemulator/Editor/UI/FTEmulatorMenus.cs`.

## Script locations

```text
com.riry.rirytools/
└── Editor/
    ├── AnimatorTools/
    │   ├── AnimationPathRepair.cs
    │   ├── AnimationPathRepairApply.cs
    │   ├── AnimationPathRepairScan.cs
    │   ├── CleanAnimationKeys.cs
    │   └── ControllerCleanerSources.cs
    ├── AutoSync/
    │   ├── AutoSync.cs
    │   ├── AutoSyncGitActions.cs
    │   ├── AutoSyncGitLargeFiles.cs
    │   ├── AutoSyncGitLfs.cs
    │   ├── AutoSyncGitLfsQuery.cs
    │   ├── AutoSyncGitRemotes.cs
    │   ├── AutoSyncGitTemplates.cs
    │   ├── AutoSyncJob.cs
    │   └── AutoSyncSaveProcessor.cs
    ├── AvatarMigrator/
    │   ├── AvatarMigratorCopyRun.CorrectRotation.cs
    │   ├── AvatarMigratorCopyRun.CorrectScale.cs
    │   ├── AvatarMigratorCopyRun.Duplicates.cs
    │   ├── AvatarMigratorCopyRun.Prefabs.cs
    │   ├── AvatarMigratorCopyRun.RepackPrefabs.cs
    │   ├── AvatarMigratorCopyRun.RepointReferences.cs
    │   ├── AvatarMigratorCopyRun.TypeRules.cs
    │   ├── AvatarMigratorCopyRun.UpgradeConstraints.cs
    │   ├── AvatarMigratorCopyRun.VrcSources.cs
    │   ├── AvatarMigratorCopyRun.cs
    │   ├── AvatarMigratorCopyTypes.cs
    │   ├── AvatarMigratorIgnoreList.cs
    │   ├── AvatarMigratorMatchObjects.cs
    │   ├── AvatarMigratorMigratedFolder.cs
    │   ├── AvatarMigratorPreFlightAnswers.cs
    │   ├── AvatarMigratorPrefabScope.cs
    │   ├── AvatarMigratorReferenceRemapper.cs
    │   ├── AvatarMigratorRepack.cs
    │   ├── AvatarMigratorRetargetAnim.VRCFuryMover.cs
    │   ├── AvatarMigratorRetargetAnim.cs
    │   ├── AvatarMigratorRunReport.cs
    │   ├── AvatarMigratorSettings.cs
    │   ├── AvatarMigratorStep.cs
    │   ├── AvatarMigratorYaml.cs
    │   └── types.yml
    ├── BlendshapeSync/
    │   ├── BlendshapeSyncJob.Checks.cs
    │   ├── BlendshapeSyncJob.Plan.cs
    │   ├── BlendshapeSyncJob.Sync.cs
    │   ├── BlendshapeSyncJob.cs
    │   └── BlendshapeSyncJobs.cs
    ├── Components/
    │   ├── AnimationBindingPaths.cs
    │   ├── AnimatorGraph.cs
    │   ├── AssetFolders.cs
    │   ├── AvatarRoot.cs
    │   ├── BlendshapeNameMatch.cs
    │   ├── BlendshapeNames.cs
    │   ├── ControllerCleanerClean.cs
    │   ├── ControllerCleanerCopies.cs
    │   ├── ControllerCleanerScan.cs
    │   ├── FuzzyMatch.cs
    │   ├── GestureManagerNotFoundException.cs
    │   ├── GitNotInstalledException.cs
    │   ├── GitRunner.cs
    │   ├── GitState.cs
    │   ├── HierarchyPath.cs
    │   ├── LockedConstraints.cs
    │   ├── MaterialShaderProperties.cs
    │   ├── ProcessArguments.cs
    │   ├── ReadOnlyAsset.cs
    │   ├── ReferencedAssets.cs
    │   ├── RiryLog.cs
    │   ├── RiryToolsPaths.cs
    │   ├── RiryToolsProjectFolder.cs
    │   ├── RiryToolsTypes.cs
    │   ├── SceneObjectId.cs
    │   ├── SerializedReferences.cs
    │   ├── StackFrames.cs
    │   ├── StopAllToolScripts.cs
    │   ├── VrcSdkNotFoundException.cs
    │   └── VrcfuryFeatures.cs
    ├── Debug/
    │   ├── FindNullReferences.cs
    │   ├── MenuMockup.cs
    │   ├── MenuMockupFile.cs
    │   ├── MenuMockupModel.cs
    │   ├── MenuMockupTypes.cs
    │   ├── PipelineManagerAttach.cs
    │   ├── ScriptLoadGuard.cs
    │   └── ScriptLoadGuardSaveBlocker.cs
    ├── GuidTools/
    │   ├── GuidToolBrokenReferenceMonitor.cs
    │   ├── GuidToolBrokenReferenceSaveGuard.cs
    │   ├── GuidToolBytes.cs
    │   ├── GuidToolIgnoredReferences.cs
    │   ├── GuidToolInactiveReferences.cs
    │   ├── GuidToolLog.cs
    │   ├── GuidToolMetaHistoryParser.cs
    │   ├── GuidToolMissingFields.cs
    │   ├── GuidToolPrefabStageRepair.cs
    │   ├── GuidToolReferenceCache.cs
    │   ├── GuidToolReferenceLocation.cs
    │   ├── GuidToolReferenceRepair.cs
    │   ├── GuidToolRegenerate.Patch.cs
    │   ├── GuidToolRegenerate.Rollback.cs
    │   ├── GuidToolRegenerate.Scan.cs
    │   ├── GuidToolRegenerate.cs
    │   ├── GuidToolRemapLedger.cs
    │   ├── GuidToolUnusedOverrides.cs
    │   └── GuidToolYamlDocument.cs
    ├── IconCap/
    │   ├── Shaders/
    │   │   ├── IconCapDraw.shader
    │   │   └── IconCapEffects.shader
    │   ├── IconCapData.cs
    │   ├── IconCapEffects.cs
    │   ├── IconCapFiles.cs
    │   ├── IconCapRenderer.cs
    │   └── IconGenerator.cs
    ├── ImportPresets/
    │   ├── ImportPresetActions.cs
    │   ├── ImportPresetAnimationExtraction.cs
    │   ├── ImportPresetAnimations.cs
    │   ├── ImportPresetBetterFBX.cs
    │   ├── ImportPresetDropChoices.cs
    │   ├── ImportPresetFolderRules.cs
    │   ├── ImportPresetLibrary.cs
    │   ├── ImportPresetMarker.cs
    │   ├── ImportPresetOwnedFiles.cs
    │   ├── ImportPresetPostprocessor.cs
    │   ├── ImportPresetPreferences.cs
    │   └── ImportPresetSelection.cs
    ├── UI/
    │   ├── AnimatorTools/
    │   │   ├── AnimationPathRepairWindow.cs
    │   │   ├── CleanAnimationKeysButton.cs
    │   │   ├── CleanAnimationKeysWhitelistWindow.cs
    │   │   ├── CleanAnimationKeysWindow.cs
    │   │   └── ControllerCleanerWindow.cs
    │   ├── AutoSync/
    │   │   ├── AutoSyncConflictNotice.cs
    │   │   ├── AutoSyncGitConfigureWindow.UI.cs
    │   │   ├── AutoSyncGitConfigureWindow.cs
    │   │   ├── AutoSyncGitLargeFilesWindow.UI.cs
    │   │   └── AutoSyncGitLargeFilesWindow.cs
    │   ├── AvatarMigrator/
    │   │   ├── AvatarMigratorFolderPrompt.cs
    │   │   ├── AvatarMigratorMatchWindow.cs
    │   │   ├── AvatarMigratorPreFlightWindow.cs
    │   │   ├── AvatarMigratorRunReportWindow.cs
    │   │   ├── AvatarMigratorSdkNoticeWindow.cs
    │   │   └── AvatarMigratorWindow.cs
    │   ├── BlendshapeSync/
    │   │   ├── BlendshapeSyncJobList.cs
    │   │   ├── BlendshapeSyncJobWindow.cs
    │   │   ├── BlendshapeSyncWindow.UI.cs
    │   │   └── BlendshapeSyncWindow.cs
    │   ├── Components/
    │   │   ├── AssetCleanupResults.cs
    │   │   ├── AssetFolderPanel.cs
    │   │   ├── IRiryHostedTool.cs
    │   │   ├── PrefabReparentPrompt.cs
    │   │   ├── RiryToolGUI.cs
    │   │   ├── RiryToolUndoWindow.cs
    │   │   └── ToolWindow.cs
    │   ├── Debug/
    │   │   ├── FindNullReferencesWindow.cs
    │   │   ├── MenuMockupComponentsWindow.cs
    │   │   ├── MenuMockupEditWindow.cs
    │   │   ├── MenuMockupNameWindow.cs
    │   │   ├── MenuMockupPreview.cs
    │   │   ├── MenuMockupTextWindow.cs
    │   │   ├── PipelineManagerAttachPrompts.cs
    │   │   └── ScriptLoadGuardFailureWindow.cs
    │   ├── GuidTools/
    │   │   ├── GuidToolBrokenReferenceWindow.UI.cs
    │   │   ├── GuidToolBrokenReferenceWindow.cs
    │   │   ├── GuidToolBrokenSaveWindow.cs
    │   │   ├── GuidToolClearReferenceCache.cs
    │   │   ├── GuidToolPrefabCleanerWindow.cs
    │   │   ├── GuidToolRegeneratePrompts.cs
    │   │   └── GuidToolTargetsWindow.cs
    │   ├── IconCap/
    │   │   ├── IconCapEffectStackGUI.cs
    │   │   ├── IconCapNamePrompt.cs
    │   │   ├── IconCapWindow.UI.cs
    │   │   └── IconCapWindow.cs
    │   ├── ImportPresets/
    │   │   ├── ImportPresetDragOverlay.cs
    │   │   ├── ImportPresetExportProgress.cs
    │   │   ├── ImportPresetExtractAnimationWindow.cs
    │   │   ├── ImportPresetFolderWindow.UI.cs
    │   │   ├── ImportPresetFolderWindow.cs
    │   │   ├── ImportPresetQuickWindow.cs
    │   │   ├── ImportPresetSaveWindow.UI.cs
    │   │   └── ImportPresetSaveWindow.cs
    │   ├── Utilities/
    │   │   ├── AttachToPrompts.cs
    │   │   ├── AttachToWindow.cs
    │   │   ├── FindReferencingScriptsWindow.cs
    │   │   ├── FindUnusedAssetsWindow.cs
    │   │   ├── InvertGlobalPositionPrompts.cs
    │   │   └── MaterialCleanerWindow.cs
    │   ├── RiryToolsMainMenu.cs
    │   ├── RiryToolsMenuBar.cs
    │   └── RiryToolsRightClickMenu.cs
    ├── Utilities/
    │   ├── AttachTo.cs
    │   ├── AttachToAvatarTracker.cs
    │   ├── AttachToBones.cs
    │   ├── FindReferencingScripts.cs
    │   ├── FindUnusedAssets.cs
    │   ├── FindUnusedAssetsApply.cs
    │   ├── FindUnusedAssetsScan.cs
    │   ├── InvertGlobalPosition.cs
    │   ├── MaterialCleaner.cs
    │   ├── MaterialCleanerSources.cs
    │   ├── RefreshScripts.cs
    │   └── StopAutoGame.cs
    ├── VRChat/
    │   ├── AnimatorTools/
    │   │   ├── BehaviourFindReplace.cs
    │   │   ├── BehaviourFindReplaceApply.cs
    │   │   ├── BehaviourFindReplaceChildPrefab.cs
    │   │   └── BehaviourFindReplaceUsers.cs
    │   ├── AvatarComponents/
    │   │   ├── PhysBoneOverview.cs
    │   │   ├── PhysBoneOverviewApply.cs
    │   │   └── PhysBoneOverviewScan.cs
    │   ├── Components/
    │   │   ├── ConstraintToolChains.cs
    │   │   ├── ConstraintToolObjects.cs
    │   │   ├── ConstraintToolSources.cs
    │   │   └── ConstraintToolStatus.cs
    │   ├── ConstraintTools/
    │   │   ├── ConstraintBezier/
    │   │   │   ├── ConstraintBezierCurve.cs
    │   │   │   └── ConstraintBezierRig.cs
    │   │   ├── ConstraintTrain/
    │   │   │   ├── ConstraintTrainApply.cs
    │   │   │   ├── ConstraintTrainChains.cs
    │   │   │   ├── ConstraintTrainPlan.cs
    │   │   │   ├── ConstraintTrainPlanner.cs
    │   │   │   └── ConstraintTrainPrefabs.cs
    │   │   ├── InsertableProp/
    │   │   │   ├── InsertablePropAnimator.cs
    │   │   │   ├── InsertablePropMath.cs
    │   │   │   ├── InsertablePropRig.cs
    │   │   │   └── InsertablePropSettings.cs
    │   │   └── TiltDetector/
    │   │       └── TiltDetectorBuilder.cs
    │   ├── MenuTool/
    │   │   ├── GestureManager/
    │   │   │   ├── GestureManagerEntryState.cs
    │   │   │   ├── GestureManagerMenuPath.cs
    │   │   │   ├── GestureManagerRadial.cs
    │   │   │   └── Riry.RiryTools.Editor.GestureManager.asmdef
    │   │   ├── IMenuToolRadial.cs
    │   │   ├── MenuToolApply.cs
    │   │   ├── MenuToolAvatarKeys.cs
    │   │   ├── MenuToolBudget.cs
    │   │   ├── MenuToolChangeOrder.cs
    │   │   ├── MenuToolCompressor.cs
    │   │   ├── MenuToolEntryState.cs
    │   │   ├── MenuToolIconPreset.cs
    │   │   ├── MenuToolModel.cs
    │   │   ├── MenuToolPlan.cs
    │   │   ├── MenuToolPlanChecks.cs
    │   │   ├── MenuToolPlanner.cs
    │   │   ├── MenuToolPreviewMenus.cs
    │   │   ├── MenuToolRichText.cs
    │   │   ├── MenuToolScanner.ModularAvatar.cs
    │   │   ├── MenuToolScanner.Native.cs
    │   │   ├── MenuToolScanner.VRCFury.cs
    │   │   ├── MenuToolScanner.cs
    │   │   ├── MenuToolUnusedParams.cs
    │   │   ├── MenuToolUnusedParamsApply.cs
    │   │   ├── MenuToolUnusedParamsScan.cs
    │   │   └── MenuToolVrcfuryMenu.cs
    │   ├── UI/
    │   │   ├── AnimatorTools/
    │   │   │   └── BehaviourFindReplaceWindow.cs
    │   │   ├── AvatarComponents/
    │   │   │   └── PhysBoneOverviewWindow.cs
    │   │   ├── Components/
    │   │   │   └── ConstraintChainSummary.cs
    │   │   ├── ConstraintTools/
    │   │   │   ├── ConstraintBezierWindow.UI.cs
    │   │   │   ├── ConstraintBezierWindow.cs
    │   │   │   ├── ConstraintToolWindow.cs
    │   │   │   ├── ConstraintTrainWindow.UI.cs
    │   │   │   ├── ConstraintTrainWindow.cs
    │   │   │   ├── InsertablePropWindow.UI.cs
    │   │   │   ├── InsertablePropWindow.cs
    │   │   │   └── TiltDetectorWindow.cs
    │   │   ├── MenuTool/
    │   │   │   ├── MenuToolAddMenuDialog.cs
    │   │   │   ├── MenuToolBudgetTree.cs
    │   │   │   ├── MenuToolChangeOrderWindow.cs
    │   │   │   ├── MenuToolIcons.cs
    │   │   │   ├── MenuToolManagerTree.cs
    │   │   │   ├── MenuToolRowIds.cs
    │   │   │   └── MenuToolWindow.cs
    │   │   └── RiryToolsVRChatMenus.cs
    │   ├── AssemblyInfo.cs
    │   └── Riry.RiryTools.Editor.VRChat.asmdef
    ├── AssemblyInfo.cs
    └── Riry.RiryTools.Editor.asmdef
```

```text
com.riry.ftemulator/
└── Editor/
    ├── FTEmulator/
    │   ├── AvatarProfiles/
    │   │   ├── adjerry-legacy.json
    │   │   ├── pawlygon-legacy.json
    │   │   ├── pawlygon-native.json
    │   │   ├── vrcft-unified-v2.json
    │   │   └── vrchat-native.json
    │   ├── FBTEmulation/
    │   │   ├── FBTEmulation.cs
    │   │   ├── FBTEmulationBinding.cs
    │   │   ├── FBTEmulationFinalIK.cs
    │   │   ├── FBTEmulationSolver.cs
    │   │   ├── FBTEmulationTPose.cs
    │   │   └── FBTEmulationTrack.cs
    │   ├── GestureManager/
    │   │   ├── FTEmulatorGestureManager.cs
    │   │   └── Riry.RiryTools.Editor.FTEmulator.GestureManager.asmdef
    │   ├── HardwareProfiles/
    │   │   ├── babble-lower-v2.1.2.json
    │   │   ├── quest-pro-base-fb1.json
    │   │   ├── quest-pro-official-fb2.json
    │   │   ├── unrestricted.json
    │   │   ├── vive-facial-tracker.json
    │   │   ├── vive-pro-eye-plus-facial.json
    │   │   ├── vive-pro-eye.json
    │   │   └── vive-pro-stock.json
    │   ├── MappingSchemas/
    │   │   └── unified-expressions.json
    │   ├── FTEmulator.cs
    │   ├── FTEmulatorAvatarFinder.cs
    │   ├── FTEmulatorAvatarScanner.cs
    │   ├── FTEmulatorBlendshapeWriter.cs
    │   ├── FTEmulatorCatalog.cs
    │   ├── FTEmulatorDiagnostics.cs
    │   ├── FTEmulatorDnsPacket.cs
    │   ├── FTEmulatorExpression.cs
    │   ├── FTEmulatorGesturePlayback.cs
    │   ├── FTEmulatorHardwareFilter.cs
    │   ├── FTEmulatorJson.cs
    │   ├── FTEmulatorLegacyMapper.cs
    │   ├── FTEmulatorNativeDescriptor.cs
    │   ├── FTEmulatorNativeEvaluator.cs
    │   ├── FTEmulatorNativeSetWeights.cs
    │   ├── FTEmulatorOscCodec.cs
    │   ├── FTEmulatorOscQuery.cs
    │   ├── FTEmulatorOscReceiver.cs
    │   ├── FTEmulatorParameterStore.cs
    │   ├── FTEmulatorPlaybackRouter.cs
    │   ├── FTEmulatorProfileLoader.cs
    │   ├── FTEmulatorRecording.cs
    │   ├── FTEmulatorRecordingReader.cs
    │   ├── FTEmulatorRemap.cs
    │   ├── FTEmulatorRemapTargets.cs
    │   ├── FTEmulatorSession.cs
    │   ├── FTEmulatorSettings.cs
    │   ├── FTEmulatorSnapshots.cs
    │   ├── FTEmulatorTemplateResolver.cs
    │   └── FTEmulatorTypes.cs
    ├── UI/
    │   ├── FTEmulator/
    │   │   ├── FBTEmulationPanel.cs
    │   │   ├── FBTEmulationSceneView.cs
    │   │   ├── FTEmulatorDebugWindow.cs
    │   │   ├── FTEmulatorSearchPopup.cs
    │   │   └── FTEmulatorWindow.cs
    │   └── FTEmulatorMenus.cs
    ├── AssemblyInfo.cs
    └── Riry.RiryTools.Editor.FTEmulator.asmdef
```
