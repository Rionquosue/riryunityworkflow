using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Broken References' scrub: removes prefab instances' unused overrides, the property modifications whose property path
    /// no longer exists on their target object. Those whose target object can't be found are listed apart, and removed only from the
    /// files named for it, so the caller can ask: Unity can't tell a removed object from one whose script is unavailable. In a loaded scene and in Prefab Mode it is one undo step; a prefab file is opened, scrubbed and saved, which Ctrl+Z can't undo.
    /// </summary>
    internal static class GuidToolUnusedOverrides
    {
        /// <summary>The tool's name: dialogs, the undo step, the popup and the menu entry.</summary>
        internal const string Title = "Prefab Cleaner";

        /// <summary>The scenes (loaded) and prefabs among the files that hold an instance with unused overrides. missing: the files
        /// that hold an instance with overrides of a missing object, each with those instances' names and properties.</summary>
        internal static List<string> Find(IEnumerable<string> files, out List<string> closed, out Dictionary<string, List<string>> missing)
        {
            closed = new List<string>();
            missing = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var found = new List<string>();
            foreach (string path in files.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                {
                    Scene scene = SceneManager.GetSceneByPath(path);
                    if (!scene.IsValid() || !scene.isLoaded)
                    {
                        closed.Add(path);
                        continue;
                    }
                }
                bool any = false;
                var orphans = new List<string>();
                Use(path, root =>
                {
                    any |= Instances(root, Unused).Any();
                    // A nested instance reports its outermost instance's overrides, so only that one is listed.
                    orphans.AddRange(Instances(root, Orphaned).Where(PrefabUtility.IsOutermostPrefabInstanceRoot).Select(Describe));
                }, false);
                if (any) found.Add(path);
                if (orphans.Count > 0) missing.Add(path, orphans);
            }
            return found;
        }

        /// <summary>Removes the unused overrides from the files in unused, and those of missing objects from the files in missing;
        /// returns how many instances were scrubbed.</summary>
        internal static int Scrub(ICollection<string> unused, ICollection<string> missing)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Title);
            int scrubbed = 0;
            try
            {
                foreach (string path in unused.Concat(missing).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    bool removeUnused = unused.Contains(path), removeOrphaned = missing.Contains(path);
                    Func<PropertyModification, bool> remove = m => Orphaned(m) ? removeOrphaned : removeUnused && Unused(m);
                    Use(path, root =>
                    {
                        foreach (GameObject instance in Instances(root, remove).ToArray())
                            if (Remove(instance, remove)) scrubbed++;
                    }, true);
                }
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
            }
            return scrubbed;
        }

        private static IEnumerable<GameObject> Instances(GameObject root, Func<PropertyModification, bool> match)
        {
            return root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject)
                .Where(go => PrefabUtility.IsAnyPrefabInstanceRoot(go) && Modifications(go).Any(match));
        }

        private static PropertyModification[] Modifications(GameObject instance)
        {
            return PrefabUtility.GetPropertyModifications(instance) ?? Array.Empty<PropertyModification>();
        }

        // "Name (property, property)": the instance and the properties it overrides on missing objects, whose own names Unity doesn't keep.
        private static string Describe(GameObject instance)
        {
            const int shown = 6;
            List<string> properties = Modifications(instance).Where(Orphaned).Select(m => m.propertyPath).Distinct().ToList();
            return instance.name + " (" + string.Join(", ", properties.Take(shown)) +
                (properties.Count > shown ? " and " + (properties.Count - shown) + " more" : "") + ")";
        }

        // Keeps only the modifications that don't match; recorded on the PrefabInstance object so Ctrl+Z restores them.
        private static bool Remove(GameObject instance, Func<PropertyModification, bool> match)
        {
            PropertyModification[] all = Modifications(instance);
            PropertyModification[] kept = all.Where(m => !match(m)).ToArray();
            if (kept.Length == all.Length) return false;
            Object handle = PrefabUtility.GetPrefabInstanceHandle(instance);
            if (handle != null) Undo.RegisterCompleteObjectUndo(handle, Title);
            PrefabUtility.SetPropertyModifications(instance, kept);
            return true;
        }

        // The target object can't be found. Unity cannot tell a removed target from an unavailable script here.
        private static bool Orphaned(PropertyModification modification) { return modification.target == null; }

        // Unused: the property path is not on the target. An array element past the source's size is used
        // when its array exists (the instance's own size override adds it); managed references are left alone.
        private static bool Unused(PropertyModification modification)
        {
            if (Orphaned(modification)) return false;
            string path = modification.propertyPath ?? "";
            if (path.StartsWith("managedReferences", StringComparison.Ordinal)) return false;
            using (var serialized = new SerializedObject(modification.target))
            {
                if (serialized.FindProperty(path) != null) return false;
                if (HasFormerName(modification.target.GetType(), path)) return false;
                int array = path.IndexOf(".Array.", StringComparison.Ordinal);
                if (array < 0) return true;
                SerializedProperty list = serialized.FindProperty(path.Substring(0, array));
                return list == null || !list.isArray;
            }
        }

        private static bool HasFormerName(Type type, string path)
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.DeclaredOnly;
            foreach (string part in path.Split('.'))
            {
                if (type == null) break;
                if (part == "Array" && (type.IsArray || type.IsGenericType)) continue;
                if (part.StartsWith("data[", StringComparison.Ordinal))
                {
                    type = type.IsArray ? type.GetElementType() : type.IsGenericType ? type.GetGenericArguments()[0] : null;
                    continue;
                }
                Type next = null;
                for (Type current = type; current != null && next == null; current = current.BaseType)
                    foreach (var field in current.GetFields(flags))
                    {
                        foreach (UnityEngine.Serialization.FormerlySerializedAsAttribute alias in
                                 field.GetCustomAttributes(typeof(UnityEngine.Serialization.FormerlySerializedAsAttribute), false))
                            if (alias.oldName == part) return true;
                        if (field.Name == part) next = field.FieldType;
                    }
                type = next;
            }
            return false;
        }

        // Runs the action on the file's roots: a loaded scene's, the prefab open in Prefab Mode, or a prefab file's contents
        // (saved afterwards when save is true).
        private static void Use(string path, Action<GameObject> action, bool save)
        {
            if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                if (!scene.IsValid() || !scene.isLoaded) return;
                foreach (GameObject root in scene.GetRootGameObjects()) action(root);
                if (save) EditorSceneManager.MarkSceneDirty(scene);
                return;
            }
            if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) return;
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.assetPath == path)
            {
                action(stage.prefabContentsRoot);
                if (save) EditorSceneManager.MarkSceneDirty(stage.scene);
                return;
            }
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                action(contents);
                if (save)
                {
                    PrefabUtility.SaveAsPrefabAsset(contents, path, out bool saved);
                    if (!saved) throw new InvalidOperationException("Unity could not save " + path);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
    }
}

// ============================================================================
// GLOSSARY: GuidToolUnusedOverrides
//   Title                    "Prefab Cleaner": dialogs, the undo step, the popup and the menu entry.
//   Find(files, closed, missing)  The files with unused overrides; closed: scenes that aren't loaded; missing: file to the
//                            instances with overrides of a missing object, as "Name (properties)".
//   Scrub(unused, missing)   Removes the unused overrides from the first files and those of missing objects from the second;
//                            one undo step (prefab files are saved instead).
//   Instances(root, match)   The prefab instances under root with a matching modification.
//   Modifications(instance)  Its property modifications, never null.
//   Describe(instance)       Its name and the properties (up to 6) it overrides on missing objects.
//   Remove(instance, match)  Removes the matching modifications, recorded for Ctrl+Z.
//   Orphaned(modification)   Its target object can't be found.
//   Unused(modification)     Its property path isn't on its target; HasFormerName keeps renamed fields.
//   Use(path, action, save)  Runs the action on a loaded scene's roots, the Prefab Mode prefab or a prefab file's contents.
// ============================================================================
