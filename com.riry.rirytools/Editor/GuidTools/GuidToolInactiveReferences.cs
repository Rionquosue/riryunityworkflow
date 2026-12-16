using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// References a file holds that nothing reads, which the broken-reference scan does not list: in a prefab or an open
    /// scene, any reference outside the objects that actually hold a missing reference when loaded (a script's leftover
    /// serialized data), and any prefab override whose target object is gone or whose property does not load as missing (an
    /// override Unity never applies). A scene that is not open, and a scene's settings documents (render, lightmap, navmesh),
    /// are always listed. A material's texture slots are all listed; Redundant tells which ones its active shader does not have.
    /// One instance per scanned file; the file is only loaded when asked about.
    /// </summary>
    internal sealed class GuidToolInactiveReferences
    {
        private static readonly Regex TexEnvName = new Regex(@"^\s*-\s+(\S+):\s*$");
        private static readonly Regex TargetLine = new Regex(@"^\s*-\s+target:\s*\{fileID:\s*(-?\d+)");

        private readonly string path;
        private readonly byte[] bytes;
        private Material material;
        private Shader shader;
        private bool loaded;
        // Prefab: the file IDs of the objects holding a missing reference, and every loaded object by file ID (a nested
        // instance's object under PrefabInstance ^ source file ID, as Unity numbers it).
        private HashSet<long> live;
        private Dictionary<long, UnityEngine.Object> byId;
        // Scene: the file IDs of its own GameObjects and components.
        private HashSet<long> sceneObjects;

        internal GuidToolInactiveReferences(string path, byte[] bytes)
        {
            this.path = path;
            this.bytes = bytes;
        }

        /// <summary>The material scanned (null for any other file, or before Redundant was asked).</summary>
        internal Material Material => material;

        /// <summary>Whether the reference at this offset (its "guid: " value) is read by nothing.</summary>
        internal bool Inactive(int offset)
        {
            if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            {
                LoadScene();
                if (live == null || !Document(offset, out int sceneClass, out long sceneDocument)) return false;
                if (sceneClass == 1001) return UnusedOverride(offset, sceneDocument, SceneObject);
                return sceneObjects.Contains(sceneDocument) && !live.Contains(sceneDocument);
            }
            if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) return false;
            LoadPrefab();
            if (live == null || !Document(offset, out int classId, out long document)) return false;
            // 1001: PrefabInstance, whose overrides land on the nested instance's objects.
            return classId == 1001 ? UnusedOverride(offset, document, PrefabObject) : !live.Contains(document);
        }

        // An override (an m_Modifications entry of the PrefabInstance document) that changes nothing: its target object is
        // not in the loaded file (removed from the source), or its property is not there or does not load as missing. Any
        // other reference in the document (m_SourcePrefab) always counts.
        private bool UnusedOverride(int offset, long document, Func<long, long, UnityEngine.Object> objectOf)
        {
            if (!Modification(offset, out long target, out string property)) return false;
            UnityEngine.Object item = objectOf(document, target);
            if (item == null) return true;
            using (var serialized = new SerializedObject(item))
            {
                SerializedProperty value = serialized.FindProperty(property);
                return value == null || value.propertyType != SerializedPropertyType.ObjectReference || !SerializedReferences.IsMissing(value);
            }
        }

        // The target file ID and propertyPath of the m_Modifications entry the offset is in, read upward from its line.
        private bool Modification(int offset, out long target, out string property)
        {
            target = 0;
            property = null;
            int end = offset;
            while (end > 0)
            {
                int start = end;
                while (start > 0 && bytes[start - 1] != (byte)'\n') start--;
                string line = Encoding.UTF8.GetString(bytes, start, Math.Max(0, end - start)).TrimEnd('\r');
                string trimmed = line.Trim();
                Match match = TargetLine.Match(line);
                if (match.Success) return property != null && long.TryParse(match.Groups[1].Value, out target);
                if (property == null && trimmed.StartsWith("propertyPath:", StringComparison.Ordinal))
                    property = trimmed.Substring("propertyPath:".Length).Trim();
                // Out of the entry: the document's own keys (m_SourcePrefab, m_Modification:) or its header.
                if (trimmed.StartsWith("---", StringComparison.Ordinal) || (line.Length > 0 && !line.StartsWith("    ", StringComparison.Ordinal)))
                    return false;
                end = start - 1;
            }
            return false;
        }

        private UnityEngine.Object PrefabObject(long document, long target)
        {
            byId.TryGetValue((document ^ target) & long.MaxValue, out UnityEngine.Object item);
            return item;
        }

        private UnityEngine.Object SceneObject(long document, long target)
        {
            string id = "GlobalObjectId_V1-2-" + AssetDatabase.AssetPathToGUID(path) + "-" + (ulong)target + "-" + (ulong)document;
            return GlobalObjectId.TryParse(id, out GlobalObjectId parsed) ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(parsed) : null;
        }

        // The class and file ID of the YAML document the offset is in.
        private bool Document(int offset, out int classId, out long id)
        {
            return GuidToolYamlDocument.At(bytes, offset, out classId, out id);
        }

        /// <summary>
        /// Whether the reference at this offset is a material texture slot (m_SavedProperties.m_TexEnvs) the material's
        /// active shader does not have: a redundancy Material Cleaner removes. False for anything else, and while the shader
        /// is missing (nothing to check the slot against).
        /// </summary>
        internal bool Redundant(int offset)
        {
            if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) return false;
            if (!loaded)
            {
                loaded = true;
                material = AssetDatabase.LoadAssetAtPath<Material>(path);
                shader = MaterialShaderProperties.ShaderOf(material);
            }
            if (shader == null) return false;
            string name = null;
            int end = offset;
            while (end > 0)
            {
                int start = end;
                while (start > 0 && bytes[start - 1] != (byte)'\n') start--;
                string line = Encoding.ASCII.GetString(bytes, start, Math.Max(0, end - start)).TrimEnd('\r');
                string trimmed = line.Trim();
                if (name == null)
                {
                    Match match = TexEnvName.Match(line);
                    if (match.Success) name = match.Groups[1].Value;
                }
                else if (trimmed.EndsWith(":", StringComparison.Ordinal) && !trimmed.StartsWith("-", StringComparison.Ordinal))
                    return trimmed == "m_TexEnvs:" && !MaterialShaderProperties.Has(shader, name);
                if (trimmed.StartsWith("---", StringComparison.Ordinal)) return false;
                end = start - 1;
            }
            return false;
        }

        // Loads the prefab once and notes which of its objects hold a missing reference (a reference Unity can't load).
        private void LoadPrefab()
        {
            if (loaded) return;
            loaded = true;
            UnityEngine.Object[] objects;
            try { objects = AssetDatabase.LoadAllAssetsAtPath(path); }
            catch (Exception) { return; }
            if (objects == null || objects.Length == 0) return;
            live = new HashSet<long>();
            byId = new Dictionary<long, UnityEngine.Object>();
            foreach (UnityEngine.Object item in objects)
            {
                if (item == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(item, out string guid, out long id)) continue;
                byId[id] = item;
                if (HoldsMissing(item)) live.Add(id);
            }
        }

        // The open scene's own GameObjects and components (no prefab instance) by file ID, noted when they hold a missing
        // reference; a prefab instance's objects are looked up per override (SceneObject).
        private void LoadScene()
        {
            if (loaded) return;
            loaded = true;
            Scene scene = SceneManager.GetSceneByPath(path);
            if (!scene.IsValid() || !scene.isLoaded) return;
            var objects = new List<UnityEngine.Object>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
                {
                    objects.Add(transform.gameObject);
                    foreach (Component component in transform.GetComponents<Component>())
                    {
                        if (component != null) objects.Add(component);
                    }
                }
            }
            var ids = new GlobalObjectId[objects.Count];
            GlobalObjectId.GetGlobalObjectIdsSlow(objects.ToArray(), ids);
            live = new HashSet<long>();
            sceneObjects = new HashSet<long>();
            for (int i = 0; i < objects.Count; i++)
            {
                if (ids[i].targetPrefabId != 0) continue;
                long id = (long)ids[i].targetObjectId;
                sceneObjects.Add(id);
                if (HoldsMissing(objects[i])) live.Add(id);
            }
        }

        private static bool HoldsMissing(UnityEngine.Object item)
        {
            using (var serialized = new SerializedObject(item))
            {
                foreach (SerializedProperty property in SerializedReferences.Each(serialized))
                {
                    if (SerializedReferences.IsMissing(property)) return true;
                }
            }
            return false;
        }
    }
}

// ============================================================================
// GLOSSARY: GUID Tools inactive references
// ============================================================================
//
// GuidToolInactiveReferences (this file)
//   Inactive(offset)         In a prefab (LoadPrefab) or an open scene (LoadScene) a reference in an own document whose object
//                            holds no missing reference when loaded, or an unused override (UnusedOverride); settings documents,
//                            a scene that is not open and every material texture slot always count.
//   Redundant(offset)        A material texture slot its active shader does not have (the check Material Cleaner uses); false
//                            while the shader is missing.
//   Material                 The material scanned, once Redundant has loaded it.
//   UnusedOverride(offset, document, objectOf)  An m_Modifications entry whose target object is gone or whose property is not
//                            there or does not load as missing; m_SourcePrefab always counts.
//   Modification(offset, out target, out property)  The entry's target file ID and propertyPath, read upward from the offset.
//   PrefabObject / SceneObject(document, target)  The override's object: byId[(document ^ target) & long.MaxValue] in a
//                            prefab, GlobalObjectId (scene GUID, target, document) in an open scene.
//   Document(offset, ...)    The class and file ID of the YAML document the offset is in.
//   HoldsMissing(item)       Whether any ObjectReference property of the object is missing (SerializedReferences).
//   live / byId / sceneObjects  Objects holding a missing reference / every loaded prefab object by file ID / the scene's own
//                            objects by file ID.
//   material / shader        The material and its shader (null when missing).
