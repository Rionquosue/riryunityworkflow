using System;
using System.Collections.Generic;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>One Constraint Train set up: the real chain, its start positions and physics chains, the timing and the avatar root.</summary>
    internal sealed class ConstraintTrainPlan
    {
        // The real chain, start to end; its last bone is where the train stops, not constrained (Moving is the rest).
        public readonly List<Transform> Real = new List<Transform>();

        public List<Transform> Moving
        {
            get { return Real.GetRange(0, Math.Max(0, Real.Count - 1)); }
        }
        // Source 0 of each bone: where the train starts from (empty with no start position).
        public readonly List<Transform> Starts = new List<Transform>();
        public readonly List<List<Transform>> Chains = new List<List<Transform>>();
        public ConstraintTrainPlanner.Settings Settings;
        public Transform Root;
    }
}

// ============================================================================
// GLOSSARY: ConstraintTrainPlan
//   Real / Moving            The real chain / it without the end bone (the bones that get constraints).
//   Starts / Chains          Start position per bone (none with Start position None) / the physics chains' bones.
//   Settings / Root          The timing (ConstraintTrainPlanner.Settings) / the avatar root animation paths start from.
// ============================================================================
