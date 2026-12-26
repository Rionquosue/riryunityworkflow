using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Find and Replace's shared-controller check: every scene, prefab and asset in Assets whose file names the
    /// controller's GUID, closed scenes included. Reads text-serialized files (Unity's default); binary ones are not seen.
    /// </summary>
    internal static class BehaviourFindReplaceUsers
    {
        private static readonly HashSet<string> Searched = new HashSet<string> { ".prefab", ".unity", ".asset", ".controller", ".overridecontroller" };

        /// <summary>
        /// Objects in the open scenes, outside source and its avatar, whose components use one of the controllers (also
        /// through an override controller), as "controller: scene: path". Unsaved scenes count too.
        /// </summary>
        internal static List<string> InOpenScenes(ICollection<AnimatorController> controllers, GameObject source)
        {
            var users = new List<string>();
            Transform own = source != null ? AvatarRoot.Of(source.transform) ?? source.transform : null;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Component component in root.GetComponentsInChildren<Component>(true))
                    {
                        if (component == null || own != null && component.transform.IsChildOf(own)) continue;
                        foreach (AnimatorController used in ReferencedAssets.Of(component, ControllerCleanerSources.Base).Distinct())
                        {
                            if (controllers.Contains(used))
                                users.Add(used.name + ": " + (scene.name.Length > 0 ? scene.name : "unsaved scene") + ": " + HierarchyPath.Of(component.transform));
                        }
                    }
                }
            }
            return users.Distinct().ToList();
        }

        /// <summary>The asset paths that reference the controller, the controller itself left out.</summary>
        internal static List<string> Of(AnimatorController controller)
        {
            var users = new List<string>();
            string path = AssetDatabase.GetAssetPath(controller);
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid)) return users;
            string needle = "guid: " + guid;
            string assets = Application.dataPath;
            foreach (string file in Directory.EnumerateFiles(assets, "*", SearchOption.AllDirectories))
            {
                if (!Searched.Contains(Path.GetExtension(file).ToLowerInvariant())) continue;
                string asset = "Assets" + file.Substring(assets.Length).Replace('\\', '/');
                if (asset == path) continue;
                try
                {
                    if (File.ReadAllText(file).Contains(needle)) users.Add(asset);
                }
                catch (IOException exception)
                {
                    RiryLog.Warn(RiryLog.FindReplace, "Could not read " + asset + " while looking for users of " + path + ": " + exception.Message);
                }
            }
            return users;
        }
    }
}

// ============================================================================
// GLOSSARY: Find and Replace shared-controller check (window: Editor/VRChat/UI/AnimatorTools/BehaviourFindReplaceWindow.cs)
// ============================================================================
//
// BehaviourFindReplaceUsers (this file)
//   Searched                 The file types read: .prefab, .unity, .asset, .controller, .overrideController.
//   Of(controller)           The files in Assets that name the controller's GUID, without the controller itself. Files, not
//                            objects: InOpenScenes finds other objects in one scene.
//   InOpenScenes(controllers, source)  Objects in the open scenes outside the source's avatar that use one of them.
