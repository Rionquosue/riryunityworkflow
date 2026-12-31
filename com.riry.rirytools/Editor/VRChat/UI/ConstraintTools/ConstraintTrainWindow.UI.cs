using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Everything Constraint Tools' Train tab draws. It is shown in a tab of
    /// ConstraintToolWindow (and the Main Menu), whose menu entries are in
    /// RiryToolsVRChatMenus.cs. The state and the actions behind the buttons are in
    /// ConstraintTrainWindow.cs; both files are one class, so methods and fields
    /// can be moved between them freely. A glossary is at the bottom.
    /// </summary>
    internal sealed partial class ConstraintTrainWindow
    {
        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            bool blocked = EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling;
            if (blocked) EditorGUILayout.HelpBox("Unavailable in Play Mode or while compiling.", MessageType.Info);

            scroll = EditorGUILayout.BeginScrollView(scroll);
            using (new EditorGUI.DisabledScope(blocked))
            {
                var realBones = new List<Transform>();
                DrawRealChain(realBones);
                EditorGUILayout.Space();
                DrawTargets(realBones);
                EditorGUILayout.Space();
                DrawTiming();
                EditorGUILayout.Space();
                DrawOutput();
            }
            EditorGUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.Info);
        }

        private void DrawRealChain(List<Transform> realBones)
        {
            EditorGUILayout.LabelField("Real bone chain", EditorStyles.boldLabel);
            Transform pickedStart = (Transform)EditorGUILayout.ObjectField("Start (RB1)", realStart, typeof(Transform), true);
            if (pickedStart != realStart)
            {
                Undo.RecordObject(this, SettingsUndo);
                realStart = pickedStart;
                realEnd = avatarRoot = startPosition = null;
                boneStarts = new Transform[0];
                chainStarts = new Transform[ConstraintTrainPlanner.MaxChains];
                status = null;
            }
            realEnd = RiryToolGUI.Set(this, SettingsUndo, realEnd, (Transform)EditorGUILayout.ObjectField("End", realEnd, typeof(Transform), true));
            if (avatarRoot == null && realStart != null)
                avatarRoot = ConstraintTrainChains.FindAvatarRoot(realStart);
            avatarRoot = RiryToolGUI.Set(this, SettingsUndo, avatarRoot, (Transform)EditorGUILayout.ObjectField(
                new GUIContent("Avatar root", "Animation paths are relative to this Animator. " +
                    "Defaults to the outermost Animator above the chain."),
                avatarRoot, typeof(Transform), true));

            if (realStart == null || realEnd == null) return;
            ConstraintChainSummary.Draw(realStart, realEnd, realBones);
        }

        private void DrawTargets(List<Transform> realBones)
        {
            EditorGUILayout.LabelField("Targets", EditorStyles.boldLabel);
            int chains = EditorGUILayout.IntSlider("Physics chains", chainCount, 1, ConstraintTrainPlanner.MaxChains);
            if (chains != chainCount)
            {
                Undo.RecordObject(this, SettingsUndo);
                // The chain ends spread out again after the train end; the train end stays.
                chainEnds = ConstraintTrainPlanner.DefaultChainEnds(trainEnd, chains);
                chainCount = chains;
            }
            addEndpoints = RiryToolGUI.Set(this, SettingsUndo, addEndpoints, EditorGUILayout.Toggle(
                new GUIContent("Add endpoints", "Generated physics chains get an extra end bone that " +
                    "repeats the offset between the last two real bones."), addEndpoints));

            bool canGenerate = realBones.Count > 0 && ConstraintTrainApply.GenerationError(realBones) == null;
            startMode = RiryToolGUI.Set(this, SettingsUndo, startMode, EditorGUILayout.Popup(
                new GUIContent("Start position", "Where each bone is constrained until the train reaches it. None: the bone stays at " +
                    "rest, then blends from rest onto physics chain 1. All: one object for every bone. Per bone: one object each."),
                startMode, StartModes.Select(m => new GUIContent(m)).ToArray()));
            using (new EditorGUI.IndentLevelScope())
            {
                if (startMode == StartAll)
                {
                    startPosition = RiryToolGUI.Set(this, SettingsUndo, startPosition, (Transform)EditorGUILayout.ObjectField(
                        new GUIContent("Object", "Every bone is constrained here until the train reaches it. Rest is the constraints switched off."),
                        startPosition, typeof(Transform), true));
                }
                else if (startMode == StartPerBone && realBones.Count > 1)
                {
                    // One field per moving bone: the real chain without its end bone.
                    if (boneStarts.Length != realBones.Count - 1)
                    {
                        var resized = new Transform[realBones.Count - 1];
                        Array.Copy(boneStarts, resized, Mathf.Min(boneStarts.Length, resized.Length));
                        boneStarts = resized;
                    }
                    for (int bone = 0; bone < boneStarts.Length; bone++)
                    {
                        boneStarts[bone] = RiryToolGUI.Set(this, SettingsUndo, boneStarts[bone], (Transform)EditorGUILayout.ObjectField(
                            new GUIContent(realBones[bone].name, "Bone " + realBones[bone].name + " is constrained here until the train reaches it."),
                            boneStarts[bone], typeof(Transform), true));
                    }
                }
            }
            for (int c = 0; c < chainCount; c++)
            {
                chainStarts[c] = RiryToolGUI.Set(this, SettingsUndo, chainStarts[c], DrawChainRow("Physics chain " + (c + 1), chainStarts[c], realBones,
                    ConstraintTrainChains.ChainPrefix(c), addEndpoints, canGenerate));
            }
            using (new EditorGUI.DisabledScope(!canGenerate))
            {
                if (GUILayout.Button("Generate all missing chains")) Act(() => GenerateMissing(realBones));
            }
            if (realBones.Count > 0 && !canGenerate)
                EditorGUILayout.HelpBox(ConstraintTrainApply.GenerationError(realBones), MessageType.Warning);
        }

        private Transform DrawChainRow(string label, Transform start, List<Transform> realBones,
            string prefix, bool endpoint, bool canGenerate)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                start = (Transform)EditorGUILayout.ObjectField(label, start, typeof(Transform), true);
                using (new EditorGUI.DisabledScope(!canGenerate || start != null))
                {
                    if (GUILayout.Button(new GUIContent("Generate", "Create " + prefix + "* empties."),
                        GUILayout.Width(75)))
                        start = Act(() => Generate(realBones, prefix, endpoint));
                }
            }
            return start;
        }

        private void DrawTiming()
        {
            EditorGUILayout.LabelField("Timing", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                trainEnd = RiryToolGUI.Set(this, SettingsUndo, trainEnd, EditorGUILayout.Slider(
                    new GUIContent("Train end", "Value where every bone reaches its physics chain 1 bone."),
                    trainEnd, 0.01f, 1f));
                if (GUILayout.Button("Default", GUILayout.Width(65)))
                    trainEnd = RiryToolGUI.Set(this, SettingsUndo, trainEnd, ConstraintTrainPlanner.DefaultTrainEnd(chainCount));
            }
            var unit = new Rect(0, 0, 1, 1);
            EditorGUI.BeginChangeCheck();
            AnimationCurve step = EditorGUILayout.CurveField(
                new GUIContent("Train step curve", "Shape of each move from one target to the next."),
                stepCurve, Color.cyan, unit);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(this, SettingsUndo);
                stepCurve = step;
            }
            using (new EditorGUI.DisabledScope(chainCount < 2))
            {
                EditorGUI.BeginChangeCheck();
                AnimationCurve blend = EditorGUILayout.CurveField(
                    new GUIContent("Chain blend curve",
                        "Influence of the next physics chain across each blend. Rescaled to run 0 to 1."),
                    blendCurve, Color.green, unit);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(this, SettingsUndo);
                    blendCurve = blend;
                }
            }
            for (int c = 0; c < chainCount - 1; c++)
            {
                chainEnds[c] = RiryToolGUI.Set(this, SettingsUndo, chainEnds[c], EditorGUILayout.Slider(
                    new GUIContent("Chain " + (c + 2) + " end", "Value where every bone reaches physics chain " + (c + 2) + "."),
                    chainEnds[c], 0.01f, 1f));
            }
            string settingsError = ConstraintTrainPlanner.Validate(CurrentSettings(1));
            if (settingsError != null) EditorGUILayout.HelpBox(settingsError, MessageType.Warning);
        }

        // Shown only for a prefab instance in a scene; in Prefab Mode the chains save with the prefab.
        private void DrawPrefabSave()
        {
            if (realStart == null || EditorUtility.IsPersistent(realStart) || !PrefabUtility.IsPartOfPrefabInstance(realStart) ||
                PrefabStageUtility.GetPrefabStage(realStart.gameObject) != null)
                return;
            // The outermost prefab receives the changes, even when the bones come from a model nested in it.
            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(realStart);
            string source = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
            if (!PrefabUtility.IsPartOfImmutablePrefab(root))
            {
                EditorGUILayout.HelpBox("These bones are in an instance of " + source + ". Generated chains and constraints " +
                    "are overrides in this scene until saved to the prefab.", MessageType.Info);
                if (GUILayout.Button("Save as Prefab Overrides")) { Act(SaveToPrefab); RiryToolGUI.ExitAfterModal(); }
                return;
            }
            EditorGUILayout.HelpBox(source + " is a model or read-only prefab and cannot hold overrides. Saving creates " +
                ConstraintTrainPrefabs.RootPrefabPath(source) + " as a variant of it with these changes, and connects " +
                "this object to it.", MessageType.Info);
            if (GUILayout.Button("Save to " + Path.GetFileName(ConstraintTrainPrefabs.RootPrefabPath(source)))) { Act(SaveToPrefab); RiryToolGUI.ExitAfterModal(); }
        }

        private void DrawOutput()
        {
            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
            clip = RiryToolGUI.Set(this, SettingsUndo, clip, (AnimationClip)EditorGUILayout.ObjectField(
                new GUIContent("Clip", "Leave empty to save a new clip. An assigned clip is replaced."),
                clip, typeof(AnimationClip), false));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Set up constraints")) { Act(SetUpConstraints); RiryToolGUI.ExitAfterModal(); }
                if (GUILayout.Button("Build animation")) { Act(BuildAnimation); RiryToolGUI.ExitAfterModal(); }
            }
            DrawPrefabSave();
        }
    }
}

// ============================================================================
// GLOSSARY
// Names used by the window, and where each lives. Both window files are one
// partial class, so every field and method below is reachable from either.
// ============================================================================
//
// FIELDS (ConstraintTrainWindow.cs; [S] = serialized, survives script reloads)
//   avatarRoot      [S] Transform      Animator root; clip paths are relative to it.
//                                      Filled with the outermost Animator above realStart.
//   realStart       [S] Transform      First real bone, RB1 (closest to the root).
//   realEnd         [S] Transform      Last real bone of the chain.
//   chainCount      [S] int            Physics chains used, 1..ConstraintTrainPlanner.MaxChains.
//   startMode       [S] int            Start position: StartNone (each bone stays at rest, the constraints off, until the
//                                      train reaches it), StartAll (startPosition for every bone) or StartPerBone
//                                      (boneStarts); StartModes are the popup's names.
//   startPosition   [S] Transform      The one start object for every bone (StartAll).
//   boneStarts      [S] Transform[]    One start object per moving bone (StartPerBone), resized to the chain.
//   chainStarts     [S] Transform[]    First bone of each physics chain (Phys1_..Phys5_).
//   addEndpoints    [S] bool           Generated physics chains get an extra _End bone.
//   trainEnd        [S] float          Value where every bone reaches physics chain 1 (the train ends).
//   chainEnds       [S] float[]        Value where every bone reaches physics chain c+2 (Chain 2 end, ...).
//   stepCurve       [S] AnimationCurve Shape of each move from one target to the next.
//   blendCurve      [S] AnimationCurve Influence of the next chain across a blend.
//   clip            [S] AnimationClip  Output clip; empty saves a new one.
//   status              string         Message shown at the bottom of the window. Act(action) / Act<T>(func): the action
//                                      buttons run through it, so each status set is also logged
//                                      ([RiryTools/Constraint Tools] Train: ...), even when set again to the same text.
//   scroll              Vector2        Scroll position of the window.
//   SettingsUndo        const string   "Constraint Train settings": Undo name of every field edit.
//
// MENU ENTRIES (Editor/VRChat/UI/RiryToolsVRChatMenus.cs; the window is Editor/VRChat/UI/ConstraintTools/ConstraintToolWindow.cs)
//   Tools/RiryTools/General Tools/Constraint Tools/<tab>       -> ConstraintToolWindow.Open(tab)
//   GameObject/RiryTools/General Tools/Constraint Tools/Train  -> ConstraintToolWindow.OpenTrainFromHierarchy(): this tab, UseSelection
//
// UI METHODS (ConstraintTrainWindow.UI.cs)
//   OnGUI()                        Draws the sections in order; blocks them in Play Mode.
//   DrawRealChain(realBones)       Start, end and avatar root fields; fills realBones.
//   DrawTargets(realBones)         Chain count, endpoints, Start position (None, All, Per bone) and its objects, the
//                                  physics chain rows, Generate all missing chains.
//   DrawChainRow(...)              One target row: object field plus Generate button.
//   DrawTiming()                   Train end, step curve, blend curve, Chain 2 end ... Chain N end.
//   DrawOutput()                   Clip field, Set up constraints, Build animation.
//   DrawPrefabSave()               Save as Prefab Overrides / Save to <name>_ROOT (prefab instances only).
//
// ACTIONS AND HELPERS (ConstraintTrainWindow.cs)
//   UseSelection(active, selected) Internal; sets realStart (and realEnd from a selected descendant), recorded for Undo; a
//                                  new start clears the avatar root, start objects, chains and end.
//   OnEnable() / OnUndoRedo()      minSize 420 x 480 and field repair (array lengths, curves, chain ends); repaints on
//                                  Undo/Redo.
//   SettingsUndo                   Every field edit goes through RiryToolGUI.Set with it, so Ctrl+Z puts back the chain,
//                                  start objects, slots, timing, curves and clip; generating also fills slots undoably.
//   SaveToPrefab()                 Applies overrides to the prefab, or saves a _ROOT variant (ConstraintTrainPrefabs).
//   CurrentSettings(boneCount)     Planner settings from the timing fields and the start mode.
//   Generate(realBones, prefix, endpoint)  One slot's Generate button: ConstraintTrainApply.GenerateChain, with its status.
//   GenerateMissing(realBones)     Generates every empty physics chain slot, one undo group (ConstraintTrainApply.UndoName).
//   TryGather(out plan, out error) Validates the chain, avatar root, settings, start objects (not inside the real chain,
//                                  inside the avatar root) and physics chains (no target shared between chains), and fills
//                                  a ConstraintTrainPlan.
//   TryFollowTargets(...)          Follows one physics chain alongside the real bones; its targets must not be inside the
//                                  real chain and must be inside the avatar root.
//   SetUpConstraints()             Asks before replacing existing VRC Parent Constraints, then
//                                  ConstraintTrainApply.SetUpConstraints.
//   BuildAnimation()               A new clip (save panel, ConstraintTrainApply.CreateClip) or, after asking, every curve of
//                                  the clip replaced (ClipError, ReplaceClip). Status: "Built '<clip>'. Drive it with
//                                  Motion Time."
//
// OTHER FILES
//   ConstraintTrainApply (Editor/VRChat/ConstraintTools/ConstraintTrain/ConstraintTrainApply.cs)
//     UndoName, GenerationError, GenerateChain, ConstraintsToReplace, SetUpConstraints, ClipFileName, CreateClip,
//     ClipError, ReplaceClip.
//   ConstraintTrainPlan (Editor/VRChat/ConstraintTools/ConstraintTrain/ConstraintTrainPlan.cs)
//     What TryGather fills: the real bones, start objects, physics chains, settings and avatar root.
//   ConstraintTrainChains (Editor/VRChat/ConstraintTools/ConstraintTrain/ConstraintTrainChains.cs)
//     RestPrefix, ChainPrefix(c), TryFollowChain, FindExisting, AnimationPathError, FindSharedTarget, FindAvatarRoot.
//   Shared with Bezier and Insertable prop (Editor/VRChat/Components/)
//     ConstraintToolChains: EndpointSuffix, TryCollectChain, DeepestSelectedBelow, CreateChain.
//     ConstraintToolSources: SourceWeightProperty, AddSources, ApplyDefaults. ConstraintToolObjects: CreateEmpty.
//   ConstraintTrainPlanner (Editor/VRChat/ConstraintTools/ConstraintTrain/ConstraintTrainPlanner.cs)
//     MaxChains, Settings, DefaultTrainEnd, DefaultChainEnds, Validate, SourceCount, ChainSource,
//     EvaluateWeights, BreakTimes, Shape, DescribeSource, BuildCurves.
//   ConstraintTrainPrefabs (Editor/VRChat/ConstraintTools/ConstraintTrain/ConstraintTrainPrefabs.cs)
//     Changes, Collect(bone, end, isConstraint) (only chains added beside the start and constraints on the real chain
//     or inside those chains; TrainScope), Describe (names for the Apply dialog), IsGeneratedChain, ApplyToSource
//     (one Undo group, collapsed in finally), RootPrefabPath, SaveAsRootVariant.
