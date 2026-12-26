using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Tools > RiryTools > General Tools > PopUp Tools > Material Cleaner: scans one material, materials in open scenes, or every material in the project
    /// for texture, float, integer and color entries their shader does not have (MaterialCleaner), and removes them on Clean (one Ctrl+Z per click).
    /// </summary>
    internal sealed class MaterialCleanerWindow : EditorWindow
    {
        [SerializeField] private Material material;
        [SerializeField] private Vector2 scroll;
        [NonSerialized] private List<MaterialCleaner.Result> results = new List<MaterialCleaner.Result>();
        [NonSerialized] private string scanned = "";
        // True when the last scan was the Material field's one material: only then is Clean broken overrides offered.
        [NonSerialized] private bool single;

        internal static void Open()
        {
            Open(null);
        }

        // The Project window's Material Cleaner: a selected material fills the Material field.
        internal static void Open(Material selected)
        {
            var window = GetWindow<MaterialCleanerWindow>();
            window.minSize = new Vector2(320f, 240f);
            window.titleContent = new GUIContent(MaterialCleaner.Title);
            if (selected != null) window.material = selected;
            window.Show();
        }

        // Broken References' Material Cleaner: the material whose shader doesn't use a broken texture slot fills the Material
        // field and is scanned, as Scan would.
        internal static void OpenSelection(Material[] selected)
        {
            if (selected.Length == 0) return;
            Open(selected[0]);
            var window = GetWindow<MaterialCleanerWindow>();
            window.Scan(selected.Distinct().ToList(), "the selection");
            window.single = selected.Length == 1;
            window.scroll = Vector2.zero;
        }

        internal static void OpenScanned(Material material)
        {
            Open(material);
            var window = GetWindow<MaterialCleanerWindow>();
            window.Scan(new List<Material> { material }, material.name);
            window.single = true;
        }

        private void OnEnable() => Undo.undoRedoPerformed += RefreshResults;
        private void OnDisable() => Undo.undoRedoPerformed -= RefreshResults;

        private void RefreshResults()
        {
            results = results.Where(row => row.Material != null).Select(row => MaterialCleaner.Scan(row.Material)).ToList();
            Repaint();
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            EditorGUILayout.Space(4f);
            material = AssetCleanupResults.Sources("Material", material, picked =>
                {
                    Scan(new List<Material> { picked }, picked.name);
                    single = true;
                },
                "Scan scene materials", () => Scan(MaterialCleanerSources.InOpenScenes(), "the open scenes"),
                "Scan all materials in project", () => Scan(MaterialCleanerSources.InProject(), "the project"));
            if (scanned.Length == 0) return;

            scroll = AssetCleanupResults.Results(results, r => r.Material, r => r.Stale.Count, r => StaleTooltip(r.Stale),
                dirty => results.Count + " material(s) in " + scanned + ", " + dirty + " with entries their shader doesn't have", Clean, scroll,
                "Unused properties will be removed, including settings saved for other shaders.",
                r => MaterialShaderProperties.ShaderOf(r.Material) == null ? "Shader missing" : "Nothing unused");

            // Per material only, so a scan of many materials can't clear references by accident.
            MaterialCleaner.Result one = single && results.Count == 1 ? results[0] : null;
            if (one == null || one.Material == null) return;
            if (one.Unavailable.Count > 0)
                EditorGUILayout.HelpBox("Textures failed to import or could not be verified. Kept: " +
                    string.Join(", ", one.Unavailable), MessageType.Warning);
            if (one.Broken.Count == 0) return;
            EditorGUILayout.HelpBox(one.Broken.Count + " texture slot(s) reference a texture that no longer exists in the project: " +
                string.Join(", ", one.Broken) + ".", MessageType.Warning);
            if (GUILayout.Button(new GUIContent("Clean broken overrides", "Set those textures to None; the slots stay."))) CleanBroken(one);
        }

        // The first 10 names, one per line. A tooltip as one line of thousands of names is wider than a native window can be,
        // and Unity crashes drawing it.
        private static string StaleTooltip(List<string> names)
        {
            return string.Join("\n", names.Take(10)) + (names.Count > 10 ? "\nand " + (names.Count - 10) + " more" : "");
        }

        // One undo step; the log lists the slots cleared.
        private bool StillCurrent(MaterialCleaner.Result result)
        {
            if (result.Material == null) return false;
            string path = AssetDatabase.GetAssetPath(result.Material);
            if (!string.IsNullOrEmpty(path) && !EditorUtility.IsDirty(result.Material) &&
                !AssetDatabase.LoadAllAssetsAtPath(path).Any(item => item != null && EditorUtility.IsDirty(item)))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var current = MaterialCleaner.Scan(result.Material);
            if (current.Shader == result.Shader && current.Stale.SequenceEqual(result.Stale) &&
                current.Broken.SequenceEqual(result.Broken)) return true;
            int index = results.IndexOf(result);
            if (index >= 0) results[index] = current;
            RiryLog.Warn(RiryLog.MaterialCleaner, "Material changed. Review the updated list before cleaning " +
                AssetDatabase.GetAssetPath(result.Material));
            Repaint();
            return false;
        }

        private void CleanBroken(MaterialCleaner.Result result)
        {
            if (!StillCurrent(result)) return;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(MaterialCleaner.Title);
            List<string> cleared = MaterialCleaner.CleanBroken(result);
            Undo.CollapseUndoOperations(group);
            if (cleared.Count == 0) return;
            RiryLog.Info(RiryLog.MaterialCleaner, "Set " + cleared.Count + " broken texture reference(s) to None in " +
                AssetDatabase.GetAssetPath(result.Material) + ": " + string.Join(", ", cleared));
        }

        private void Scan(List<Material> materials, string where)
        {
            results = new List<MaterialCleaner.Result>();
            bool complete = RiryToolGUI.ProgressEach(MaterialCleaner.Title, materials, material => "Scanning " + material.name,
                material => results.Add(MaterialCleaner.Scan(material)));
            scanned = complete ? where : where + " (cancelled: " + results.Count + " of " + materials.Count + ")";
            single = false;
            if (Event.current != null) GUI.FocusControl(null);
            RiryLog.Info(RiryLog.MaterialCleaner, "Scanned " + results.Count + " material(s) in " + scanned + ": " +
                results.Count(r => r.Stale.Count > 0) + " with entries their shader doesn't have.");
        }

        // One undo step for the click; the log lists what was removed.
        private void Clean(List<MaterialCleaner.Result> chosen)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(MaterialCleaner.Title);
            var lines = new List<string>();
            int count = 0;
            try
            {
                foreach (MaterialCleaner.Result result in chosen.ToArray())
                {
                    string path = "(missing material)";
                    try
                    {
                        if (result?.Material == null) continue;
                        path = result.Material.name + " (instance " + result.Material.GetInstanceID() + ")";
                        string assetPath = AssetDatabase.GetAssetPath(result.Material);
                        if (!string.IsNullOrEmpty(assetPath))
                            path = AssetDatabase.IsMainAsset(result.Material) ? assetPath : assetPath + " / " + result.Material.name;
                        if (!StillCurrent(result)) continue;
                        List<string> removed = MaterialCleaner.Clean(result);
                        if (removed.Count == 0) continue;
                        count += removed.Count;
                        lines.Add(path + ": " + string.Join(", ", removed));
                    }
                    catch (Exception exception)
                    {
                        RiryLog.Exception(RiryLog.MaterialCleaner, "Cleaning failed for " + path, exception);
                    }
                }
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
            }
            if (count == 0) return;
            RiryLog.Info(RiryLog.MaterialCleaner, "Removed " + count + " texture, float, integer and color entr(ies) their shader doesn't have from " + lines.Count + " material(s):\n" +
                string.Join("\n", lines));
        }
    }
}

// ============================================================================
// GLOSSARY: Material Cleaner window
// ============================================================================
//
// MaterialCleanerWindow (this file)
//   Open()                   The window (Main Menu's General Tools > PopUp Tools sub-tab).
//   Open(selected)           The window with that material in the Material field (Project right-click).
//   OpenScanned(material)    Broken References' Material Cleaner on a redundant texture slot: the material in the field,
//                            scanned as one (single).
//   OnGUI                    Material field + Scan, Scan scene materials, Scan all materials in project, Clean all, a row per
//                            material (path, stale count, Clean) through AssetCleanupResults.
//   StaleTooltip(names)      A row's tooltip: the first 10 unused entries, one per line, then "and n more". One line of
//                            thousands of names made a tooltip wider than a native window can be, and Unity crashed.
//   Scan(materials, where) / Clean(chosen)  MaterialCleaner on each; Clean is one undo group and logs the entries removed.
//   single                   The last scan was the Material field's material.
//   CleanBroken(result)      Clean broken overrides, shown at the bottom only for that one material when it has broken
//                            texture references: sets them to None in one undo group and logs the slots.
