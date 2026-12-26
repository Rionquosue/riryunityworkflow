using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The shared layout of Controller Cleaner and Material Cleaner: an asset field with Scan, the scene and project scan
    /// buttons, then a summary, Clean all and one row per scanned asset (link, count, Clean). Each window keeps its own
    /// scan, clean, Undo grouping and log.
    /// </summary>
    internal static class AssetCleanupResults
    {
        private static GUIStyle summaryStyle;
        /// <summary>The asset field with Scan, then the scene and project scan buttons. Returns the field's value.</summary>
        internal static T Sources<T>(string fieldLabel, T asset, Action<T> scanOne, string sceneButton, Action scanScene,
            string projectButton, Action scanProject) where T : Object
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                asset = (T)EditorGUILayout.ObjectField(fieldLabel, asset, typeof(T), false);
                using (new EditorGUI.DisabledScope(asset == null))
                {
                    if (GUILayout.Button("Scan", GUILayout.Width(70f))) scanOne(asset);
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(sceneButton)) scanScene();
                if (GUILayout.Button(projectButton)) scanProject();
            }
            return asset;
        }

        /// <summary>
        /// summary(dirty count) as a bold line, Clean all for every result with a count, then a row per result in a scroll
        /// view: its asset path (and name, when the file holds others; pings it; it shrinks to fit; tooltip from tooltip, else the path), "Clean" or "n unused", and Clean. Returns the
        /// scroll position.
        /// </summary>
        internal static Vector2 Results<R>(List<R> results, Func<R, Object> asset, Func<R, int> count, Func<R, string> tooltip,
            Func<int, string> summary, Action<List<R>> clean, Vector2 scroll, string warning = null, Func<R, string> empty = null)
        {
            List<R> dirty = results.Where(r => asset(r) != null && count(r) > 0).ToList();
            EditorGUILayout.Space(6f);
            // Wraps, so a narrow window shows the whole line.
            if (summaryStyle == null) summaryStyle = new GUIStyle(EditorStyles.boldLabel) { wordWrap = true };
            EditorGUILayout.LabelField(summary(dirty.Count), summaryStyle);
            using (new EditorGUI.DisabledScope(dirty.Count == 0))
            {
                if (GUILayout.Button(new GUIContent("Clean all", warning)) &&
                    (warning == null || EditorUtility.DisplayDialog("Clean " + dirty.Count + " materials?", warning, "Clean all", "Cancel")))
                    clean(dirty);
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (R result in results.ToArray())
            {
                Object item = asset(result);
                if (item == null) continue;
                int n = count(result);
                using (new EditorGUILayout.HorizontalScope())
                {
                    string path = AssetDatabase.GetAssetPath(item) + (AssetDatabase.IsMainAsset(item) ? "" : ": " + item.name);
                    // The path shrinks so the count and Clean stay in view without scrolling sideways; it is cut from the
                    // start, so the file name stays readable (many paths share their first folders).
                    Rect rect = GUILayoutUtility.GetRect(GUIContent.none, EditorStyles.linkLabel, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
                    string shown = Event.current.type == EventType.Layout ? path : RiryToolGUI.FitFromStart(path, rect.width, EditorStyles.linkLabel);
                    if (GUI.Button(rect, new GUIContent(shown, tooltip != null ? tooltip(result) : path), EditorStyles.linkLabel))
                        EditorGUIUtility.PingObject(item);
                    EditorGUILayout.LabelField(n == 0 ? (empty == null ? "Nothing unused" : empty(result)) : n + " unused", GUILayout.Width(90f));
                    using (new EditorGUI.DisabledScope(n == 0))
                    {
                        if (GUILayout.Button(new GUIContent("Clean", warning), GUILayout.Width(60f))) clean(new List<R> { result });
                    }
                }
            }
            EditorGUILayout.EndScrollView();
            return scroll;
        }
    }
}

// ============================================================================
// GLOSSARY: AssetCleanupResults
//   Sources(...)             Asset field + Scan (disabled when empty), then the scene and project scan buttons.
//   Results(...)             Summary (summaryStyle: bold, wraps), Clean all (the results with a count), and a row per result:
//                            path link (ping; shrinks to the room left, cut from the start by RiryToolGUI.FitFromStart; the tooltip from
//                            the caller, else the full path), count, Clean.
// ============================================================================
