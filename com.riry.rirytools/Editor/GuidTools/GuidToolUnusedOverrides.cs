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
    /// no longer exists on their target object. One whose target can't be found is kept: Unity can't tell a removed object from one
    /// whose script is unavailable. In a loaded scene and in Prefab Mode it is one undo step; a prefab file is opened, scrubbed and saved, which Ctrl+Z can't undo.
    /// </summary>
    internal static class GuidToolUnusedOverrides
    {
        /// <summary>The tool's name: dialogs, the undo step, the popup and the menu entry.</summary>
        internal const string Title = "Prefab Cleaner";

        /// <summary>The scenes (loaded) and prefabs among the files that hold an instance with unused overrides.</summary>
        internal static List<string> Find(IEnumerable<string> files, out List<string> closed)
        {
            closed = new List<string>();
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
                Use(path, root => any |= Instances(root).Any(), false);
                if (any) found.Add(path);
            }
            return found;
        }

        /// <summary>Scrubs each file; returns how many instances were scrubbed.</summary>
        internal static int Scrub(IEnumerable<string> files)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Title);
            int scrubbed = 0;
            try
            {
                foreach (string path in files.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    Use(path, root =>
                    {
                        foreach (GameObject instance in Instances(root).ToArray())
                            if (RemoveUnused(instance)) scrubbed++;
                    }, true);
                }
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
            }
            return scrubbed;
        }

        private static IEnumerable<GameObject> Instances(GameObject root)
        {
            return root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject)
                .Where(go => PrefabUtility.IsAnyPrefabInstanceRoot(go) && Modifications(go).Any(Unused));
        }

        private static PropertyModification[] Modifications(GameObject instance)
        {
            return PrefabUtility.GetPropertyModifications(instance) ?? Array.Empty<PropertyModification>();
        }

        // Keeps only the used modifications; recorded on the PrefabInstance object so Ctrl+Z restores them.
        private static bool RemoveUnused(GameObject instance)
        {
            PropertyModification[] all = Modifications(instance);
            PropertyModification[] kept = all.Where(m => !Unused(m)).ToArray();
            if (kept.Length == all.Length) return false;
            Object handle = PrefabUtility.GetPrefabInstanceHandle(instance);
            if (handle != null) Undo.RegisterCompleteObjectUndo(handle, Title);
            PrefabUtility.SetPropertyModifications(instance, kept);
            return true;
        }

        // Unused: the target is gone, or the property path is not on it. An array element past the source's size is used
        // when its array exists (the instance's own size override adds it); managed references are left alone.
        private static bool Unused(PropertyModification modification)
        {
            // Unity cannot tell a removed target from an unavailable script here.
            if (modification.target == null) return false;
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
