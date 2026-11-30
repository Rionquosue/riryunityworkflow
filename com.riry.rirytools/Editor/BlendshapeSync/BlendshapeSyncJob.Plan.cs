using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Blendshape Sync plan: matches the master's blendshape names to each child's indices.
    /// </summary>
    internal sealed partial class BlendshapeSyncJob
    {
        private bool PlanIsCurrent()
        {
            if (planDirty || master == null || master.sharedMesh != plannedMasterMesh ||
                plannedMasterMesh == null || !NamesAreCurrent(plannedMasterMesh, plannedMasterNames))
                return false;
            int active = 0;
            foreach (ChildEntry child in children)
            {
                if (child.Renderer == null) continue;
                if (active >= plans.Count) return false;
                ChildPlan plan = plans[active++];
                if (child.Renderer != plan.Renderer || plan.Renderer.sharedMesh != plan.Mesh ||
                    plan.Mesh == null || !NamesAreCurrent(plan.Mesh, plan.Names))
                    return false;
            }
            return active == plans.Count;
        }

        private bool BuildPlan()
        {
            plans.Clear();
            planError = null;
            ambiguous = false;
            planDirty = false;
            plannedMasterMesh = master != null ? master.sharedMesh : null;
            plannedMasterCount = plannedMasterMesh != null ? plannedMasterMesh.blendShapeCount : 0;
            plannedMasterNames = plannedMasterMesh != null ? BlendshapeNames.Of(plannedMasterMesh) : null;
            string error = RendererError(master);
            if (error != null)
            {
                planError = "Master: " + error;
                return false;
            }
            string[] sources = plannedMasterNames;
            HashSet<SkinnedMeshRenderer> assigned = new HashSet<SkinnedMeshRenderer>();
            // Keep all participants in the cache, including when a link is invalid.
            // A blocked pass then waits for an edit instead of rebuilding every tick.
            foreach (ChildEntry child in children)
            {
                if (child.Renderer == null) continue;
                Mesh mesh = child.Renderer.sharedMesh;
                plans.Add(new ChildPlan
                {
                    Entry = child, Renderer = child.Renderer, Mesh = mesh,
                    ShapeCount = mesh != null ? mesh.blendShapeCount : 0,
                    Names = mesh != null ? BlendshapeNames.Of(mesh) : null
                });
            }
            foreach (ChildPlan plan in plans)
            {
                error = RendererError(plan.Renderer);
                if (error == null && (plan.Renderer == master || !assigned.Add(plan.Renderer)))
                    error = "A renderer may only be assigned once, and cannot sync to itself.";
                // Jobs saved before this check, or loaded together, may still clash.
                if (error == null)
                {
                    foreach (BlendshapeSyncJob other in BlendshapeSyncJobs.All())
                    {
                        if (other != this && other.children.Exists(entry => entry.Renderer == plan.Renderer))
                            error = "It is also a child in job " + other.JobNumber + "; two jobs would overwrite each other.";
                    }
                }
                if (error == null && Reaches(plan.Renderer, master)) error = LoopError(master, plan.Renderer);
                if (error != null)
                {
                    planError = "Child " + plan.Renderer.name + ": " + error;
                    return false;
                }
                bool collision;
                if (!BlendshapeNameMatch.TryBuildLinks(sources, plan.Names, plan.Entry.Links, caseSensitive,
                    plan.Links, out error, out collision))
                {
                    ambiguous = collision;
                    planError = "Child " + plan.Renderer.name + ": " + error;
                    QueueAmbiguityDialog();
                    return false;
                }
            }
            if (plans.Count == 0)
            {
                planError = "Assign at least one child.";
                return false;
            }
            lastAmbiguity = null;
            return true;
        }

        private static bool NamesAreCurrent(Mesh mesh, string[] names)
        {
            if (names == null || mesh.blendShapeCount != names.Length) return false;
            for (int i = 0; i < names.Length; i++)
                if (mesh.GetBlendShapeName(i) != names[i]) return false;
            return true;
        }
    }
}

// ============================================================================
// GLOSSARY: Blendshape Sync plan
// BlendshapeSyncWindow is one partial class: UI/BlendshapeSync/BlendshapeSyncWindow(.UI).cs and BlendshapeSync/BlendshapeSyncWindow.*.cs, BlendshapeSyncJob.cs.
// ============================================================================
//
// BlendshapeSyncWindow (this part)
//   PlanIsCurrent()            The plan still matches the master and children (meshes, names, counts).
//   BuildPlan()                Match blendshape names to indices (BlendshapeNameMatch.TryBuildLinks).
//   NamesAreCurrent(mesh, names)  Whether a mesh's blendshape names (BlendshapeNames.Of) are unchanged.
