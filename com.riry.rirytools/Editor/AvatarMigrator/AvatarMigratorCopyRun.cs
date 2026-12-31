using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// One Avatar Migration Assistant run: copies the chosen component types from the
    /// source avatar to the target in run order (AvatarMigratorCopyTypes.All), then re-points
    /// references (AvatarMigratorCopyRun.RepointReferences.cs), corrects rotation (AvatarMigratorCopyRun.CorrectRotation.cs) and
    /// scale (AvatarMigratorCopyRun.CorrectScale.cs). A dry run goes first and lists the components the target already has
    /// with every value the same (AvatarMigratorCopyRun.Duplicates.cs); the run then leaves those out.
    /// The whole run is one Undo group; the source is never written to. Every step has its
    /// own try/catch, so one failure is logged and the rest goes on. Split into parts by
    /// what they do: this file runs the steps and copies components generically.
    /// </summary>
    internal sealed partial class AvatarMigratorCopyRun
    {
        private readonly AvatarMigratorMatchObjects map;
        private readonly AvatarMigratorSettings settings;
        private readonly AvatarMigratorPreFlightAnswers answers;
        private readonly Transform sourceRoot;
        private readonly Transform targetRoot;
        private readonly HashSet<Transform> ignored;
        private readonly AvatarMigratorPrefabScope scope;
        private readonly AvatarMigratorPrefabScope targetScope;

        // Source component to the target component it was copied into.
        private readonly Dictionary<Component, Component> copied = new Dictionary<Component, Component>();
        // Components this run added to the target.
        private readonly List<Component> made = new List<Component>();
        // Objects of the temporary constraint copy, to the source objects they copy (AvatarMigratorCopyRun.UpgradeConstraints.cs).
        private readonly Dictionary<Object, Object> alias = new Dictionary<Object, Object>();

        private readonly AvatarMigratorRunReport report = new AvatarMigratorRunReport();
        // Told each step's name (the window's progress bar); may be null.
        private Action<string> progress;

        private AvatarMigratorCopyRun(AvatarMigratorMatchObjects map, AvatarMigratorSettings settings, AvatarMigratorPreFlightAnswers answers, HashSet<Transform> ignored)
        {
            this.map = map;
            this.settings = settings;
            this.answers = answers;
            this.ignored = ignored;
            sourceRoot = map.SourceRoot;
            targetRoot = map.TargetRoot;
            scope = new AvatarMigratorPrefabScope(sourceRoot);
            targetScope = new AvatarMigratorPrefabScope(targetRoot);
        }

        /// <summary>
        /// Finds the duplicates with a dry run and logs them, then runs the copy without them. Returns the report.
        /// </summary>
        internal static AvatarMigratorRunReport Execute(AvatarMigratorMatchObjects map, AvatarMigratorSettings settings, AvatarMigratorPreFlightAnswers answers,
            HashSet<Transform> ignored, Action<string> progress = null)
        {
            AvatarMigratorCopyRun simulation = Simulate(map, settings, answers, ignored,
                progress == null ? (Action<string>)null : name => progress("Dry run: " + name));
            List<string> identical = simulation.report.Identical;
            RiryLog.Info(RiryLog.AvatarMigration, identical.Count == 0 ? "Dry run: no component is already on the target with the same values." :
                "Dry run. " + AvatarMigratorRunReport.IdenticalTitle + "\n- " + string.Join("\n- ", identical), map.TargetRoot.gameObject);
            var run = new AvatarMigratorCopyRun(map, settings, answers, ignored) { progress = progress, duplicates = simulation.duplicates };
            if (!simulation.duplicatesFound)
                run.report.PossibleIssues.Add("The check for duplicates failed (see the Console), so components the target already has may have been copied again.");
            run.Run(false);
            return run.report;
        }

        /// <summary>
        /// The same run, then every change undone (the run is only scene changes, all recorded for Undo), so the report says
        /// what Copy would copy, repoint and leave out while the target is left as it was.
        /// </summary>
        internal static AvatarMigratorRunReport DryRun(AvatarMigratorMatchObjects map, AvatarMigratorSettings settings, AvatarMigratorPreFlightAnswers answers,
            HashSet<Transform> ignored, Action<string> progress = null)
        {
            AvatarMigratorRunReport report = Simulate(map, settings, answers, ignored, progress).report;
            report.DryRun = true;
            report.RepackedRoots.Clear();
            return report;
        }

        // A run with every change undone, and the map put back as it was.
        private static AvatarMigratorCopyRun Simulate(AvatarMigratorMatchObjects map, AvatarMigratorSettings settings, AvatarMigratorPreFlightAnswers answers,
            HashSet<Transform> ignored, Action<string> progress)
        {
            Action restoreMap = map.Restorer();
            Undo.IncrementCurrentGroup();
            int before = Undo.GetCurrentGroup();
            var simulation = new AvatarMigratorCopyRun(map, settings, answers, ignored) { progress = progress };
            try
            {
                simulation.Run(true);
            }
            finally
            {
                Undo.RevertAllDownToGroup(before);
                restoreMap();
            }
            return simulation;
        }

        private void Run(bool dryRun)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(AvatarMigratorWindow.Title);
            Undo.RegisterFullObjectHierarchyUndo(targetRoot.gameObject, AvatarMigratorWindow.Title);
            try
            {
                // First, so the placed prefabs' objects are in the map for every step after.
                if (answers.RepackPrefabs) Step("Placing unpacked prefabs as child prefabs", RepackPrefabs);
                foreach (AvatarMigratorCopyType type in AvatarMigratorCopyTypes.All)
                {
                    AvatarMigratorTypeSettings typeSettings = settings.Type(type);
                    if (typeSettings.Enabled && type.Available && (!type.NeedsSdk || AvatarMigratorWindow.SdkPresent))
                        Step(type.Label, () => CopyStep(type, typeSettings));
                    // Active state, tag and layer (Transforms sub-options) have their place after Cameras.
                    if (type.Rule == AvatarMigratorCopyTypes.CamerasRule) Step("Active state, tag and layer", CopyActiveTagLayer);
                }
                // Flush component creation before tracking corrections to the newly created objects.
                Undo.FlushUndoRecordObjects();
                Undo.IncrementCurrentGroup();
                Undo.SetCurrentGroupName(AvatarMigratorWindow.Title);
                Step("Re-pointing references", RepointReferences);
                Step("Checking blendshape names", FixDescriptorBlendshapes);
                Step("Correcting rotation", CorrectRotation);
                Step("Correcting scale", CorrectScale);
                // Compared with their final values; Copy then leaves them out from the start.
                if (dryRun) Step("Finding duplicates", FindDuplicates);
            }
            finally
            {
                Step("Removing the temporary constraint copy", RemoveConstraintCopy);
                if (!dryRun)
                {
                    EditorUtility.SetDirty(targetRoot.gameObject);
                    EditorSceneManager.MarkSceneDirty(targetRoot.gameObject.scene);
                }
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(group);
            }
            report.Copied = dryRun ? copied.Count - report.Identical.Count : CopiedCount();
        }

        // One step: logged and reported on failure, the run goes on.
        private void Step(string name, Action step)
        {
            AvatarMigratorStep.Run(name, step, report, targetRoot, progress);
        }

        private void CopyStep(AvatarMigratorCopyType type, AvatarMigratorTypeSettings typeSettings)
        {
            switch (type.Rule)
            {
                case AvatarMigratorCopyTypes.PrefabsRule:
                    CopyPrefabs(typeSettings);
                    return;
                case AvatarMigratorCopyTypes.TransformsRule:
                    CopyTransforms(typeSettings);
                    return;
                case AvatarMigratorCopyTypes.MeshRenderersRule:
                    if (answers.CopyMeshRenderers) CopyMeshRenderers(typeSettings);
                    return;
                case AvatarMigratorCopyTypes.SkinnedMeshRenderersRule:
                    CopySkinnedMeshRenderers();
                    return;
                case AvatarMigratorCopyTypes.DescriptorRule:
                    CopyAvatarDescriptor();
                    return;
            }
            if (type.Rule == AvatarMigratorCopyTypes.UnityConstraintRule && answers.UpgradeConstraints)
            {
                CopyUpgradedConstraints(type, typeSettings);
                return;
            }
            foreach (Type component in type.Types) CopyComponents(type, typeSettings, component);
        }

        // ---- Generic copying ------------------------------------------------------

        /// <summary>Copies every source component of the type, after clearing the target's when Replace is on.</summary>
        private void CopyComponents(AvatarMigratorCopyType type, AvatarMigratorTypeSettings typeSettings, Type componentType)
        {
            if (typeSettings.Replace) ClearTarget(componentType);
            foreach (Component source in sourceRoot.GetComponentsInChildren(componentType, true))
            {
                if (!InScope(source.transform) || !TypeRuleAllows(type, source)) continue;
                Transform target = TargetFor(source.transform, typeSettings.CreateMissing);
                if (target == null)
                {
                    report.NotCopied.Add(Describe(source) + ": its object has no match on the target (Create missing objects is off).");
                    continue;
                }
                if (!TargetRuleAllows(type, source, target)) continue;
                CopyComponent(source, target.gameObject);
            }
        }

        /// <summary>
        /// Copies one component's values through Unity's component clipboard onto the target
        /// object: into the existing one for types Unity allows once per object, else into a
        /// new one. Its references are re-pointed later. One the dry run found to be a duplicate is not copied.
        /// </summary>
        private Component CopyComponent(Component source, GameObject target)
        {
            Component same = AlreadyThere(source, target);
            if (same != null)
            {
                kept[source] = same;
                report.Identical.Add(Describe(same));
                return same;
            }
            Type type = source.GetType();
            Component destination = OncePerObject(type) ? target.GetComponent(type) : null;
            if (destination == null)
            {
                destination = Undo.AddComponent(target, type);
                if (destination == null)
                {
                    report.NotCopied.Add(Describe(source) + ": Unity did not allow adding it to " + target.name + ".");
                    return null;
                }
                made.Add(destination);
            }
            else Undo.RecordObject(destination, AvatarMigratorWindow.Title);
            if (!ComponentUtility.CopyComponent(source) || !ComponentUtility.PasteComponentValues(destination))
            {
                report.NotCopied.Add(Describe(source) + ": its values could not be copied.");
                return destination;
            }
            copied[source] = destination;
            // A particle system's renderer is a separate component that comes with it.
            var particles = source as ParticleSystem;
            if (particles != null)
            {
                var sourceRenderer = source.GetComponent<ParticleSystemRenderer>();
                var targetRenderer = target.GetComponent<ParticleSystemRenderer>();
                if (sourceRenderer != null && targetRenderer != null && ComponentUtility.CopyComponent(sourceRenderer))
                {
                    Undo.RecordObject(targetRenderer, AvatarMigratorWindow.Title);
                    ComponentUtility.PasteComponentValues(targetRenderer);
                    copied[sourceRenderer] = targetRenderer;
                }
            }
            return destination;
        }

        // Types Unity allows only once per GameObject: "add" pastes into the existing one.
        private static bool OncePerObject(Type type)
        {
            if (typeof(Light).IsAssignableFrom(type) || typeof(UnityEngine.Animations.IConstraint).IsAssignableFrom(type) ||
                typeof(Transform).IsAssignableFrom(type) || typeof(Rigidbody).IsAssignableFrom(type) || typeof(Renderer).IsAssignableFrom(type) ||
                typeof(MeshFilter).IsAssignableFrom(type) || typeof(Animator).IsAssignableFrom(type) || typeof(ParticleSystem).IsAssignableFrom(type))
                return true;
            for (Type current = type; current != null && current != typeof(Component); current = current.BaseType)
            {
                if (current.GetCustomAttributes(typeof(DisallowMultipleComponent), false).Length > 0) return true;
            }
            return false;
        }

        /// <summary>
        /// Replace: removes the target's components of the type, never the source's, and only on objects the run copies
        /// into: those matched to a source object in scope (InScope). Components on target-only objects, on objects matched
        /// to ignored or child-prefab source objects, and inside the target's child prefab instances (those the Prefabs
        /// step keeps or places) are kept, since nothing would be copied back in their place.
        /// </summary>
        private void ClearTarget(Type componentType)
        {
            if (typeof(Transform).IsAssignableFrom(componentType)) return;
            foreach (Component existing in targetRoot.GetComponentsInChildren(componentType, true))
            {
                if (existing == null || made.Contains(existing)) continue;
                if (targetScope.ChildPrefabRoot(existing.transform) != null || !InScope(map.SourceOf(existing.transform))) continue;
                try
                {
                    Undo.DestroyObjectImmediate(existing);
                }
                catch (Exception exception)
                {
                    report.NotCopied.Add(Describe(existing) + " on the target could not be removed for Replace: " + exception.Message);
                    RiryLog.Exception(RiryLog.AvatarMigration, "Replace could not remove " + Describe(existing), exception, existing);
                }
            }
        }

        // ---- Objects --------------------------------------------------------------

        /// <summary>
        /// False for objects the copiers leave alone: ignored ones, and objects inside a child
        /// prefab instance, which is copied whole by the Prefabs step instead (AvatarMigratorCopyRun.Prefabs.cs).
        /// </summary>
        private bool InScope(Transform source)
        {
            return source != null && !ignored.Contains(source) && scope.ChildPrefabRoot(source) == null;
        }

        /// <summary>
        /// The target object for a source object: its match, or, with createMissing, a new
        /// object made for each missing step below the nearest matched parent (feature 4).
        /// </summary>
        private Transform TargetFor(Transform source, bool createMissing)
        {
            Transform target = map.TargetOf(source);
            if (target != null || !createMissing) return target;
            var missing = new List<Transform>();
            Transform current = source;
            while (current != null && map.TargetOf(current) == null)
            {
                missing.Add(current);
                current = current.parent;
            }
            if (current == null) return null;
            Transform parent = map.TargetOf(current);
            for (int i = missing.Count - 1; i >= 0; i--)
            {
                Transform step = missing[i];
                var created = new GameObject(step.name);
                Undo.RegisterCreatedObjectUndo(created, AvatarMigratorWindow.Title);
                created.transform.SetParent(parent, false);
                created.transform.localPosition = step.localPosition;
                created.transform.localRotation = step.localRotation;
                created.transform.localScale = step.localScale;
                created.transform.SetSiblingIndex(Mathf.Min(step.GetSiblingIndex(), parent.childCount - 1));
                map.AddCreated(step, created.transform);
                report.CreatedObjects++;
                parent = created.transform;
            }
            return parent;
        }

        private string Describe(Component component)
        {
            if (component == null) return "A missing component";
            Transform root = component.transform.IsChildOf(targetRoot) ? targetRoot : sourceRoot;
            string path = AnimationUtility.CalculateTransformPath(component.transform, root);
            return ObjectNames.NicifyVariableName(component.GetType().Name) + " on " + (path.Length == 0 ? component.name : path);
        }
    }
}

// ============================================================================
// GLOSSARY: Avatar Migration Assistant run (AvatarMigratorCopyRun.cs, window: Editor/UI/AvatarMigrator/AvatarMigratorWindow.cs)
// The run is one partial class split by job: AvatarMigratorCopyRun.cs (steps, generic copy, objects), AvatarMigratorCopyRun.TypeRules.cs (per-type
// rules), AvatarMigratorCopyRun.Prefabs.cs (feature 11), AvatarMigratorCopyRun.UpgradeConstraints.cs (Unity to VRC constraints), AvatarMigratorCopyRun.RepointReferences.cs
// (feature 5), AvatarMigratorCopyRun.Duplicates.cs (feature 12), AvatarMigratorCopyRun.CorrectRotation.cs (feature 7), AvatarMigratorCopyRun.CorrectScale.cs (feature 6).
// ============================================================================
//
// AvatarMigratorCopyRun
//   CopyStep(type, settings)  The entry's built-in rule (prefabs, transforms, meshrenderers, skinnedmeshrenderers,
//                        descriptor, unityconstraint with the upgrade), else every one of its types copied generically.
//   Execute(map, settings, answers, ignored)  The run: one Undo group (RegisterFullObjectHierarchyUndo on the target),
//                        each type's step in run order, active state/tag/layer after Cameras, then references, rotation
//                        and scale. A dry run goes first (Simulate) and its duplicates are logged and left out. Each step in its own try/catch (Step). Returns the AvatarMigratorRunReport.
//   DryRun / Simulate    The run with every change undone and the map put back; only it looks for duplicates (FindDuplicates).
//   copied / made / alias  Source component to its target copy; components added this run; temporary-copy objects to
//                        the source objects they copy.
//   ClearTarget(componentType)  Replace: removes the type's target components only on objects matched to an in-scope
//                        source object; target-only objects, ignored or child-prefab matches, and the target's child
//                        prefab instances (targetScope) keep theirs.
//   CopyComponents(type, settings, componentType)  Replace clears the target's first (ClearTarget); then every source
//                        component in scope (InScope: not ignored, not inside a child prefab) is copied onto its target
//                        (TargetFor: its match, or new objects when Create missing objects is on, added to the map).
//   CopyComponent(source, target)  Unity's component clipboard; pastes into the existing component for types allowed once
//                        per object (OncePerObject), else into a new one; a ParticleSystem brings its renderer's values.
