using UnityEditor;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Every right-click entry of this package: the Project window (Assets/...) and the
    /// Hierarchy (GameObject/...). Menu bar entries are in RiryToolsMenuBar.cs.
    /// Laid out like the Main Menu's tabs (General Tools, Menu Tools, Animator Tools), with the Hierarchy-only tools
    /// (Attach To, Invert Global Position, Find scripts that reference this) last. Constraint Tools', Menu Tools' and
    /// Find and Replace's entries are in
    /// Editor/VRChat/UI/RiryToolsVRChatMenus.cs, because they only compile with the VRChat SDK.
    /// Without the SDK, the same entries at the bottom of this file show a
    /// "VRCSDK not found" popup instead.
    ///
    /// Editing tips:
    /// - Change a path to move or rename an entry; "/" makes a submenu.
    /// - The number is the priority: lower is higher up. A gap of 11 or more
    ///   between neighbours draws a separator.
    /// - "Assets/..." entries also appear in the Project window's right-click menu.
    ///   "GameObject/..." entries with a priority below 50 also appear in the
    ///   Hierarchy's right-click menu.
    /// - A method marked with "true" is the validator: it greys the entry out when
    ///   it returns false, and can set a check mark.
    /// </summary>
    internal static class RiryToolsRightClickMenu
    {
        // ---- Project window right-click -------------------------------------
        private const string GeneralToolsAssets = "Assets/RiryTools/General Tools/";
        private const string ImportPreset = GeneralToolsAssets + "Import Presets/Set Folder Import Presets";
        private const string SaveImportPreset = GeneralToolsAssets + "Import Presets/Save Import Preset";
        private const string MaterialCleanerAssets = GeneralToolsAssets + "PopUp Tools/Material Cleaner";
        private const string PrefabCleanerAssets = GeneralToolsAssets + "PopUp Tools/" + GuidToolUnusedOverrides.Title;
        private const string GuidRegeneratorAssets = GeneralToolsAssets + "PopUp Tools/" + GuidToolTargetsWindow.RegeneratorTitle;
        private const string GuidRepairAssets = GeneralToolsAssets + "PopUp Tools/" + GuidToolTargetsWindow.RepairTitle;
        private const string CleanAnimationKeysAssets = "Assets/RiryTools/Animator Tools/Clean Animation Keys";
        private const string ExtractAnimations = "Assets/RiryTools/Animator Tools/Extract Animations";
        private const string AnimationPathRepairAssets = "Assets/RiryTools/Animator Tools/" + AnimationPathRepair.Title;

        // ---- Hierarchy right-click -------------------------------------------
        private const string GeneralToolsHierarchy = "GameObject/RiryTools/General Tools/";
        private const string BlendshapeSyncHierarchy = GeneralToolsHierarchy + "Blendshape Sync";
        private const string AvatarMigratorHierarchy = GeneralToolsHierarchy + "PopUp Tools/Avatar Migration Assistant";
        private const string ControllerCleanerHierarchy = "GameObject/RiryTools/Animator Tools/Controller Cleaner";
        private const string AnimationPathRepairHierarchy = "GameObject/RiryTools/Animator Tools/" + AnimationPathRepair.Title;
        private const string AttachToHierarchy = "GameObject/RiryTools/Attach To";
        private const string InvertGlobalPositionHierarchy = "GameObject/RiryTools/" + InvertGlobalPosition.UndoName;
        private const string FindReferencingScriptsHierarchy = "GameObject/RiryTools/" + FindReferencingScripts.Title;
        private const string FindUnusedAssetsProject = "Assets/RiryTools/" + FindUnusedAssets.Title;

        // ---- VRChat tools (also used by RiryToolsVRChatMenus.cs) ------------
        internal const string ConstraintTrainHierarchy = GeneralToolsHierarchy + "Constraint Tools/Train";
        internal const string ConstraintBezierHierarchy = GeneralToolsHierarchy + "Constraint Tools/Bezier";
        internal const string InsertablePropHierarchy = GeneralToolsHierarchy + "Constraint Tools/Insertable prop";
        internal const string DualAxisHierarchy = GeneralToolsHierarchy + "Constraint Tools/Dual axis detector";
        internal const string ThreeAxisHierarchy = GeneralToolsHierarchy + "Constraint Tools/Three axis detector";
        internal const string PhysBoneOverviewHierarchy = GeneralToolsHierarchy + RiryLog.PhysBoneOverview;
        internal const string MenuToolHierarchy = "GameObject/RiryTools/Menu Tools";
        internal const string FindReplaceHierarchy = "GameObject/RiryTools/" + RiryToolsMenuBar.FindReplaceLabel;
        internal const string FindReplaceAssets = "Assets/RiryTools/" + RiryToolsMenuBar.FindReplaceLabel;

        // =====================================================================
        // Project window right-click
        // =====================================================================

        [MenuItem(ImportPreset, false, 2000)]
        private static void ImportPresetItem() { ImportPresetActions.QuickFolderPreset(); }

        [MenuItem(ImportPreset, true)]
        private static bool ImportPresetValid() { return !StopAllToolScripts.Active && (ImportPresetActions.ValidateChooseFolderPreset()); }

        [MenuItem(SaveImportPreset, false, 2001)]
        private static void SaveImportPresetItem() { ImportPresetActions.SaveToLibrary(); }

        [MenuItem(SaveImportPreset, true)]
        private static bool SaveImportPresetValid() { return !StopAllToolScripts.Active && (ImportPresetActions.ValidateSaveToLibrary()); }

        [MenuItem(MaterialCleanerAssets, false, 2002)]
        private static void MaterialCleanerAssetsItem() { MaterialCleanerWindow.OpenSelection(Selection.GetFiltered<UnityEngine.Material>(SelectionMode.Unfiltered)); }

        [MenuItem(MaterialCleanerAssets, true)]
        private static bool MaterialCleanerAssetsValid() { return !StopAllToolScripts.Active && Selection.GetFiltered<UnityEngine.Material>(SelectionMode.Unfiltered).Length > 0; }

        [MenuItem(PrefabCleanerAssets, false, 2003)]
        private static void PrefabCleanerAssetsItem()
        {
            GuidToolBrokenReferenceWindow.ScrubUnusedOverrides(GuidToolReferenceRepair.SelectedFiles());
        }

        [MenuItem(PrefabCleanerAssets, true)]
        private static bool PrefabCleanerAssetsValid() { return !StopAllToolScripts.Active && (GuidToolRegenerate.HasValidSelection()); }

        [MenuItem(GuidRegeneratorAssets, false, 2004)]
        private static void GuidRegeneratorItem() { GuidToolRegeneratePrompts.RegenerateSelectedGuids(); }

        [MenuItem(GuidRegeneratorAssets, true)]
        private static bool GuidRegeneratorValid() { return !StopAllToolScripts.Active && (GuidToolRegenerate.HasValidSelection()); }

        [MenuItem(GuidRepairAssets, false, 2005)]
        private static void GuidRepairItem() { GuidToolReferenceRepair.RepairSelected(); }

        [MenuItem(GuidRepairAssets, true)]
        private static bool GuidRepairValid() { return !StopAllToolScripts.Active && (GuidToolRegenerate.HasValidSelection()); }

        // Project-only tools, after a separator (priority gap) below Animator Tools.
        [MenuItem(FindUnusedAssetsProject, false, 2030)]
        private static void FindUnusedAssetsItem() { FindUnusedAssetsWindow.Open(FindUnusedAssetsScan.SelectedFolder()); }

        [MenuItem(FindUnusedAssetsProject, true)]
        private static bool FindUnusedAssetsValid() { return !StopAllToolScripts.Active && FindUnusedAssetsScan.SelectedFolder() != null; }

        // Animator Tools/Find and Replace is 2010 (RiryToolsVRChatMenus.cs, or below without the VRChat SDK).

        [MenuItem(CleanAnimationKeysAssets, false, 2011)]
        private static void CleanAnimationKeysAssetsItem()
        {
            CleanAnimationKeysWindow.Open(Selection.GetFiltered<UnityEngine.AnimationClip>(SelectionMode.Assets));
        }

        [MenuItem(CleanAnimationKeysAssets, true)]
        private static bool CleanAnimationKeysAssetsValid() { return !StopAllToolScripts.Active && (Selection.GetFiltered<UnityEngine.AnimationClip>(SelectionMode.Assets).Length > 0); }

        [MenuItem(ExtractAnimations, false, 2012)]
        private static void ExtractAnimationsItem() { ImportPresetExtractAnimationWindow.Open(); }

        [MenuItem(AnimationPathRepairAssets, false, 2013)]
        private static void AnimationPathRepairAssetsItem() { AnimationPathRepairWindow.OpenForSelectedClips(); }

        [MenuItem(AnimationPathRepairAssets, true)]
        private static bool AnimationPathRepairAssetsValid() { return !StopAllToolScripts.Active && AnimationPathRepairWindow.ClipsOrFoldersSelected(); }

        [MenuItem(ExtractAnimations, true)]
        private static bool ExtractAnimationsValid()
        {
            if (StopAllToolScripts.Active) return false;
            return ImportPresetAnimations.SelectedModel() != null;
        }

        // =====================================================================
        // Hierarchy right-click (also in the GameObject menu; priorities below 50)
        // =====================================================================

        [MenuItem(BlendshapeSyncHierarchy, false, 10)]
        private static void BlendshapeSyncHierarchyItem()
        {
            EditorApplication.delayCall -= OpenSelectedBlendshapeJob;
            EditorApplication.delayCall += OpenSelectedBlendshapeJob;
        }

        private static void OpenSelectedBlendshapeJob()
        {
            var master = SelectedRenderer();
            if (master != null) BlendshapeSyncJobWindow.OpenNew(master);
        }

        [MenuItem(BlendshapeSyncHierarchy, true)]
        private static bool BlendshapeSyncHierarchyValid() { return !StopAllToolScripts.Active && (SelectedRenderer() != null); }

        // Constraint Tools' tabs are 11-15 and PhysBone and Contact Overview 16 (RiryToolsVRChatMenus.cs, or below without the VRChat SDK).

        [MenuItem(AvatarMigratorHierarchy, false, 17)]
        private static void AvatarMigratorHierarchyItem() { AvatarMigratorWindow.OpenPopup(Selection.activeGameObject); }

        [MenuItem(AvatarMigratorHierarchy, true)]
        private static bool AvatarMigratorHierarchyValid() { return !StopAllToolScripts.Active && (AttachTo.Selected().Count > 0); }

        // Menu Tools is 18 and Animator Tools/Find and Replace 19 (RiryToolsVRChatMenus.cs, or below without the VRChat SDK).

        [MenuItem(ControllerCleanerHierarchy, false, 20)]
        private static void ControllerCleanerHierarchyItem() { ControllerCleanerWindow.OpenForSelection(); }

        [MenuItem(ControllerCleanerHierarchy, true)]
        private static bool ControllerCleanerHierarchyValid()
        {
            return !StopAllToolScripts.Active && AttachTo.Selected().Count > 0 && ControllerCleanerSources.Of(Selection.activeGameObject).Count > 0;
        }

        [MenuItem(AnimationPathRepairHierarchy, false, 21)]
        private static void AnimationPathRepairHierarchyItem() { AnimationPathRepairWindow.OpenForSelection(); }

        [MenuItem(AnimationPathRepairHierarchy, true)]
        private static bool AnimationPathRepairHierarchyValid()
        {
            return !StopAllToolScripts.Active && AttachTo.Selected().Count > 0 && AnimationPathRepairScan.AvatarOf(Selection.activeGameObject) != null;
        }

        // The Hierarchy-only tools, after a separator.

        [MenuItem(AttachToHierarchy, false, 30)]
        private static void AttachToItem() { AttachToWindow.Open(); }

        [MenuItem(AttachToHierarchy, true)]
        private static bool AttachToValid() { return !StopAllToolScripts.Active && (AttachTo.Selected().Count > 0); }

        [MenuItem(InvertGlobalPositionHierarchy, false, 31)]
        private static void InvertGlobalPositionItem()
        {
            // The Hierarchy's right-click calls this once per selected object: run once, for all of them.
            EditorApplication.delayCall -= InvertGlobalPositionPrompts.Run;
            EditorApplication.delayCall += InvertGlobalPositionPrompts.Run;
        }

        [MenuItem(InvertGlobalPositionHierarchy, true)]
        private static bool InvertGlobalPositionValid() { return !StopAllToolScripts.Active && (AttachTo.Selected().Count > 0); }

        [MenuItem(FindReferencingScriptsHierarchy, false, 32)]
        private static void FindReferencingScriptsItem()
        {
            // As above: once for all selected objects.
            EditorApplication.delayCall -= FindReferencingScriptsWindow.Open;
            EditorApplication.delayCall += FindReferencingScriptsWindow.Open;
        }

        [MenuItem(FindReferencingScriptsHierarchy, true)]
        private static bool FindReferencingScriptsValid() { return !StopAllToolScripts.Active && (AttachTo.Selected().Count > 0); }

        // The Skinned Mesh Renderer on the active scene object, or null.
        private static UnityEngine.SkinnedMeshRenderer SelectedRenderer()
        {
            UnityEngine.GameObject selected = Selection.activeGameObject;
            return selected != null && !EditorUtility.IsPersistent(selected) ? selected.GetComponent<UnityEngine.SkinnedMeshRenderer>() : null;
        }

#if !RIRYTOOLS_VRC_CONSTRAINTS
        // =====================================================================
        // VRChat tools without the VRChat SDK
        // With the SDK, these paths belong to RiryToolsVRChatMenus.cs instead. Keep
        // the priorities of both files in step.
        // =====================================================================

        [MenuItem(ConstraintTrainHierarchy, false, 11)]
        private static void ConstraintTrainHierarchyItem() { RiryToolsMenuBar.VrcSdkMissing("Constraint Tools"); }

        [MenuItem(ConstraintTrainHierarchy, true)]
        private static bool ConstraintTrainHierarchyValid() { return !StopAllToolScripts.Active; }

        [MenuItem(ConstraintBezierHierarchy, false, 12)]
        private static void ConstraintBezierHierarchyItem() { RiryToolsMenuBar.VrcSdkMissing("Constraint Tools"); }

        [MenuItem(ConstraintBezierHierarchy, true)]
        private static bool ConstraintBezierHierarchyValid() { return !StopAllToolScripts.Active; }

        [MenuItem(InsertablePropHierarchy, false, 13)]
        private static void InsertablePropHierarchyItem() { RiryToolsMenuBar.VrcSdkMissing("Constraint Tools"); }

        [MenuItem(InsertablePropHierarchy, true)]
        private static bool InsertablePropHierarchyValid() { return !StopAllToolScripts.Active; }

        [MenuItem(DualAxisHierarchy, false, 14)]
        private static void DualAxisHierarchyItem() { RiryToolsMenuBar.VrcSdkMissing("Constraint Tools"); }

        [MenuItem(DualAxisHierarchy, true)]
        private static bool DualAxisHierarchyValid() { return !StopAllToolScripts.Active; }

        [MenuItem(ThreeAxisHierarchy, false, 15)]
        private static void ThreeAxisHierarchyItem() { RiryToolsMenuBar.VrcSdkMissing("Constraint Tools"); }

        [MenuItem(ThreeAxisHierarchy, true)]
        private static bool ThreeAxisHierarchyValid() { return !StopAllToolScripts.Active; }

        [MenuItem(PhysBoneOverviewHierarchy, false, 16)]
        private static void PhysBoneOverviewHierarchyItem() { RiryToolsMenuBar.VrcSdkMissing(RiryLog.PhysBoneOverview); }

        [MenuItem(PhysBoneOverviewHierarchy, true)]
        private static bool PhysBoneOverviewHierarchyValid() { return !StopAllToolScripts.Active; }

        [MenuItem(MenuToolHierarchy, false, 18)]
        private static void MenuToolHierarchyItem() { RiryToolsMenuBar.VrcSdkMissing("Menu Tools"); }

        [MenuItem(MenuToolHierarchy, true)]
        private static bool MenuToolHierarchyValid() { return !StopAllToolScripts.Active; }

        [MenuItem(FindReplaceHierarchy, false, 19)]
        private static void FindReplaceHierarchyItem() { RiryToolsMenuBar.VrcSdkMissing("Find and Replace"); }

        [MenuItem(FindReplaceHierarchy, true)]
        private static bool FindReplaceHierarchyValid() { return !StopAllToolScripts.Active; }

        [MenuItem(FindReplaceAssets, false, 2010)]
        private static void FindReplaceAssetsItem() { RiryToolsMenuBar.VrcSdkMissing("Find and Replace"); }

        [MenuItem(FindReplaceAssets, true)]
        private static bool FindReplaceAssetsValid() { return !StopAllToolScripts.Active; }
#endif
    }
}

// ============================================================================
// GLOSSARY: right-click entries
// Path (priority)                                   -> what it calls (file). Laid out like the Main Menu's tabs.
// ============================================================================
//
// PROJECT WINDOW RIGHT-CLICK (Assets/RiryTools/...)
//   General Tools/Import Presets/Set Folder Import Presets (2000) -> ImportPresetActions.QuickFolderPreset; enabled for a folder
//   General Tools/Import Presets/Save Import Preset (2001) -> ImportPresetActions.SaveToLibrary; enabled for an asset with an importer
//   General Tools/PopUp Tools/Material Cleaner (2002) -> MaterialCleanerWindow.Open with the selected material
//   General Tools/PopUp Tools/Prefab Cleaner (2003) -> GuidToolBrokenReferenceWindow.ScrubUnusedOverrides on the selected files (asks first)
//   General Tools/PopUp Tools/GUID Regenerator (2004) -> GuidToolRegeneratePrompts.RegenerateSelectedGuids on the selection
//   General Tools/PopUp Tools/GUID Repair (2005) -> GuidToolReferenceRepair.RepairSelected -> GuidToolBrokenReferenceWindow
//   Animator Tools/Find and Replace (2010)     -> RiryToolsVRChatMenus.cs, for an animator controller
//   Animator Tools/Clean Animation Keys (2011) -> CleanAnimationKeysWindow.Open with the selected clips
//   Animator Tools/Extract Animations (2012)   -> ImportPresetExtractAnimationWindow.Open; for any model file
//   Animator Tools/Animation Path Repair (2013) -> AnimationPathRepairWindow.OpenForSelectedClips: the selected clips and the clips in
//                                                selected folders, checked against an avatar chosen in the window
//   Find Unused Assets (2030)                  -> FindUnusedAssetsWindow.Open with the one selected folder
//
// HIERARCHY RIGHT-CLICK (GameObject/RiryTools/..., also in the GameObject menu)
//   General Tools/Blendshape Sync (10)          -> BlendshapeSyncJobWindow.OpenNew with the selected Skinned Mesh Renderer as the master
//   General Tools/Constraint Tools/Train (11), Bezier (12), Insertable prop (13), Dual axis detector (14), Three axis detector (15)
//                                                -> RiryToolsVRChatMenus.cs: that tab, filled from the selection
//   General Tools/PhysBone and Contact Overview (16) -> RiryToolsVRChatMenus.cs: PhysBoneOverviewWindow.Open, the selection's avatar
//   General Tools/PopUp Tools/Avatar Migration Assistant (17) -> AvatarMigratorWindow.OpenPopup with the selection's avatar as Source
//   Menu Tools (18)                             -> RiryToolsVRChatMenus.cs: MenuToolWindow.OpenFromHierarchy, the selection's avatar as target
//   Animator Tools/Find and Replace (19)        -> RiryToolsVRChatMenus.cs, with the selected scene object
//   Animator Tools/Controller Cleaner (20)      -> ControllerCleanerWindow.OpenForSelection: the controller of the Animator on the selection
//                                                or its nearest parent with one, else the avatar's (ControllerCleanerSources.Of)
//   Animator Tools/Animation Path Repair (21)   -> AnimationPathRepairWindow.OpenForSelection: the selection's avatar, scanned
//   Attach To (30)                              -> AttachToWindow.Open (Editor/UI/Utilities/AttachToWindow.cs)
//   Invert Global Position (31)                 -> InvertGlobalPositionPrompts.Run (Editor/UI/Utilities/InvertGlobalPositionPrompts.cs),
//                                                once for the whole selection
//   Find scripts that reference this (32)       -> FindReferencingScriptsWindow.Open (Editor/UI/Utilities/FindReferencingScriptsWindow.cs)
//   Without the VRChat SDK, the VRChat entries show the "VRCSDK not found" popup (this file).
//   SelectedRenderer      The Skinned Mesh Renderer on the active scene object.
// ============================================================================
