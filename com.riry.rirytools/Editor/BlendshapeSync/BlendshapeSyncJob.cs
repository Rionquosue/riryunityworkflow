using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// One Blendshape Sync job: a master renderer and the children that copy its weights, run every Interval seconds when
    /// Auto is on. A hidden ScriptableObject (HideAndDontSave, never in the project), so it keeps running unseen through
    /// script reloads and its settings are recorded for Undo. Copies renderer weights; never changes meshes or clips.
    /// Checks, the plan and the passes are BlendshapeSyncJob.Checks/.Plan/.Sync.cs; the list and saving are
    /// BlendshapeSyncJobs; the drawing is UI/BlendshapeSync/BlendshapeSyncWindow.
    /// </summary>
    internal sealed partial class BlendshapeSyncJob : ScriptableObject
    {
        private const double Interval = 0.5;
        private const string SyncUndoName = "Sync Blendshape Weights";
        private const string RestoreUndoName = "Restore Original Blendshape Weights";
        internal const string SettingsUndo = "Blendshape Sync settings";

        [Serializable]
        internal sealed class ChildEntry
        {
            public SkinnedMeshRenderer Renderer;
            public bool Expanded;
            public List<BlendshapeNameMatch.ManualLink> Links = new List<BlendshapeNameMatch.ManualLink>();
        }

        [Serializable]
        private sealed class OriginalState
        {
            public SkinnedMeshRenderer Renderer;
            public Mesh Mesh;
            public string[] Names;
            public float[] Weights;
        }

        private sealed class ChildPlan
        {
            public ChildEntry Entry;
            public SkinnedMeshRenderer Renderer;
            public Mesh Mesh;
            public int ShapeCount;
            public string[] Names;
            public readonly List<BlendshapeNameMatch.IndexLink> Links = new List<BlendshapeNameMatch.IndexLink>();
        }

        private struct WeightChange
        {
            public SkinnedMeshRenderer Renderer;
            public int Index;
            public float Before;
            public float After;
        }

        [SerializeField] private SkinnedMeshRenderer master;
        [SerializeField] private List<ChildEntry> children = new List<ChildEntry>();
        [SerializeField] private bool runAutomatically;
        // The Undo groups this job's own passes made; IsOwnUndo stops only the job whose pass is undone.
        [SerializeField] private List<int> ownGroups = new List<int>();
        [SerializeField] private bool caseSensitive;
        // The job's serialization keeps the baseline over assembly reloads.
        [SerializeField] private List<OriginalState> originals = new List<OriginalState>();
        // The live snapshots: Undo records this job, so after any Undo or Redo they are put back (OnUndoRedo) and an
        // undone setting never wipes snapshots taken after it.
        [NonSerialized] private List<OriginalState> keptOriginals;

        [NonSerialized] private List<ChildPlan> plans;
        [NonSerialized] private List<WeightChange> changes;
        [NonSerialized] private Mesh plannedMasterMesh;
        [NonSerialized] private int plannedMasterCount;
        [NonSerialized] private string[] plannedMasterNames;
        [NonSerialized] private bool planDirty = true;
        [NonSerialized] private bool busy;
        [NonSerialized] private bool dialogPending;
        [NonSerialized] private bool ambiguous;
        [NonSerialized] private string lastAmbiguity;
        [NonSerialized] private string planError;
        // The pause reason last logged, so a lasting one is logged once.
        [NonSerialized] private string loggedPause;
        private const string NeedsMeshes = "Assign a master and at least one child.";
        [NonSerialized] private string result;
        [NonSerialized] private string pauseReason;
        [NonSerialized] private double nextTick;

        private void OnEnable()
        {
            plans = new List<ChildPlan>();
            changes = new List<WeightChange>();
            if (children == null) children = new List<ChildEntry>();
            if (originals == null) originals = new List<OriginalState>();
            keptOriginals = originals;
            EnsureChildRow();
            planDirty = true;
            nextTick = EditorApplication.timeSinceStartup + Interval;
            // Remove before adding, so re-enabling cannot duplicate subscriptions.
            Unsubscribe();
            EditorApplication.update += EditorTick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.projectChanged += InvalidatePlan;
            Undo.undoRedoEvent += OnUndoRedo;
            Undo.postprocessModifications += TrackMaster;
        }

        private void OnDisable()
        {
            Unsubscribe();
            if (plans != null) plans.Clear();
            if (changes != null) changes.Clear();
        }

        private void Unsubscribe()
        {
            EditorApplication.update -= EditorTick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.projectChanged -= InvalidatePlan;
            Undo.undoRedoEvent -= OnUndoRedo;
            Undo.postprocessModifications -= TrackMaster;
            EditorApplication.delayCall -= ShowAmbiguityDialog;
            dialogPending = false;
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
                Auto = false;
            planDirty = true;
            nextTick = EditorApplication.timeSinceStartup + Interval;
        }

        private void OnUndoRedo(in UndoRedoInfo undo)
        {
            if (StopAllToolScripts.Active) return;
            masterEditGroup = -1;
            if (keptOriginals != null) originals = keptOriginals;
            InvalidatePlan();
            // A job edit put back by Undo or Redo is saved like the edit was.
            if (undo.undoName == SettingsUndo) BlendshapeSyncJobs.SaveAll();
            // Undoing another edit (for example a master weight) should simply
            // resync. Undoing this tool's own pass must stay effective, so the
            // next automatic tick may not reapply it.
            if (!IsOwnUndo(undo)) return;
            Auto = false;
            BlendshapeSyncJobs.SaveSoon();
            result = "Automatic sync stopped after Undo/Redo.";
        }

        /// <summary>
        /// True for an Undo step this job made: its name is this tool's and its group is one this
        /// job recorded, so undoing another job's pass leaves this job running.
        /// </summary>
        private bool IsOwnUndo(in UndoRedoInfo undo)
        {
            // An unnamed group cannot be identified; stop to be safe.
            if (string.IsNullOrEmpty(undo.undoName)) return true;
            return (undo.undoName == SyncUndoName || undo.undoName == RestoreUndoName) && ownGroups.Contains(undo.undoGroup);
        }

        internal void InvalidatePlan()
        {
            planDirty = true;
        }

        internal void EnsureChildRow()
        {
            children.RemoveAll(child => child == null);
            if (children.Count == 0 || children[children.Count - 1].Renderer != null)
                children.Add(new ChildEntry());
        }

        internal static void EnsureLinkRow(ChildEntry child)
        {
            child.Links.RemoveAll(link => link == null);
            if (child.Links.Count == 0 || !BlendshapeNameMatch.IsBlank(child.Links[child.Links.Count - 1]))
                child.Links.Add(new BlendshapeNameMatch.ManualLink());
        }

        [NonSerialized] private int masterEditGroup = -1;

        private UndoPropertyModification[] TrackMaster(UndoPropertyModification[] edits)
        {
            if (busy || !runAutomatically || master == null) return edits;
            foreach (var edit in edits)
            {
                var change = edit.currentValue;
                masterEditGroup = change != null && change.target == master &&
                    change.propertyPath.StartsWith("m_BlendShapeWeights", StringComparison.Ordinal)
                    ? Undo.GetCurrentGroup() : -1;
                if (masterEditGroup < 0) break;
            }
            return edits;
        }

        private void EditorTick()
        {
            if (StopAllToolScripts.Active) return;
            double now = EditorApplication.timeSinceStartup;
            if (busy || now < nextTick) return;
            // No catch-up loop after an editor stall, and no worker-thread Unity APIs.
            nextTick = now + Interval;
            string paused = GetPauseReason();
            pauseReason = paused;
            if (runAutomatically && paused == null) Sync(false);
        }

        private static bool IsAnimatorWindow(EditorWindow window)
        {
            // Unity's Animator graph window is internal; no reflected members needed.
            return window != null && window.GetType().Name == "AnimatorControllerTool";
        }

        internal static string GetPauseReason()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return "Play Mode or a Play Mode transition.";
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return "Scripts are compiling or assets are being imported.";
            if (AnimationMode.InAnimationMode()) return "Animation preview or recording is active.";
            AnimationWindow[] windows = Resources.FindObjectsOfTypeAll<AnimationWindow>();
            foreach (AnimationWindow window in windows)
            {
                if (window.previewing || window.playing || window.recording)
                    return "Animation preview, playback, or recording is active.";
            }
            if (IsAnimatorWindow(EditorWindow.focusedWindow) || IsAnimatorWindow(EditorWindow.mouseOverWindow))
                return "The Animator graph is being edited.";
            UnityEngine.Object selection = Selection.activeObject;
            if (selection is AnimatorState || selection is AnimatorStateMachine ||
                selection is AnimatorTransitionBase)
                return "An Animator graph state or transition is selected for editing.";
            return null;
        }

        private void QueueAmbiguityDialog()
        {
            if (!ambiguous || caseSensitive || dialogPending || lastAmbiguity == planError) return;
            lastAmbiguity = planError;
            dialogPending = true;
            EditorApplication.delayCall += ShowAmbiguityDialog;
        }

        private void ShowAmbiguityDialog()
        {
            dialogPending = false;
            if (this == null || caseSensitive || !ambiguous || GetPauseReason() != null || AskCaseSensitive == null) return;
            if (AskCaseSensitive(planError))
            {
                caseSensitive = true;
                BlendshapeSyncJobs.SaveSoon();
                InvalidatePlan();
            }
        }

        /// <summary>A saved job: renderers as GlobalObjectId strings.</summary>
        [Serializable]
        internal sealed class SavedJob
        {
            public string Master = "";
            // The job's name ("" for the default: "<master> > N children").
            public string Name = "";
            public List<SavedChild> Children = new List<SavedChild>();
            public bool Auto;
            public bool CaseSensitive;
        }

        [Serializable]
        internal sealed class SavedChild
        {
            public string Renderer = "";
            public List<BlendshapeNameMatch.ManualLink> Links = new List<BlendshapeNameMatch.ManualLink>();
        }

        // Order in the job list.
        [SerializeField] private int jobNumber;
        // The name the user gave the job; blank shows the default (DisplayName).
        [SerializeField] private string jobName = "";
        // Saved children whose renderer was not found on load; written back on save, so they are never lost.
        [SerializeField] private List<SavedChild> missingChildren = new List<SavedChild>();

        internal int JobNumber
        {
            get { return jobNumber; }
            set { jobNumber = value; }
        }

        /// <summary>The job's name, or by default "&lt;master&gt; &gt; N children" ("No master yet" without one).</summary>
        internal string DisplayName
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(jobName)) return jobName.Trim();
                int count = ChildCount;
                return master != null ? master.name + " > " + count + (count == 1 ? " child" : " children") : "No master yet";
            }
        }

        internal SkinnedMeshRenderer Master
        {
            get { return master; }
        }

        internal int ChildCount
        {
            get { return children.FindAll(child => child != null && child.Renderer != null).Count; }
        }

        /// <summary>Run automatically, as the window's own toggle sets it.</summary>
        internal bool Auto
        {
            get { return runAutomatically; }
            set
            {
                if (value == runAutomatically) return;
                runAutomatically = value;
                nextTick = EditorApplication.timeSinceStartup + Interval;
                RiryLog.Info(RiryLog.BlendshapeSync, "Job " + JobNumber + " (" + (master != null ? master.name : "no master") + "): automatic sync " +
                    (value ? "on" : "off") + ".", master);
            }
        }

        internal bool HasOriginals
        {
            get { return originals.Count > 0; }
        }

        internal string Problem
        {
            get { return planError; }
        }

        internal void RunSync()
        {
            SyncNow();
        }

        internal void RunRestore()
        {
            RestoreOriginals();
        }

        internal SavedJob Save()
        {
            var saved = new SavedJob { Master = SceneObjectId.Of(master), Name = jobName ?? "", Auto = runAutomatically, CaseSensitive = caseSensitive };
            foreach (ChildEntry child in children)
            {
                if (child == null || child.Renderer == null) continue;
                var links = new List<BlendshapeNameMatch.ManualLink>();
                foreach (BlendshapeNameMatch.ManualLink link in child.Links)
                {
                    if (link != null && !BlendshapeNameMatch.IsBlank(link)) links.Add(new BlendshapeNameMatch.ManualLink { Source = link.Source, Destination = link.Destination });
                }
                saved.Children.Add(new SavedChild { Renderer = SceneObjectId.Of(child.Renderer), Links = links });
            }
            saved.Children.AddRange(missingChildren);
            return saved;
        }

        /// <summary>
        /// Sets the job from a saved one. Children that are not found are kept aside (missingChildren) and saved again,
        /// so they come back once they resolve. Returns how many were not found.
        /// </summary>
        internal int Load(SavedJob saved, SkinnedMeshRenderer savedMaster)
        {
            master = savedMaster;
            CaptureOriginal(master);
            children.Clear();
            missingChildren.Clear();
            foreach (SavedChild child in saved.Children ?? new List<SavedChild>())
            {
                SkinnedMeshRenderer renderer = SceneObjectId.Find<SkinnedMeshRenderer>(child.Renderer);
                if (renderer == null)
                {
                    missingChildren.Add(child);
                    continue;
                }
                if (children.Exists(entry => entry.Renderer == renderer)) continue;
                children.Add(new ChildEntry { Renderer = renderer, Links = child.Links ?? new List<BlendshapeNameMatch.ManualLink>() });
                CaptureOriginal(renderer);
            }
            EnsureChildRow();
            caseSensitive = saved.CaseSensitive;
            jobName = saved.Name ?? "";
            runAutomatically = saved.Auto;
            nextTick = EditorApplication.timeSinceStartup + Interval;
            InvalidatePlan();
            return missingChildren.Count;
        }

        // ---- For the drawing (UI/BlendshapeSync/BlendshapeSyncWindow) ----------------------------------------------

        /// <summary>
        /// Asks whether to match names case-sensitively when they clash ignoring case (planError is the message); true for
        /// yes. Set by the UI (BlendshapeSyncPrompts); with none set the job never asks.
        /// </summary>
        internal static Func<string, bool> AskCaseSensitive;

        /// <summary>Why the last renderer was refused (CanAssign), for a notification; cleared once read.</summary>
        internal string LastRefusal { get; set; }

        internal string JobName
        {
            get { return jobName ?? ""; }
            set { jobName = value; }
        }

        internal SkinnedMeshRenderer MasterRenderer
        {
            get { return master; }
            set { master = value; }
        }

        internal List<ChildEntry> Children
        {
            get { return children; }
        }

        internal bool CaseSensitive
        {
            get { return caseSensitive; }
            set
            {
                caseSensitive = value;
                lastAmbiguity = null;
            }
        }

        internal bool Busy
        {
            get { return busy; }
        }

        /// <summary>The last pass's result; before any, what the job still needs or that it is ready.</summary>
        internal string Result
        {
            get
            {
                if (result != null) return result;
                return master == null || ChildCount == 0 ? NeedsMeshes : "Ready: Sync Now, or Run automatically.";
            }
        }

        // A new job's master from the Hierarchy entry; refused the same way as picking it in the field.
        internal void UseMaster(SkinnedMeshRenderer renderer)
        {
            if (renderer == null || renderer == master || !CanAssign(renderer, -1)) return;
            master = renderer;
            CaptureOriginal(master);
        }
    }
}

// ============================================================================
// GLOSSARY: Blendshape Sync job
// BlendshapeSyncJob is one partial class: BlendshapeSync/BlendshapeSyncJob(.Checks/.Plan/.Sync).cs.
// ============================================================================
//
// FIELDS ([S] = serialized, survives script reloads)
//   master              [S] SkinnedMeshRenderer  Renderer whose weights are copied.
//   children            [S] List<ChildEntry>     Child rows; the last one is always empty.
//   runAutomatically    [S] bool                 Sync every Interval seconds.
//   caseSensitive       [S] bool                 "Case-sensitive": exact names, including case.
//   originals           [S] List<OriginalState>  Weights captured before the first change; keptOriginals (the live list)
//                       is put back after any Undo/Redo, so an undone setting never drops newer snapshots.
//   jobNumber / jobName [S]                      Order in the list / the user's name for it (blank: DisplayName's default).
//   missingChildren     [S] List<SavedChild>     Saved children not found on Load; saved again, never dropped.
//   plans / planDirty / planError / result / busy / nextTick / lastAmbiguity / ambiguous / dialogPending / loggedPause /
//   ownGroups           The plan, its state, the last pass's outcome, the automatic timer, the ambiguity question, the
//                       pause reason last logged, and the Undo groups this job's passes made.
//   Interval            0.5 s. SyncUndoName / RestoreUndoName: Undo names that also identify own Undo steps.
//   SettingsUndo        "Blendshape Sync settings": Undo name of the job's edits; undoing one saves the jobs.
//
// TYPES
//   ChildEntry      Renderer, Expanded (Manual link foldout), Links (BlendshapeNameMatch.ManualLink).
//   OriginalState   Renderer, Mesh, Names, Weights captured for "Set All to Original".
//   ChildPlan / WeightChange   Internal planning and change records.
//   SavedJob / SavedChild      The saved form: renderers as GlobalObjectId strings (SceneObjectId).
//
// METHODS
//   OnEnable() / OnDisable() / Unsubscribe() / OnPlayModeChanged(state)  Editor events while the job runs.
//   OnUndoRedo(undo) / IsOwnUndo(undo)  Stops automatic sync when this job's own pass is undone.
//   InvalidatePlan() / EnsureChildRow() / EnsureLinkRow(child)  Plan dirty; one empty row kept at the end.
//   EditorTick()               Runs automatic passes.
//   GetPauseReason() / IsAnimatorWindow(window)  Why syncing is paused (Play Mode, animation preview, Animator editing).
//   QueueAmbiguityDialog() / ShowAmbiguityDialog()  Asks AskCaseSensitive (the UI's dialog) once per new ambiguity.
//   JobNumber, DisplayName, Master, ChildCount, Auto, HasOriginals, Problem, RunSync(), RunRestore(), Save(), Load(saved, master).
//   AskCaseSensitive / LastRefusal / JobName / MasterRenderer / Children / CaseSensitive / Busy / Result / UseMaster
//                              What the drawing reads and sets.
