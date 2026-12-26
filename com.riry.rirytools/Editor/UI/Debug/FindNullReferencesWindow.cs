using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>The Find Null References popup: lists FindNullReferences' reports, each hit a link to its object.</summary>
    internal sealed class FindNullReferencesWindow : EditorWindow
    {
        private const string Title = "Find Null References";
        // Kept through script reloads.
        [SerializeField] private List<FindNullReferences.Report> reports = new List<FindNullReferences.Report>();
        private Vector2 scroll;

        internal static void Run()
        {
            var window = GetWindow<FindNullReferencesWindow>(true, Title);
            window.reports = FindNullReferences.Find();
            window.minSize = new Vector2(480f, 240f);
            window.Show();
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Run again", "Read the Console and scan the scene as they are now."))) reports = FindNullReferences.Find();
                if (GUILayout.Button(new GUIContent("Copy", "Copy the whole list as text."))) EditorGUIUtility.systemCopyBuffer = AsText();
            }
            using (var view = new EditorGUILayout.ScrollViewScope(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUI.skin.scrollView))
            {
                scroll = view.scrollPosition;
                foreach (FindNullReferences.Report report in reports)
                {
                    EditorGUILayout.LabelField(report.Title, WrappedBold);
                    if (report.File.Length > 0)
                    {
                        if (RiryToolGUI.LinkRow(new GUIContent(report.Location, "Open " + report.File + " at line " + report.Line + ".")))
                            UnityEditorInternal.InternalEditorUtility.OpenFileAtLineExternal(report.File, report.Line);
                    }
                    else if (report.Location.Length > 0) EditorGUILayout.LabelField(report.Location, EditorStyles.wordWrappedLabel);
                    if (report.Source.Length > 0) EditorGUILayout.LabelField(report.Source, EditorStyles.helpBox);
                    if (report.Hits.Count == 0)
                        EditorGUILayout.LabelField(report.IsError ? "The component that threw, and those its methods were given, have no empty or missing reference."
                            : "No missing references or scripts found.", EditorStyles.wordWrappedMiniLabel);
                    foreach (FindNullReferences.Hit hit in report.Hits)
                    {
                        if (!RiryToolGUI.LinkRow(new GUIContent(hit.Text, "Select the object in the Hierarchy.")) || hit.Owner == null) continue;
                        Selection.activeObject = hit.Owner;
                        EditorGUIUtility.PingObject(hit.Owner);
                    }
                    if (report.More > 0) EditorGUILayout.LabelField("and " + report.More + " more", EditorStyles.miniLabel);
                    EditorGUILayout.Space(8f);
                }
            }
        }

        private static GUIStyle wrappedBold;

        private static GUIStyle WrappedBold
        {
            get { return wrappedBold ?? (wrappedBold = new GUIStyle(EditorStyles.boldLabel) { wordWrap = true }); }
        }

        private string AsText()
        {
            return string.Join("\n\n", reports.Select(report => string.Join("\n",
                new[] { report.Title, report.Location, report.Source }.Where(line => line.Length > 0).Concat(report.Hits.Select(hit => hit.Text))
                    .Concat(report.More > 0 ? new[] { "and " + report.More + " more" } : new string[0]))));
        }
    }
}

// ============================================================================
// GLOSSARY: FindNullReferencesWindow
//   Run()                    Opens the one popup with the reports of FindNullReferences.Find().
//   reports / scroll         The reports shown, kept through script reloads; the list's scroll position.
//   OnGUI()                  Run again and Copy, then per report: title, location (a link that opens the file), source line and
//                            hits, each a link that selects its object.
//   WrappedBold / AsText()   The titles' style; the whole list as text, for Copy.
// ============================================================================
