using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The Find scripts that reference this popup: for each selected object, the components in its avatar that reference it,
    /// each a link that selects that component's object.
    /// </summary>
    internal sealed class FindReferencingScriptsWindow : EditorWindow
    {
        // The objects searched for, kept through script reloads; the results are searched again after one.
        [SerializeField] private List<GameObject> targets = new List<GameObject>();
        private List<KeyValuePair<GameObject, List<FindReferencingScripts.Result>>> found;
        private Vector2 scroll;
        // The objects the log line names.
        private const int LoggedNames = 5;

        internal static void Open()
        {
            var window = GetWindow<FindReferencingScriptsWindow>(true, FindReferencingScripts.Title);
            window.targets = Selection.gameObjects.Where(each => each != null && !EditorUtility.IsPersistent(each)).ToList();
            window.Search();
            RiryLog.Info(RiryLog.FindReferencingScripts, "Looked for components referencing " + window.found.Count + " object(s): " +
                string.Join(", ", window.found.Take(LoggedNames).Select(entry => entry.Key.name + " (" + entry.Value.Count + ")")) +
                (window.found.Count > LoggedNames ? " and " + (window.found.Count - LoggedNames) + " more" : "") + ".");
            window.minSize = new Vector2(380f, 200f);
            window.Show();
        }

        private void Search()
        {
            targets.RemoveAll(target => target == null);
            found = targets.Select(target => new KeyValuePair<GameObject, List<FindReferencingScripts.Result>>(target, FindReferencingScripts.Find(target))).ToList();
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            if (found == null) Search();
            if (!found.Exists(entry => entry.Key != null))
            {
                EditorGUILayout.HelpBox("The objects are gone (deleted, or their scene or prefab was closed). Select objects, then right-click > RiryTools > " +
                    FindReferencingScripts.Title + ".", MessageType.Info);
                return;
            }
            if (GUILayout.Button(new GUIContent("Search again", "Search the scene as it is now."))) Search();
            using (var view = new EditorGUILayout.ScrollViewScope(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUI.skin.scrollView))
            {
                scroll = view.scrollPosition;
                foreach (KeyValuePair<GameObject, List<FindReferencingScripts.Result>> entry in found)
                {
                    if (entry.Key == null) continue;
                    EditorGUILayout.Space(4f);
                    EditorGUILayout.LabelField(entry.Key.name + " (" + entry.Value.Count + ")", EditorStyles.boldLabel);
                    if (entry.Value.Count == 0)
                    {
                        EditorGUILayout.LabelField("No component under " + FindReferencingScripts.RootOf(entry.Key).name + " references it. " +
                            "Animations that use it by its path, other avatars and the rest of the scene weren't searched.", EditorStyles.wordWrappedMiniLabel);
                        continue;
                    }
                    foreach (FindReferencingScripts.Result result in entry.Value)
                    {
                        if (result.Source == null || result.Target == null) continue;
                        string target = result.Target is GameObject ? "" : " (" + result.Target.GetType().Name + ")";
                        var link = new GUIContent(result.SourceName + " on " + result.Source.gameObject.name + ": " + result.Field + target,
                            "Select " + HierarchyPath.Of(result.Source.transform) + " in the Hierarchy.");
                        if (RiryToolGUI.LinkRow(link))
                        {
                            Selection.activeObject = result.Source.gameObject;
                            EditorGUIUtility.PingObject(result.Source.gameObject);
                        }
                    }
                }
            }
        }
    }
}

// ============================================================================
// GLOSSARY: FindReferencingScriptsWindow
//   targets                  The selected scene objects, kept through script reloads.
//   found / Search()         Per target, FindReferencingScripts.Find's results: worked out when opened, by Search again and after a
//                            script reload.
//   scroll                   The list's scroll position.
//   LoggedNames              5: the objects the log line names before "and n more".
//   Open()                   The one popup, for Selection.gameObjects in scenes or Prefab Mode.
//   OnGUI()                  Search again, then per object: its name and count, then a link per result (RiryToolGUI.LinkRow; "Type on Object: Field", and the
//                            component pointed at when it is not the object itself) that selects and pings the component's object.
// ============================================================================
