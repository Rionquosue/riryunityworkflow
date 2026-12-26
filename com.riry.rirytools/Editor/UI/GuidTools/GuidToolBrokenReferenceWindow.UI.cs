using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>What the Broken References window draws. State and actions are in GuidToolBrokenReferenceWindow.cs.</summary>
    internal sealed partial class GuidToolBrokenReferenceWindow
    {
        private static readonly Color Unresolved = new Color(1f, 0.35f, 0.35f);
        private static readonly Color BreakColor = new Color(1f, 0.6f, 0.1f);
        private static readonly Color RecursiveColor = new Color(1f, 0.2f, 0.2f);
        private static GUIStyle wrappedBold;
        [SerializeField] private bool showIgnored;
        // Entries whose places roll-out is open (only entries with RollOutRows places or more have one).
        private readonly HashSet<string> openPlaces = new HashSet<string>(StringComparer.Ordinal);
        private const int RollOutRows = 5;
        private const string RecursiveNote = "* Broken references are inevitable. Please run tool again after applying.";

        private GUIStyle wrappedChoice;
        private readonly Dictionary<string, float> rowHeights = new Dictionary<string, float>();
        private readonly HashSet<string> visibleRows = new HashSet<string>();
        private float rowTop;

        // Freeze visibility for the entire IMGUI pass. Measure expanded rows on repaint.
        private bool Visible(string key)
        {
            if (!rowHeights.TryGetValue(key, out float height)) height = 120f;
            if (Event.current.type == EventType.Layout)
            {
                if (rowTop + height >= scroll.y - 160 && rowTop <= scroll.y + position.height + 160)
                    visibleRows.Add(key);
                rowTop += height;
            }
            if (visibleRows.Contains(key)) return true;
            GUILayout.Space(height);
            return false;
        }

        private void Measure(string key)
        {
            if (Event.current.type != EventType.Repaint) return;
            float height = GUILayoutUtility.GetLastRect().height + EditorStyles.helpBox.margin.vertical;
            if (!rowHeights.TryGetValue(key, out float old) || old != height) Repaint();
            rowHeights[key] = height;
        }

        private void SelectGitRestores(IEnumerable<string> missing)
        {
            foreach (string key in missing)
            {
                if (!plan.Candidates.TryGetValue(key, out var options)) continue;
                int index = options.FindIndex(option => option.IsRestore && option.GuidInUseBy == null);
                if (index >= 0) choices[key] = index;
            }
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            EditorGUILayout.LabelField(plan == null ? "Click Rescan to check for broken references." : reason, EditorStyles.wordWrappedLabel);
            // Capped, so a selected folder of thousands of files cannot push Apply off the window.
            const int ShownFiles = 10;
            EditorGUILayout.LabelField("Files (" + files.Count + "): " + string.Join(", ", files.GetRange(0, Math.Min(ShownFiles, files.Count))) +
                (files.Count > ShownFiles ? " and " + (files.Count - ShownFiles) + " more" : ""), EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Rescan")) { Rescan(); RiryToolGUI.ExitAfterModal(); }
                if (GUILayout.Button(new GUIContent(GuidToolUnusedOverrides.Title, "Removes prefab overrides left pointing at objects that no longer exist.")))
                {
                    ScrubUnusedOverrides();
                    RiryToolGUI.ExitAfterModal();
                }
                if (GUILayout.Button(new GUIContent("Call material cleaner", "Opens Material Cleaner, which removes texture slots, floats and colors a material's shader doesn't have.")))
                {
                    MaterialCleanerWindow.Open();
                    RiryToolGUI.ExitAfterModal();
                }
            }
            if (GuidToolBrokenReferenceMonitor.HasDisabledPrompts && GUILayout.Button("Re-enable broken reference prompts for all scenes and prefabs"))
            {
                GuidToolBrokenReferenceMonitor.ResetPrompts();
                RiryToolGUI.ExitAfterModal();
            }
            if (plan == null) return;
            HashSet<string> ignored = GuidToolIgnoredReferences.All();
            List<string> shownMissing = plan.Missing.Keys.Where(m => !ignored.Contains(m)).ToList();
            List<string> shownObjects = plan.MissingObjects.Keys.Where(m => !ignored.Contains(m)).ToList();
            List<string> ignoredHere = plan.Missing.Keys.Concat(plan.MissingObjects.Keys).Where(ignored.Contains).ToList();
            if (shownMissing.Count == 0 && shownObjects.Count == 0)
                EditorGUILayout.HelpBox("No broken references were found.", MessageType.Info);

            if (shownMissing.Count > 0 && GUILayout.Button("Select all Git restores"))
            {
                SelectGitRestores(shownMissing);
                GUIUtility.ExitGUI();
            }
            var redirects = Redirects(ignored);
            if (Event.current.type == EventType.Layout)
            {
                visibleRows.Clear();
                rowTop = 0;
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            // Objects gone from assets that still exist: shown so they can be fixed by hand; a GUID redirect can't fix them.
            foreach (string gone in shownObjects)
            {
                if (!Visible(gone)) continue;
                Color before = GUI.backgroundColor;
                GUI.backgroundColor = Unresolved;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    GUI.backgroundColor = before;
                    if (wrappedBold == null) wrappedBold = new GUIStyle(EditorStyles.boldLabel) { wordWrap = true };
                    if (Header("Missing object in " + gone, gone)) GUIUtility.ExitGUI();
                    EditorGUILayout.LabelField("Used in " + string.Join(", ", plan.MissingObjects[gone]), EditorStyles.wordWrappedMiniLabel);
                    DrawLocations(gone);
                }
                Measure(gone);
            }
            foreach (string missing in shownMissing)
            {
                if (!Visible(missing)) continue;
                List<GuidToolRepairCandidate> candidates;
                if (!plan.Candidates.TryGetValue(missing, out candidates)) candidates = new List<GuidToolRepairCandidate>();
                bool resolved = redirects.ContainsKey(missing) || Chosen(missing) != null && Chosen(missing).IsRestore;
                Color previous = GUI.backgroundColor;
                if (!resolved) GUI.backgroundColor = Unresolved;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    GUI.backgroundColor = previous;
                    string lastPath;
                    plan.LastKnownPaths.TryGetValue(missing, out lastPath);
                    // Wrapped, so a long last-known path is never cut off.
                    if (wrappedBold == null) wrappedBold = new GUIStyle(EditorStyles.boldLabel) { wordWrap = true };
                    if (Header("Missing " + missing + (lastPath != null ? " (was " + lastPath + ")" : ""), missing)) GUIUtility.ExitGUI();
                    EditorGUILayout.LabelField("Used in " + string.Join(", ", plan.Missing[missing]), EditorStyles.wordWrappedMiniLabel);
                    DrawLocations(missing);
                    if (candidates.Count == 0)
                        EditorGUILayout.LabelField("No match found. Pick the asset this reference should use.", EditorStyles.miniLabel);
                    for (int c = 0; c < candidates.Count; c++) DrawCandidate(missing, c, candidates[c]);
                    DrawOther(missing, candidates.Count);
                }
                Measure(missing);
            }
            // Ignored ones, apart and collapsed; Unignore puts one back in the list.
            if (ignoredHere.Count > 0)
            {
                showIgnored = EditorGUILayout.Foldout(showIgnored, "Ignored (" + ignoredHere.Count + ")", true);
                if (showIgnored)
                {
                    foreach (string reference in ignoredHere)
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            EditorGUILayout.LabelField(reference, EditorStyles.wordWrappedMiniLabel);
                            if (GUILayout.Button("Unignore", GUILayout.Width(80f)))
                            {
                                GuidToolIgnoredReferences.Remove(reference);
                                UpdateExitPrompt();
                                GUIUtility.ExitGUI();
                            }
                        }
                    }
                }
            }
            EditorGUILayout.EndScrollView();

            int ready = redirects.Count + Restores(ignored).Count;
            using (new EditorGUI.DisabledScope(ready == 0))
            {
                if (GUILayout.Button("Apply " + ready + " Repair(s)", GUILayout.Height(28f))) { ApplyRedirects(); RiryToolGUI.ExitAfterModal(); }
            }
        }

        // One choice: what it is, every way it was found, and for a restore, what it would break.
        // A broken reference's title with Ignore on its right; true when Ignore was clicked.
        private bool Header(string title, string reference)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(title, wrappedBold);
                if (!GUILayout.Button(new GUIContent("Ignore", "Lists it under Ignored: it is left out of the save check and its warning."), GUILayout.Width(60f)))
                    return false;
            }
            GuidToolIgnoredReferences.Add(reference);
            UpdateExitPrompt();
            return true;
        }

        // Each place the reference sits: the object that holds it (click to select it) and the field, in a roll-out (closed
        // at first) from RollOutRows places up. A texture slot its material's active shader does not have (a redundancy) has
        // Material Cleaner on its right, opening it on that material.
        private void DrawLocations(string key)
        {
            List<GuidToolReferenceLocation> locations;
            if (!plan.Locations.TryGetValue(key, out locations)) return;
            if (locations.Count >= RollOutRows)
            {
                int redundant = locations.Count(location => location.Redundant);
                bool open = EditorGUILayout.Foldout(openPlaces.Contains(key), locations.Count + " places" +
                    (redundant > 0 ? " (" + redundant + " redundant)" : ""), true);
                if (open) openPlaces.Add(key); else openPlaces.Remove(key);
                if (!open) return;
            }
            foreach (GuidToolReferenceLocation location in locations)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    UnityEngine.Object holder = location.Object;
                    GUIContent content = holder != null ? new GUIContent(EditorGUIUtility.ObjectContent(holder, holder.GetType())) : new GUIContent("Not loaded");
                    content.text = location.Label;
                    content.tooltip = holder != null ? "Select it." : "Open the scene to select it.";
                    using (new EditorGUI.DisabledScope(holder == null))
                    {
                        if (GUILayout.Button(content, EditorStyles.objectField, GUILayout.Height(18f), GUILayout.MinWidth(80f)))
                        {
                            Selection.activeObject = holder;
                            EditorGUIUtility.PingObject(holder);
                        }
                    }
                    var material = holder as Material;
                    if (location.Redundant && material != null && GUILayout.Button(new GUIContent("Material Cleaner",
                        "A redundancy: " + material.name + "'s shader (" + material.shader.name + ") doesn't use this texture slot. " +
                        "Opens Material Cleaner on " + material.name + ", which removes it."), GUILayout.Width(110f)))
                    {
                        MaterialCleanerWindow.OpenScanned(material);
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        private void DrawCandidate(string missing, int index, GuidToolRepairCandidate candidate)
        {
            int chosen;
            bool on = choices.TryGetValue(missing, out chosen) && chosen == index;
            string label = candidate.IsRestore
                ? "Restore " + candidate.Path + " from Git (" + candidate.Commit.Substring(0, Math.Min(8, candidate.Commit.Length)) + ")"
                : candidate.Path;
            if (wrappedChoice == null)
                wrappedChoice = new GUIStyle(EditorStyles.radioButton) { wordWrap = true, fixedHeight = 0, stretchWidth = true };
            if (GUILayout.Toggle(on, new GUIContent(label, label), wrappedChoice, GUILayout.MinWidth(0f)) && !on)
            {
                // A chosen restore draws its breaks, so start a fresh layout pass.
                choices[missing] = index;
                GUIUtility.ExitGUI();
            }
            using (new EditorGUI.IndentLevelScope())
            {
                EditorGUILayout.LabelField(string.Join("; ", candidate.Sources), EditorStyles.wordWrappedMiniLabel);
                if (!candidate.IsRestore || !on) return;
                // A taken path is not a break: the restore goes beside it, and its references follow it by GUID.
                if (candidate.PathTaken)
                    EditorGUILayout.LabelField(candidate.Path + " is taken by another file, so it is restored as " +
                        System.IO.Path.GetFileName(candidate.Destination) + " beside it. Nothing is overwritten; references follow " +
                        "the restored file by its GUID.", EditorStyles.wordWrappedMiniLabel);
                if (candidate.MissingReferences.Count == 0 && candidate.GuidInUseBy == null) return;
                // Past the second level of fixes, what this restore breaks stays broken until the next run.
                bool recursive = plan.DepthOf(missing) >= GuidToolRepairPlan.MaxFixDepth;
                Color previous = GUI.backgroundColor;
                GUI.backgroundColor = recursive ? RecursiveColor : BreakColor;
                bool open = expanded.Contains(candidate);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(EditorGUI.indentLevel * 15f);
                    if (GUILayout.Button(recursive ? "RECURSIVE BREAK DETECTED" : "Break detected", EditorStyles.miniButton))
                    {
                        if (open) expanded.Remove(candidate);
                        else expanded.Add(candidate);
                        GUI.backgroundColor = previous;
                        GUIUtility.ExitGUI();
                    }
                }
                GUI.backgroundColor = previous;
                if (!open) return;
                if (candidate.MissingReferences.Count > 0)
                    DrawBreak("It references " + candidate.MissingReferences.Count + " asset(s) that are missing now.",
                        "Repair them too", candidate.MissingDecision,
                        // Adds boxes to the list, so after this GUI pass.
                        () => EditorApplication.delayCall += () =>
                        {
                            FixMissingReferences(missing, candidate);
                            Repaint();
                        },
                        decision => candidate.MissingDecision = decision);
                if (candidate.GuidInUseBy != null)
                    DrawBreak(candidate.GuidInUseBy + " uses this GUID now; Unity would give one of them a new GUID.",
                        null, candidate.GuidDecision, null, decision => candidate.GuidDecision = decision);
                if (recursive) EditorGUILayout.LabelField(RecursiveNote, EditorStyles.wordWrappedMiniLabel);
            }
        }

        // A break with Fix (when one exists) and Accept break; the chosen one is pressed in.
        private static void DrawBreak(string problem, string fixLabel, GuidToolBreakDecision decision, Action fix,
            Action<GuidToolBreakDecision> decide)
        {
            EditorGUILayout.HelpBox(problem, decision == GuidToolBreakDecision.Undecided ? MessageType.Warning : MessageType.None);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(EditorGUI.indentLevel * 15f);
                if (fix != null && GUILayout.Toggle(decision == GuidToolBreakDecision.Fix, "Fix: " + fixLabel, EditorStyles.miniButtonLeft) &&
                    decision != GuidToolBreakDecision.Fix)
                    fix();
                if (GUILayout.Toggle(decision == GuidToolBreakDecision.Accept, "Accept break",
                        fix != null ? EditorStyles.miniButtonRight : EditorStyles.miniButton) && decision != GuidToolBreakDecision.Accept)
                    decide(GuidToolBreakDecision.Accept);
            }
        }

        private void DrawOther(string missing, int index)
        {
            int chosen;
            bool on = choices.TryGetValue(missing, out chosen) && chosen == index;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Toggle(on, "Other:", EditorStyles.radioButton, GUILayout.Width(70f)) && !on)
                {
                    choices[missing] = index;
                    GUIUtility.ExitGUI();
                }
                Object other;
                others.TryGetValue(missing, out other);
                Object picked = EditorGUILayout.ObjectField(other, typeof(Object), false);
                if (picked != other)
                {
                    others[missing] = picked;
                    if (picked != null) choices[missing] = index;
                }
            }
        }
    }
}

// ============================================================================
// GLOSSARY: Broken References window, drawing
// Opened from General Tools > PopUp Tools (GUID Broken Reference Checker and GUID Repair), Project right-click > RiryTools > General Tools > PopUp Tools > GUID Repair (RiryToolsRightClickMenu.cs), and the GuidToolBrokenReferenceMonitor prompt. Fields and actions are in GuidToolBrokenReferenceWindow.cs.
// ============================================================================
//
// GuidToolBrokenReferenceWindow (this part)
//   Unresolved            Color   Red tint for a missing GUID with nothing chosen.
//   OnGUI()               Reason, files, Rescan, one box per missing GUID, Apply.
//   BreakColor / RecursiveColor  Orange "Break detected" and red "RECURSIVE BREAK DETECTED" buttons.
//   RecursiveNote         const string  Shown under a recursive break's options.
//   DrawCandidate(missing, index, candidate)  A radio choice, how it was found, and for a chosen restore
//                         that breaks something, the Break detected button that opens its options.
//   DrawBreak(problem, fixLabel, decision, fix, decide)  A break with Fix and Accept break.
//   DrawOther(missing, index)  "Other:" with any asset.
//   Header(title, reference)  The entry's title with Ignore on its right; true when Ignore was clicked.
//   DrawLocations(key)    Each place the reference sits (click to select it), in a roll-out closed at first from
//                         RollOutRows (5) places up ("n places (n redundant)"); a redundant texture slot's row has Material
//                         Cleaner on its right (MaterialCleanerWindow.OpenScanned on that material).
//   showIgnored / openPlaces  The Ignored foldout's state / the entries whose places roll-out is open.
//
