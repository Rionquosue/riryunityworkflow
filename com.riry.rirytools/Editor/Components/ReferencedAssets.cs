using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The assets of one type a tool scans: those any component in the open scenes references, or every one in the
    /// project's Assets. Used by Controller Cleaner (ControllerCleanerSources) and Material Cleaner
    /// (MaterialCleanerSources). Only assets in Assets are returned, each once, sorted by path; with an extension, only
    /// files that end with it.
    /// </summary>
    internal static class ReferencedAssets
    {
        /// <summary>
        /// Every asset a component in the open scenes, or in a prefab open in Prefab Mode, references (any component: VRCFury, Modular Avatar and the rest
        /// included). pick turns a referenced object into the asset to list, or null to leave it out.
        /// </summary>
        internal static List<T> InOpenScenes<T>(Func<Object, T> pick, string extension = null) where T : Object
        {
            var found = new HashSet<T>();
            // A prefab open in Prefab Mode is in a scene of its own.
            var stage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null) Under(stage.prefabContentsRoot, pick, found);
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (GameObject root in scene.GetRootGameObjects()) Under(root, pick, found);
            }
            if (typeof(T) == typeof(Material))
            {
                Scene previous = SceneManager.GetActiveScene();
                try
                {
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        Scene scene = SceneManager.GetSceneAt(i);
                        if (scene.isLoaded && SceneManager.SetActiveScene(scene) && RenderSettings.skybox != null)
                            found.Add(pick(RenderSettings.skybox));
                    }
                }
                finally
                {
                    if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                }
            }
            return Editable(found, extension);
        }

        private static void Under<T>(GameObject root, Func<Object, T> pick, HashSet<T> found) where T : Object
        {
            foreach (Component component in root.GetComponentsInChildren<Component>(true))
            {
                if (component != null) found.UnionWith(Of(component, pick));
            if (typeof(T) != typeof(Material)) return;
            foreach (var clip in EditorUtility.CollectDependencies(new Object[] { root }).OfType<AnimationClip>())
                foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                    foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding))
                        if (key.value is Material) found.Add(pick(key.value));
            }
        }

        /// <summary>Every asset the component references, as pick returns them.</summary>
        internal static IEnumerable<T> Of<T>(Component component, Func<Object, T> pick) where T : Object
        {
            foreach (SerializedProperty property in SerializedReferences.Each(new SerializedObject(component)))
            {
                T asset = pick(property.objectReferenceValue);
                if (asset != null) yield return asset;
            }
        }

        /// <summary>Every asset in Assets that an AssetDatabase filter ("t:Material") finds, with every other one of the type in its file.</summary>
        internal static List<T> InProject<T>(string filter, string extension = null) where T : Object
        {
            return Editable(AssetDatabase.FindAssets(filter, new[] { "Assets" })
                .Distinct().SelectMany(guid => AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)).OfType<T>()), extension);
        }

        private static List<T> Editable<T>(IEnumerable<T> assets, string extension) where T : Object
        {
            return assets.Where(a => a != null && AssetDatabase.GetAssetPath(a).StartsWith("Assets/", StringComparison.Ordinal) &&
                    (extension == null || extension.Split(';').Any(suffix => AssetDatabase.GetAssetPath(a).EndsWith(suffix, StringComparison.OrdinalIgnoreCase))))
                .Distinct().OrderBy(a => AssetDatabase.GetAssetPath(a), StringComparer.OrdinalIgnoreCase).ToList();
        }
    }
}

// ============================================================================
// GLOSSARY: referenced assets
// ============================================================================
//
// ReferencedAssets (this file)
//   InOpenScenes<T>(pick, extension)  Assets any component in the open scenes (and the prefab open in Prefab Mode)
//                            references, as pick returns them. Under / Of: the same for one object with its children / a component.
//   InProject<T>(filter, extension)   Every asset in Assets the filter finds, all of the type in each file.
//   Editable(assets, extension)       In Assets (and ending with the extension), each once, sorted by path.
