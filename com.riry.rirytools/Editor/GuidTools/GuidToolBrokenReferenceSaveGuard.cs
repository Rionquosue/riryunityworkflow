using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Interrupts saving a scene, or the prefab open in Prefab Mode, that holds broken
    /// asset references in memory (references whose asset GUID no longer exists): the
    /// save goes ahead only after CONTINUE ANYWAY is clicked three times
    /// (GuidToolBrokenSaveWindow). Missing scripts are not counted. Only the open scene or prefab
    /// being saved is checked, and nothing is checked while a scene is loading
    /// (GuidToolBrokenReferenceMonitor.Loading).
    /// </summary>
    internal sealed class GuidToolBrokenReferenceSaveGuard : AssetModificationProcessor
    {
        private static string[] OnWillSaveAssets(string[] paths)
        {
            if (StopAllToolScripts.Active) return paths;
            if (GuidToolBrokenReferenceMonitor.Loading) return paths;
            var allowed = new List<string>();
            foreach (string path in paths)
            {
                // Ignored references (GuidToolIgnoredReferences) neither block the save nor warn.
                HashSet<string> ignored = GuidToolIgnoredReferences.All();
                List<BrokenReference> broken = FindBroken(path).FindAll(reference => reference.Guid == null || !ignored.Contains(reference.Guid));
                if (broken.Count > 0 && !GuidToolBrokenSaveWindow.Confirm(path, Describe(broken)))
                {
                    RiryLog.Warn(RiryLog.GuidTools, GuidToolReferenceRepair.Title + ": saving " + path + " was aborted; it has " + broken.Count +
                        " broken asset reference(s). Repair them with Tools > RiryTools > GUID Tools.", AssetDatabase.LoadMainAssetAtPath(path));
                    continue;
                }
                allowed.Add(path);
            }
            return allowed.ToArray();
        }

        /// <summary>One broken reference: where it is used, and the missing asset's GUID (null when Unity does not know it).</summary>
        internal sealed class BrokenReference
        {
            internal string Where;
            internal string Guid;
        }

        /// <summary>Broken asset references in the loaded scene or Prefab Mode prefab at the path; none when it is not open.</summary>
        internal static List<BrokenReference> FindBroken(string path)
        {
            var roots = new List<GameObject>();
            if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                if (scene.IsValid() && scene.isLoaded) roots.AddRange(scene.GetRootGameObjects());
            }
            else if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
                if (stage != null && stage.assetPath == path) roots.Add(stage.prefabContentsRoot);
            }
            var broken = new List<BrokenReference>();
            HashSet<string> missingFields = null;
            foreach (GameObject root in roots)
            {
                foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
                {
                    string objectPath = HierarchyPath.Of(transform);
                    if (PrefabUtility.IsPrefabAssetMissing(transform.gameObject))
                        broken.Add(new BrokenReference { Where = objectPath + " > Prefab", Guid = MissingPrefabGuid(transform.gameObject) });
                    foreach (Component component in transform.GetComponents<Component>())
                    {
                        // A missing script shows as a null component; scripts are not in scope yet.
                        if (component == null) continue;
                        foreach (SerializedProperty property in SerializedReferences.Each(new SerializedObject(component), SerializedReferences.Script))
                        {
                            // A reference to an asset that is gone keeps its instance ID but has no object.
                            if (!SerializedReferences.IsMissing(property)) continue;
                            string guid;
                            if (!PointsAtMissingAsset(property, path, ref missingFields, out guid)) continue;
                            broken.Add(new BrokenReference
                            {
                                Where = objectPath + " > " + ObjectNames.NicifyVariableName(component.GetType().Name) + " > " +
                                    FieldName(property.propertyPath),
                                Guid = guid
                            });
                        }
                    }
                }
            }
            return broken;
        }

        /// <summary>
        /// Whether an empty reference is a broken GUID: its asset GUID no longer exists. An
        /// empty reference whose GUID still exists, such as one left over from a scene opened
        /// earlier, is not broken. One with no GUID to look up (a missing scene object looks the
        /// same in memory) counts only when the file on disk holds a missing GUID under the same
        /// field name; a reference to a scene object is saved without a GUID, so it never does.
        /// </summary>
        private static bool PointsAtMissingAsset(SerializedProperty property, string path, ref HashSet<string> missingFields, out string guid)
        {
            long localId;
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(property.objectReferenceInstanceIDValue, out guid, out localId) && !string.IsNullOrEmpty(guid))
                return GuidToolReferenceRepair.IsMissing(guid);
            guid = null;
            if (missingFields == null) missingFields = MissingFieldNames(path);
            return missingFields.Contains(FieldKey(property.propertyPath));
        }

        // The field a property path ends in, as the file names it: "content.actions.Array.data[2].renderer2" is "renderer2",
        // "m_Materials.Array.data[0]" is "m_Materials".
        private static string FieldKey(string propertyPath)
        {
            string[] parts = Regex.Replace(propertyPath, @"\.Array\.data\[\d+\]", "").Split('.');
            return parts[parts.Length - 1];
        }

        // The prefab asset a prefab instance came from, read from its instance's source reference.
        private static string MissingPrefabGuid(GameObject instance)
        {
            Object handle = PrefabUtility.GetPrefabInstanceHandle(instance);
            if (handle == null) return null;
            SerializedProperty source = new SerializedObject(handle).FindProperty("m_SourcePrefab");
            string guid;
            long localId;
            return source != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source.objectReferenceInstanceIDValue, out guid, out localId) &&
                !string.IsNullOrEmpty(guid) ? guid : null;
        }

        // "m_Materials.Array.data[0]" as "Materials[0]".
        private static string FieldName(string propertyPath)
        {
            var parts = new List<string>();
            foreach (string part in propertyPath.Replace(".Array.data[", "[").Split('.')) parts.Add(ObjectNames.NicifyVariableName(part));
            return string.Join(".", parts);
        }

        /// <summary>
        /// "Skin.mat in Avatar/Body > Mesh Renderer > Materials[0] (GUID:...)" for each reference: the
        /// missing asset's last known name from the GUID remap ledger or Git history, or "Unknown asset".
        /// </summary>
        private static List<string> Describe(List<BrokenReference> broken)
        {
            var guids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (BrokenReference reference in broken)
            {
                if (reference.Guid != null) guids.Add(reference.Guid);
            }
            Dictionary<string, string> names = GuidToolReferenceRepair.LastKnownNames(guids);
            var lines = new List<string>();
            foreach (BrokenReference reference in broken)
            {
                string name;
                if (reference.Guid == null || !names.TryGetValue(reference.Guid, out name)) name = "Unknown asset";
                lines.Add(name + " in " + reference.Where + " (GUID:" + (reference.Guid ?? "unknown") + ")");
            }
            return lines;
        }

        /// <summary>
        /// The field names that hold a missing GUID in the file on disk: the key of the line
        /// ("material: {fileID: 2100000, guid: ...}"), the key a list item sits under
        /// ("m_Materials:" above "- {fileID: ..., guid: ...}"), or, for a prefab instance's
        /// override ("objectReference: {...}"), the field its propertyPath ends in.
        /// </summary>
        private static HashSet<string> MissingFieldNames(string path)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            string fullPath = System.IO.Path.Combine(RiryToolsPaths.ProjectRoot, path);
            if (!System.IO.File.Exists(fullPath) || !GuidToolRegenerate.LooksLikeText(fullPath, new byte[4096])) return names;
            byte[] bytes = System.IO.File.ReadAllBytes(fullPath);
            string text = System.Text.Encoding.UTF8.GetString(bytes);
            foreach (KeyValuePair<long, string> reference in GuidToolReferenceRepair.FindGuidReferences(bytes))
            {
                if (!GuidToolReferenceRepair.IsMissing(reference.Value)) continue;
                string name = FieldAt(text, System.Text.Encoding.UTF8.GetCharCount(bytes, 0, (int)Math.Min(reference.Key, bytes.Length)));
                if (name != null) names.Add(name);
            }
            return names;
        }

        private static readonly Regex KeyLine = new Regex(@"^(\s*)(- )?([A-Za-z_][\w]*):");
        private static readonly Regex PropertyPathLine = new Regex(@"^\s*(?:- )?propertyPath: (\S+)");

        // The field name of the line holding the character at index.
        private static string FieldAt(string text, int index)
        {
            int start = text.LastIndexOf('\n', Math.Max(0, Math.Min(index, text.Length) - 1)) + 1;
            int end = text.IndexOf('\n', start);
            string line = (end < 0 ? text.Substring(start) : text.Substring(start, end - start)).TrimEnd('\r');
            Match key = KeyLine.Match(line);
            if (key.Success && key.Groups[3].Value != "objectReference") return key.Groups[3].Value;
            int indent = line.Length - line.TrimStart().Length;
            // A list item, or a prefab override's objectReference: walk up to the line that names it.
            for (int lineEnd = start - 1; lineEnd > 0;)
            {
                int lineStart = text.LastIndexOf('\n', lineEnd - 1) + 1;
                string above = text.Substring(lineStart, lineEnd - lineStart).TrimEnd('\r');
                if (above.StartsWith("---", StringComparison.Ordinal)) return null;
                Match path = PropertyPathLine.Match(above);
                if (key.Success && path.Success) return FieldKey(path.Groups[1].Value);
                // Unity writes a list's items at its key's indent: "m_Materials:" then "- {...}" below it.
                Match parent = KeyLine.Match(above);
                if (!key.Success && parent.Success && parent.Groups[1].Value.Length <= indent && above.TrimEnd().EndsWith(":", StringComparison.Ordinal))
                    return parent.Groups[3].Value;
                lineEnd = lineStart - 1;
            }
            return null;
        }
    }
}

// ============================================================================
// GLOSSARY: Broken reference save guard
// ============================================================================
//
// GuidToolBrokenReferenceSaveGuard / GuidToolBrokenSaveWindow (Editor/GuidTools/GuidToolBrokenReferenceSaveGuard.cs, Editor/UI/GuidTools/GuidToolBrokenSaveWindow.cs): interrupt saving a scene or
//   Prefab Mode prefab with broken asset references (FindBroken: empty references whose GUID is missing; one
//   with no GUID, which a missing scene object also is, only when the file holds a missing GUID under the same
//   field name: MissingFieldNames, FieldAt, FieldKey),
//   listing each as "<last known name> in <object > component > field> (GUID:...)";
//   CONTINUE ANYWAY needs three clicks ([2], [1]). Skipped while GuidToolBrokenReferenceMonitor.Loading.
