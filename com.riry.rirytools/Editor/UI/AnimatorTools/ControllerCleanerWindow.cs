using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Animator Tools > Controller Cleaner: scans one controller, the controllers the open scenes use, or every controller
    /// in the project for unused sub-assets (ControllerCleanerScan), and removes them on Clean (ControllerCleanerClean).
    /// </summary>
    internal sealed class ControllerCleanerWindow : RiryToolUndoWindow
    {
        internal const string Title = "Controller Cleaner";

        [SerializeField] private AnimatorController controller;
        [SerializeField] private Vector2 scroll;
        [NonSerialized] private List<ControllerCleanerScan.Result> results = new List<ControllerCleanerScan.Result>();
        [NonSerialized] private string scanned = "";
        // The rows' tooltips: the first names of what Clean removes, worked out when first drawn.
        [NonSerialized] private readonly Dictionary<ControllerCleanerScan.Result, string> tooltips = new Dictionary<ControllerCleanerScan.Result, string>();

        internal static void Open()
        {
            Open(new List<AnimatorController>(), "");
        }

        // The Hierarchy entry: the window with the selected Animator's controller filled in, or an avatar's controllers scanned.
        internal static void OpenForSelection()
        {
            GameObject selected = Selection.activeGameObject;
            Open(ControllerCleanerSources.Of(selected), selected != null ? selected.name : "");
        }

        private static void Open(List<AnimatorController> selected, string where)
        {
            var window = ToolWindow.Open<ControllerCleanerWindow>(Title);
            if (selected.Count == 1) window.controller = selected[0];
            if (selected.Count > 1) window.Scan(selected, where);
        }

        protected override void OnUndoRedo()
        {
            foreach (ControllerCleanerScan.Result result in results.Where(r => r.Changed.Count > 0)) ControllerCleanerClean.Refresh(result);
            tooltips.Clear();
            Repaint();
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            EditorGUILayout.Space(4f);
            controller = AssetCleanupResults.Sources("Controller", controller, picked => Scan(new List<AnimatorController> { picked }, picked.name),
                "Scan scene controllers", () => Scan(ControllerCleanerSources.InOpenScenes(), "the open scenes"),
                "Scan all controllers in project", () => Scan(ControllerCleanerSources.InProject(), "the project"));
            if (scanned.Length == 0) return;

            scroll = AssetCleanupResults.Results(results, r => r.Controller, r => r.Unused.Count, Tooltip,
                dirty => results.Count + " controller(s) in " + scanned + ", " + dirty + " with unused sub-assets", Clean, scroll);
        }

        private string Tooltip(ControllerCleanerScan.Result result)
        {
            if (!tooltips.TryGetValue(result, out string text))
                tooltips[result] = text = AssetDatabase.GetAssetPath(result.Controller) + (result.Unused.Count > 0 ? "\n\nUnused:\n" +
                    ControllerCleanerScan.Short(ControllerCleanerScan.Names(result), 10, "\n") : "");
            return text;
        }

        private void Scan(List<AnimatorController> controllers, string where)
        {
            results = new List<ControllerCleanerScan.Result>();
            bool complete = RiryToolGUI.ProgressEach(Title, controllers, controller => "Scanning " + controller.name,
                controller => results.Add(ControllerCleanerScan.Scan(controller)));
            results = results.OrderBy(r => r.Unused.Count == 0).ToList();
            tooltips.Clear();
            scanned = where + (complete ? "" : " (stopped after " + results.Count + " of " + controllers.Count + ")");
            GUI.FocusControl(null);
            RiryLog.Info(RiryLog.ControllerCleaner, "Scanned " + results.Count + " controller(s) in " + scanned + ": " +
                results.Count(r => r.Unused.Count > 0) + " with unused sub-assets.");
        }

        // One undo group per click, so one Ctrl+Z restores everything it removed; the log lists everything removed.
        private void Clean(List<ControllerCleanerScan.Result> chosen)
        {
            // The list may be older than the controllers.
            foreach (ControllerCleanerScan.Result result in chosen) ControllerCleanerClean.Rescan(result);
            tooltips.Clear();
            chosen = chosen.Where(r => r.Unused.Count > 0).ToList();
            if (chosen.Count == 0)
            {
                RiryLog.Info(RiryLog.ControllerCleaner, "Nothing to remove: every part is in use by now.");
                return;
            }
            if (!EditorUtility.DisplayDialog(Title, "Remove " + chosen.Sum(r => r.Unused.Count) + " unused sub-asset(s) from " + chosen.Count + " controller(s)?\n\n" +
                    ControllerCleanerScan.Short(chosen.SelectMany(ControllerCleanerScan.Names).ToList(), 10, "\n") + ControllerCleanerCopies.Note(chosen), "Clean", "Cancel"))
            {
                RiryLog.Info(RiryLog.ControllerCleaner, "Clean was cancelled; nothing removed.");
                return;
            }
            ControllerCleanerClean.All(chosen);
            tooltips.Clear();
        }
    }
}

// ============================================================================
// GLOSSARY: Controller Cleaner window (scan: Editor/Components/ControllerCleanerScan.cs, clean: ControllerCleanerClean.cs;
// layout shared with Material Cleaner: Editor/UI/Components/AssetCleanupResults.cs)
// ============================================================================
//
// ControllerCleanerWindow (this file)
//   Title                    "Controller Cleaner": the window title, dialog title, progress bar and Undo group.
//   Open() / OpenForSelection()  The window; the Hierarchy entry fills in the selection's controller, or scans the several an
//                            avatar has in its layers (ControllerCleanerSources.Of).
//   [SerializeField]         controller, scroll. results / scanned ([NonSerialized]): the last scan and where it ran.
//   OnUndoRedo()             ControllerCleanerClean.Refresh on the listed controllers that were cleaned.
//   OnGUI()                  Controller field + Scan, Scan scene controllers, Scan all controllers in project, then the
//                            summary, Clean all and a row per controller (AssetCleanupResults).
//   Tooltip(result) / tooltips  A row's path and the first 10 unused parts; emptied by Scan and Clean.
//   Scan(controllers, where) ControllerCleanerScan on each, rows with unused parts first, with a progress bar; logs "Scanned n controller(s) in <where>:
//                            n with unused sub-assets."; a cancelled one says "stopped after n of m"
//   Clean(chosen)            Scans them again, asks, then ControllerCleanerClean.All (one undo group per click).

