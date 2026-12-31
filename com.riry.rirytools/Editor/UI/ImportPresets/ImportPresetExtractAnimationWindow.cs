using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The Extract Animation window: Target, Destination, Automatically clean keys
    /// (with Configure and Save animation extract settings), Automatically extract
    /// animations, and Extract. Changes are saved to the target's settings file while they differ
    /// from the defaults (Editor/ImportPresets/ImportPresetAnimationExtraction.cs); extraction is in
    /// Editor/ImportPresets/ImportPresetAnimations.cs.
    /// </summary>
    internal sealed class ImportPresetExtractAnimationWindow : RiryToolUndoWindow
    {
        [SerializeField] private GameObject target;
        [SerializeField] private ImportPresetAnimationExtraction settings = new ImportPresetAnimationExtraction();
        // The Configure window: Clean Animation Keys working on these settings.
        [SerializeField] private CleanAnimationKeysWindow configure;

        internal static void Open()
        {
            ImportPresetExtractAnimationWindow window = ToolWindow.Open<ImportPresetExtractAnimationWindow>("Extract Animation", true);
            window.minSize = new Vector2(420.0f, 190.0f);
            window.UseSelection();
            window.Show();
        }

        internal ImportPresetAnimationExtraction Settings
        {
            get { return settings; }
        }

        private string TargetPath
        {
            get { return target != null ? AssetDatabase.GetAssetPath(target) : null; }
        }

        /// <summary>Main Menu tab: takes the selected model, as Open does.</summary>
        internal void ShowSelection()
        {
            UseSelection();
        }

        private void OnSelectionChange()
        {
            if (StopAllToolScripts.Active) return;
            if (UseSelection()) Repaint();
        }

        // How many models were selected when the target was taken from the selection.
        [NonSerialized] private int selectedModels;

        // A model selected in the Project window becomes the target.
        private bool UseSelection()
        {
            string path = ImportPresetAnimations.SelectedModel(out int count);
            if (path == null) return false;
            bool noted = selectedModels != count;
            selectedModels = count;
            if (path == TargetPath) return noted;
            SetTarget(AssetDatabase.LoadMainAssetAtPath(path) as GameObject);
            return true;
        }

        private const string SettingsUndo = "Extract Animation settings";
        // The clips this window wrote, saved again after Undo and Redo.
        [SerializeField] private List<string> extracted = new List<string>();
        // The target as last chosen: picking a model is not an Undo step, so Undo never switches it back (OnUndoRedo).
        [NonSerialized] private GameObject keptTarget;

        protected override void OnEnable()
        {
            keptTarget = target;
            Remember();
            base.OnEnable();
        }

        // A setting put back by Undo or Redo is saved to the settings file, as the edit was. A step recorded for an earlier
        // target leaves the current target and its file as they are.
        protected override void OnUndoRedo()
        {
            // A clip brought back is saved, so its file is the clip shown and the next Extract asks about it.
            foreach (string clip in extracted)
            {
                var brought = AssetDatabase.LoadAssetAtPath<AnimationClip>(clip);
                if (brought != null) AssetDatabase.SaveAssetIfDirty(brought);
            }
            if (target != keptTarget) SetTarget(keptTarget);
            else if (target != null && !ReadAgain() && JsonUtility.ToJson(settings) != savedSettings) SettingsChanged();
            Repaint();
        }

        // The settings and the file as this window last read or wrote them.
        [NonSerialized] private string savedSettings;
        [NonSerialized] private string savedFile;

        private void Remember()
        {
            string path = TargetPath;
            savedSettings = JsonUtility.ToJson(settings);
            savedFile = path != null ? ImportPresetAnimationExtraction.FileText(path) : null;
        }

        // Another window or Git changed the file: its settings are taken over. True when it did.
        private bool ReadAgain()
        {
            string path = TargetPath;
            if (path == null || savedSettings == null || ImportPresetAnimationExtraction.FileText(path) == savedFile) return false;
            ReadSettings(path);
            return true;
        }

        // Configure edits this window's settings, so it closes with it.
        private void OnDestroy()
        {
            if (configure != null) configure.Close();
        }

        private void OnFocus()
        {
            if (!StopAllToolScripts.Active && ReadAgain()) Repaint();
        }

        private void ReadSettings(string path)
        {
            settings = (path != null ? ImportPresetAnimationExtraction.Load(path) : null) ?? new ImportPresetAnimationExtraction();
            if (path != null && settings.Destination.Length == 0)
                settings.Destination = ImportPresetAnimations.AnimationsFolder(path);
            Remember();
        }

        private void SetTarget(GameObject model)
        {
            TakeTyped();
            target = model;
            keptTarget = model;
            ReadSettings(TargetPath);
            if (configure != null) configure.Close();
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            EditorGUILayout.Space(6.0f);
            var chosen = (GameObject)EditorGUILayout.ObjectField(new GUIContent("Target",
                "The FBX or other model file to extract the clips from. Filled from the Project window selection."),
                target, typeof(GameObject), false);
            if (chosen != target)
            {
                if (chosen == null || AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(chosen)) is ModelImporter)
                {
                    selectedModels = 0;
                    SetTarget(chosen);
                }
                GUIUtility.ExitGUI();
            }

            if (selectedModels > 1 && target != null)
                EditorGUILayout.HelpBox(selectedModels + " models are selected; only " + target.name + " is extracted.", MessageType.Info);

            string path = TargetPath;
            using (new EditorGUI.DisabledScope(path == null))
            {
                EditorGUI.BeginChangeCheck();
                bool browse;
                using (new EditorGUILayout.HorizontalScope())
                {
                    // Taken over on Enter, when the field loses the focus, and by Extract, not per letter (each change is saved).
                    if (typed != null && (!EditorGUIUtility.editingTextField || GUI.GetNameOfFocusedControl() != DestinationField)) TakeTyped();
                    GUI.SetNextControlName(DestinationField);
                    string shown = typed ?? settings.Destination;
                    string edited = EditorGUILayout.TextField(new GUIContent("Destination",
                        "Folder the clips are written to. Default: Animations in the target's folder.\n\n" + shown), shown);
                    if (edited != shown) typed = edited;
                    browse = GUILayout.Button("Browse", GUILayout.Width(70.0f));
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    settings.AutoClean = RiryToolGUI.Set(this, SettingsUndo, settings.AutoClean, EditorGUILayout.ToggleLeft(new GUIContent("Automatically clean keys",
                        "Clean the extracted clips with Clean Animation Keys. Configure sets what is kept."), settings.AutoClean));
                    if (settings.AutoClean && GUILayout.Button("Configure", GUILayout.Width(90.0f))) OpenConfigure(path);
                }
                if (settings.AutoClean)
                {
                    settings.SaveCleanSettings = RiryToolGUI.Set(this, SettingsUndo, settings.SaveCleanSettings, EditorGUILayout.ToggleLeft(
                        new GUIContent("Save animation extract settings",
                        "Use the cleaning settings for automatic extraction too."),
                        settings.SaveCleanSettings));
                    if (!settings.SaveCleanSettings && settings.AutoExtract)
                        EditorGUILayout.LabelField("Automatic extraction doesn't clean while this is off.", EditorStyles.wordWrappedMiniLabel);
                }
                settings.AutoExtract = RiryToolGUI.Set(this, SettingsUndo, settings.AutoExtract, EditorGUILayout.ToggleLeft(
                    new GUIContent("Automatically extract animations",
                    "Always extract the Generic clips before the Humanoid or other import preset set for the folder is applied."),
                    settings.AutoExtract));
                if (EditorGUI.EndChangeCheck()) SettingsChanged();
                if (browse)
                {
                    TakeTyped();
                    string folder = AssetFolderPanel.Choose("Folder for the extracted clips", "Extract Animation", settings.Destination);
                    if (folder != null)
                    {
                        settings.Destination = RiryToolGUI.Set(this, SettingsUndo, settings.Destination, folder);
                        SettingsChanged();
                    }
                    RiryToolGUI.ExitAfterModal();
                }

                string problem = path != null ? ImportPresetAnimations.DestinationProblem(ImportPresetAnimations.Normalized(typed ?? settings.Destination)) : null;
                if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Error);

                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(problem != null))
                {
                    if (GUILayout.Button("Extract", GUILayout.Height(28.0f))) { TakeTyped(); GUI.FocusControl(null); Extract(path); RiryToolGUI.ExitAfterModal(); }
                }
                EditorGUILayout.Space(6.0f);
            }
        }

        private const string DestinationField = "RiryTools.ExtractAnimation.Destination";
        // The text in Destination while it is being typed, else null.
        [NonSerialized] private string typed;

        // Makes the typed text the Destination (empty: the default folder) and saves it.
        private void TakeTyped()
        {
            string path = TargetPath;
            string folder = typed != null ? ImportPresetAnimations.Normalized(typed) : null;
            typed = null;
            if (path == null || folder == null) return;
            if (folder.Length == 0) folder = ImportPresetAnimations.AnimationsFolder(path);
            if (folder == settings.Destination) return;
            settings.Destination = RiryToolGUI.Set(this, SettingsUndo, settings.Destination, folder);
            SettingsChanged();
        }

        private void OnLostFocus()
        {
            if (!StopAllToolScripts.Active) TakeTyped();
        }

        // The Configure window lists the clips already extracted to Destination, or before the first Extract the model's
        // own (read-only: for the preview and the whitelist's suggestions).
        private void OpenConfigure(string path)
        {
            if (configure == null) configure = CleanAnimationKeysWindow.OpenFor(this, Path.GetFileName(path));
            List<AnimationClip> clips = ImportPresetAnimations.ExtractedClips(path, ImportPresetAnimations.Destination(path, settings));
            configure.Add(clips.Count > 0 ? clips : ImportPresetAnimations.Clips(path));
            configure.Focus();
        }

        /// <summary>Saves the settings file (or removes it when there is nothing to keep).</summary>
        internal void SettingsChanged()
        {
            string path = TargetPath;
            if (path == null) return;
            try
            {
                ImportPresetAnimationExtraction.Save(path, settings);
                Remember();
            }
            catch (Exception exception)
            {
                RiryLog.Exception(RiryLog.ImportPresets, "Extract Animation could not save " + ImportPresetAnimationExtraction.PathFor(path), exception);
                EditorUtility.DisplayDialog("Extract Animation", "Could not save " + ImportPresetAnimationExtraction.PathFor(path) +
                    ":\n" + exception.Message, "OK");
                RiryToolGUI.ExitAfterModal();
            }
        }

        // Whether to replace files that were edited or not made by this tool; null cancels (also Escape).
        private static bool? AskReplace(List<string> files)
        {
            const int Shown = 10;
            string names = string.Join("\n", files.Take(Shown).Select(file => file +
                (AssetDatabase.LoadAssetAtPath<AnimationClip>(file) == null ? " (not an animation)" : "")));
            int answer = EditorUtility.DisplayDialogComplex("Extract Animation", files.Count + " file(s) were edited or not created by this tool:\n\n" +
                names + (files.Count > Shown ? "\nand " + (files.Count - Shown) + " more" : "") + "\n\nReplace them too?", "Replace", "Cancel", "Keep");
            return answer == 1 ? (bool?)null : answer == 0;
        }

        private void Extract(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return;
            try
            {
                extracted = extracted.Union(ImportPresetAnimations.Extract(importer, settings, AskReplace)).ToList();
            }
            catch (Exception exception)
            {
                RiryLog.Exception(RiryLog.ImportPresets, "Animation extraction failed for " + path, exception, target);
                EditorUtility.DisplayDialog("Extract Animation", "Extraction failed:\n" + exception.Message, "OK");
            }
            if (configure != null)
            {
                configure.Add(ImportPresetAnimations.ExtractedClips(path, ImportPresetAnimations.Destination(path, settings)));
                configure.Repaint();
            }
        }
    }
}

// ============================================================================
// GLOSSARY: Extract Animation window
// Menu entries (Tools > RiryTools > Animator Tools > Extract Animations and Project right-click) are in RiryToolsMenuBar.cs and RiryToolsRightClickMenu.cs.
// ============================================================================
//
// ImportPresetExtractAnimationWindow (this file)
//   target                   GameObject  The model (FBX or other model file); filled from the Project window selection.
//   settings                 ImportPresetAnimationExtraction  Destination, the three toggles, the cleaning options and whitelist.
//   configure                CleanAnimationKeysWindow  The Configure window, sharing settings.CleanOptions and settings.Whitelist.
//   Open()                   Opens the window with the selected model.
//   ShowSelection()          The same for the Main Menu tab.
//   UseSelection() / SetTarget(model)  Changes the target and loads its settings file, or the defaults.
//   selectedModels           How many models were selected; the window says which one it took.
//   OnGUI()                  Target; Destination with Browse; Automatically clean keys with Configure; Save animation extract
//                            settings (only while cleaning); Automatically extract animations; Extract.
//   OpenConfigure(path)      Opens Clean Animation Keys for these settings, listing the clips already in Destination,
//                            or the model's own before the first Extract.
//   OnDestroy()              Closes Configure.
//   SettingsChanged()        ImportPresetAnimationExtraction.Save: writes or removes the settings file.
//   SettingsUndo             "Extract Animation settings": Destination and the three toggles are recorded (RiryToolGUI.Set), like
//                            the Configure window's options on this window; OnUndoRedo saves the file again when this window's settings
//                            changed. keptTarget: the
//                            model as last chosen; a step recorded for an earlier target does not switch it back.
//   AskReplace(files)        Names up to 10 edited or foreign files: Replace, Keep, or Cancel (Escape).
//   extracted                The clips this window wrote; OnUndoRedo saves them again.
//   typed / TakeTyped        The text being typed in Destination; taken over on Enter, focus loss, Browse and Extract.
//   Remember / ReadAgain / ReadSettings  The settings and file text as last read or written; reads the file again when it
//                            changed on disk (OnFocus, OnUndoRedo).
//   Extract(path)            ImportPresetAnimations.Extract with these settings.
//
// ImportPresetAnimationExtraction (Editor/ImportPresets/ImportPresetAnimationExtraction.cs)
//   ".<model>_ani-extract.json~" beside the model: no .meta (Unity skips "." and "~" names), hidden on Windows.
//   Worth(model)             Any setting differs from its default: only then the file exists.
//   SaveCleanSettings        Automatic extraction cleans too.
//   Load(model) / Save(model, settings)  Reads; writes or deletes (not when write-protected), then git add (and queued for Sync when it is on).
//
// ImportPresetOwnedFiles (Editor/ImportPresets/ImportPresetOwnedFiles.cs)
//   Library/RiryTools/ImportPresets/owned.txt: "path<TAB>length<TAB>ticks[<TAB>model GUID]" per file this tool wrote.
//   IsUnchanged(path)        Still as written: replaced automatically. Record(path, owner) stores a clip's model GUID.
//   OwnedByOther(path, owner)  A clip extracted from another model (still in the project): never replaced, even when the
//                            Extract dialog's Replace is chosen; reported with that model (OwnerPath) as kept.
