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
        // Only an explicit Continue applies to later auto-saves of this open prefab.
        // Reopening the same asset creates a different stage and root.
        private static PrefabStage confirmedStage;
        private static GameObject confirmedRoot;

        private static string[] OnWillSaveAssets(string[] paths)
        {
            if (StopAllToolScripts.Active) return paths;
            if (GuidToolBrokenReferenceMonitor.Loading) return paths;
            var allowed = new List<string>();
            foreach (string path in paths)
            {
                PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
                bool savingStage = stage != null && stage.assetPath == path;
                if (savingStage && stage == confirmedStage && confirmedRoot != null && stage.prefabContentsRoot == confirmedRoot)
                {
                    allowed.Add(path);
                    continue;
                }
                // Ignored references (GuidToolIgnoredReferences) neither block the save nor warn.
                HashSet<string> ignored = GuidToolIgnoredReferences.All();
                List<BrokenReference> broken = FindBroken(path).FindAll(reference => reference.Guid == null || !ignored.Contains(reference.Guid));
                if (broken.Count > 0 && !GuidToolBrokenSaveWindow.Confirm(path, Describe(broken)))
                {
                    RiryLog.Warn(RiryLog.GuidTools, GuidToolReferenceRepair.Title + ": saving " + path + " was aborted; it has " + broken.Count +
                        " broken asset reference(s). Repair them with Tools > RiryTools > General Tools > PopUp Tools > GUID Broken Reference Checker.", AssetDatabase.LoadMainAssetAtPath(path));
                    continue;
                }
                if (broken.Count > 0 && savingStage)
                {
                    confirmedStage = stage;
                    confirmedRoot = stage.prefabContentsRoot;
                }
                if (broken.Count > 0)
                    RiryLog.Warn(RiryLog.GuidTools, GuidToolReferenceRepair.Title + ": saving " + path + " anyway (CONTINUE ANYWAY) with " + broken.Count +
                        " broken asset reference(s).", AssetDatabase.LoadMainAssetAtPath(path));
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
                else if (!scene.IsValid())
                {
                    // Save As supplies the destination before Unity changes the loaded scene path.
                    Scene active = SceneManager.GetActiveScene();
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        Scene candidate = SceneManager.GetSceneAt(i);
                        if (candidate.isLoaded && (candidate == active || candidate.isDirty))
                            roots.AddRange(candidate.GetRootGameObjects());
                    }
                }
            }
            else if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
                if (stage != null && stage.assetPath == path) roots.Add(stage.prefabContentsRoot);
            }
            var broken = new List<BrokenReference>();
            var files = new Dictionary<string, GuidToolMissingFields>(StringComparer.OrdinalIgnoreCase);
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
                        List<KeyValuePair<string, long>> documents = null;
                        foreach (SerializedProperty property in SerializedReferences.Each(new SerializedObject(component), SerializedReferences.Script))
                        {
                            // A reference to an asset that is gone keeps its instance ID but has no object.
                            if (!SerializedReferences.IsMissing(property)) continue;
                            string guid;
                            if (documents == null) documents = DocumentsOf(component, path);
                            if (!PointsAtMissingAsset(property, documents, files, out guid)) continue;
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
        /// same in memory) counts only when the component's own saved data holds a missing GUID
        /// under the same field (the scene's document for it, then each prefab it comes from);
        /// that GUID is then the one reported. A reference to a scene object is saved without a
        /// GUID, so it never does.
        /// </summary>
        private static bool PointsAtMissingAsset(SerializedProperty property, List<KeyValuePair<string, long>> documents,
            Dictionary<string, GuidToolMissingFields> files, out string guid)
        {
            long localId;
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(property.objectReferenceInstanceIDValue, out guid, out localId) && !string.IsNullOrEmpty(guid))
                return GuidToolReferenceRepair.IsMissing(guid);
            string field = GuidToolMissingFields.FieldKey(property.propertyPath);
            foreach (KeyValuePair<string, long> document in documents)
            {
                if (!files.TryGetValue(document.Key, out GuidToolMissingFields file)) files[document.Key] = file = GuidToolMissingFields.Read(document.Key);
                guid = file.Find(document.Value, field);
                if (guid != null) return true;
            }
            return false;
        }

        /// <summary>
        /// Where the component's data is saved: its own document in the scene, or the scene's PrefabInstance document when it
        /// comes from a prefab; then, for each prefab it comes from (nested ones too), its document there and that level's
        /// PrefabInstance document. In Prefab Mode, the matching object in the saved prefab asset (SavedCounterpart) stands in
        /// for the component.
        /// </summary>
        private static List<KeyValuePair<string, long>> DocumentsOf(Component component, string path)
        {
            var documents = new List<KeyValuePair<string, long>>();
            if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            {
                GlobalObjectId id = GlobalObjectId.GetGlobalObjectIdSlow(component);
                // Save As names the destination, which may not exist yet or may
                // contain an unrelated scene. Resolve IDs against the source scene.
                string source = component.gameObject.scene.path;
                if (!string.IsNullOrEmpty(source))
                    documents.Add(new KeyValuePair<string, long>(source, unchecked((long)(id.targetPrefabId != 0 ? id.targetPrefabId : id.targetObjectId))));
            }
            else
            {
                // Prefab Mode: the stage holds a loaded copy with no link to the file's IDs, so the matching object in the
                // prefab asset gives the document. An object added since the last save has none yet and is skipped.
                Component saved = SavedCounterpart(component);
                if (saved != null) AddAssetDocuments(documents, saved);
            }
            for (Object source = PrefabUtility.GetCorrespondingObjectFromSource(component); source != null;
                 source = PrefabUtility.GetCorrespondingObjectFromSource(source))
            {
                if (!AddAssetDocuments(documents, source)) break;
            }
            return documents;
        }

        // An asset object's own document, and, when it comes from a nested prefab, the PrefabInstance document in that file
        // that holds its overrides. False when the object is not in an asset.
        private static bool AddAssetDocuments(List<KeyValuePair<string, long>> documents, Object asset)
        {
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long id)) return false;
            documents.Add(new KeyValuePair<string, long>(AssetDatabase.GUIDToAssetPath(guid), id));
            Object handle = PrefabUtility.GetPrefabInstanceHandle(asset);
            if (handle != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(handle, out string handleGuid, out long handleId))
                documents.Add(new KeyValuePair<string, long>(AssetDatabase.GUIDToAssetPath(handleGuid), handleId));
            return true;
        }

        /// <summary>
        /// The component in the saved prefab asset that a Prefab Mode component is a copy of: the object at the same path
        /// from the root (by name, and by order among siblings of the same name), and the same index among its components of
        /// that type. Null when there is none, such as an object or component added since the last save.
        /// </summary>
        private static Component SavedCounterpart(Component component)
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            var asset = stage != null ? AssetDatabase.LoadAssetAtPath<GameObject>(stage.assetPath) : null;
            if (asset == null) return null;
            Transform root = stage.prefabContentsRoot.transform;
            var steps = new List<Transform>();
            Transform walk = component.transform;
            for (; walk != null && walk != root; walk = walk.parent) steps.Insert(0, walk);
            if (walk == null) return null;
            Transform at = asset.transform;
            foreach (Transform step in steps)
            {
                at = SameNamedChild(at, step.name, SameNamedIndex(step));
                if (at == null) return null;
            }
            int index = Array.IndexOf(component.GetComponents(component.GetType()), component);
            Component[] saved = at.GetComponents(component.GetType());
            return index >= 0 && index < saved.Length ? saved[index] : null;
        }

        // How many earlier siblings share the transform's name.
        private static int SameNamedIndex(Transform transform)
        {
            int count = 0;
            for (int i = 0; i < transform.GetSiblingIndex(); i++)
            {
                if (transform.parent.GetChild(i).name == transform.name) count++;
            }
            return count;
        }

        // The parent's nth child with that name, or null.
        private static Transform SameNamedChild(Transform parent, string name, int nth)
        {
            foreach (Transform child in parent)
            {
                if (child.name != name) continue;
                if (nth == 0) return child;
                nth--;
            }
            return null;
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
    }
}

// ============================================================================
// GLOSSARY: Broken reference save guard
// ============================================================================
//
// GuidToolBrokenReferenceSaveGuard / GuidToolBrokenSaveWindow (Editor/GuidTools/GuidToolBrokenReferenceSaveGuard.cs, Editor/UI/GuidTools/GuidToolBrokenSaveWindow.cs): interrupt saving a scene or
//   Prefab Mode prefab with broken asset references (FindBroken: empty references whose GUID is missing; one
//   with no GUID, which a missing scene object also is, only when the component's saved data (DocumentsOf: its
//   scene document or PrefabInstance, then each prefab it comes from) holds a missing GUID under the same field,
//   GuidToolMissingFields, and that GUID is reported, so it can be named and ignored; in Prefab Mode the matching
//   object in the saved prefab asset (SavedCounterpart) gives the document),
//   listing each as "<last known name> in <object > component > field> (GUID:...)";
//   CONTINUE ANYWAY needs three clicks ([2], [1]). Skipped while GuidToolBrokenReferenceMonitor.Loading.
