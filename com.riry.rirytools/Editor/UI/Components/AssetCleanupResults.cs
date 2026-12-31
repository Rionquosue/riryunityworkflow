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
            if (EditorGUIUtility.currentViewWidth < 440f)
            {
                if (GUILayout.Button(sceneButton)) scanScene();
                if (GUILayout.Button(projectButton)) scanProject();
            }
            else using (new EditorGUILayout.HorizontalScope())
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
            Rect viewport = GUILayoutUtility.GetRect(0f, 40f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            float rowHeight = EditorGUIUtility.singleLineHeight + 4f;
            float width = Mathf.Max(1f, viewport.width - GUI.skin.verticalScrollbar.fixedWidth - 4f);
            scroll = GUI.BeginScrollView(viewport, scroll, new Rect(0, 0, width, results.Count * rowHeight));
            int first = Mathf.Max(0, Mathf.FloorToInt(scroll.y / rowHeight));
            int end = Mathf.Min(results.Count, Mathf.CeilToInt((scroll.y + viewport.height) / rowHeight));
            R selected = default;
            bool clicked = false;
            for (int index = first; index < end; index++)
            {
                R result = results[index];
                Object item = asset(result);
                if (item == null) continue;
                int n = count(result);
                float y = index * rowHeight;
                string path = AssetDatabase.GetAssetPath(item) + (AssetDatabase.IsMainAsset(item) ? "" : ": " + item.name);
                Rect rect = new Rect(0, y, Mathf.Max(0, width - 174f), rowHeight - 2f);
                string shown = RiryToolGUI.FitFromStart(path, rect.width, EditorStyles.linkLabel);
                string details = tooltip?.Invoke(result);
                if (GUI.Button(rect, new GUIContent(shown, string.IsNullOrEmpty(details) ? path : path + "\n" + details), EditorStyles.linkLabel))
                    EditorGUIUtility.PingObject(item);
                GUI.Label(new Rect(width - 170f, y, 108f, rowHeight), n == 0 ? empty?.Invoke(result) ?? "Nothing unused" : n + " unused");
                using (new EditorGUI.DisabledScope(n == 0))
                {
                    if (GUI.Button(new Rect(width - 60f, y, 60f, rowHeight - 2f), new GUIContent("Clean", warning)))
                    {
                        selected = result;
                        clicked = true;
                    }
                }
            }
            GUI.EndScrollView();
            if (clicked) clean(new List<R> { selected });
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
