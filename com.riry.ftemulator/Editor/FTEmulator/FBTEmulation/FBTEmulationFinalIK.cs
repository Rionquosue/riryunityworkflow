using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Final IK's VRIK as FBT emulation's solver, reached by reflection (Final IK is a paid Asset Store package that may not
    /// be in the project). Only the real Final IK counts: VRLabs' Final IK Stub has VRIK's fields but no solver, so a VRIK
    /// without AutoDetectReferences is the stub. In Play Mode a disabled VRIK is added to the avatar, its references found
    /// and its solver started; each frame its targets (hidden objects, never saved) are moved and the solver is run once.
    /// Play Mode's changes are dropped when it ends; Dispose removes both sooner.
    /// </summary>
    internal sealed class FBTEmulationFinalIK : IFBTEmulationSolver
    {
        private const string VrikName = "RootMotion.FinalIK.VRIK";
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static bool searched;
        private static Type vrikType;

        private Component vrik;
        private object solver;
        private MethodInfo update;
        private GameObject holder;
        private readonly Dictionary<HumanBodyBones, Transform> targetObjects = new Dictionary<HumanBodyBones, Transform>();

        public string Name
        {
            get { return "Final IK (VRIK)"; }
        }

        /// <summary>Whether the real Final IK is installed.</summary>
        internal static bool Available
        {
            get { return VrikType != null; }
        }

        private static Type VrikType
        {
            get
            {
                if (searched) return vrikType;
                searched = true;
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type type = assembly.GetType(VrikName, false);
                    if (type == null || !typeof(Component).IsAssignableFrom(type)) continue;
                    if (type.GetMethod("AutoDetectReferences", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null) == null) continue;
                    vrikType = type;
                    break;
                }
                return vrikType;
            }
        }

        /// <summary>A VRIK on avatar (Play Mode only), or null with the problem.</summary>
        internal static FBTEmulationFinalIK Create(GameObject avatar, out string problem)
        {
            problem = null;
            Type type = VrikType;
            if (type == null)
            {
                problem = "Final IK is not installed.";
                return null;
            }
            var result = new FBTEmulationFinalIK();
            try
            {
                result.vrik = avatar.AddComponent(type);
                ((Behaviour)result.vrik).enabled = false;
                type.GetMethod("AutoDetectReferences", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null).Invoke(result.vrik, null);
                MethodInfo initiate = type.GetMethod("InitiateSolver", Instance, null, Type.EmptyTypes, null);
                if (initiate == null) throw new MissingMethodException(VrikName, "InitiateSolver");
                initiate.Invoke(result.vrik, null);
                result.solver = Field(result.vrik, "solver");
                result.update = result.solver.GetType().GetMethod("Update", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
                if (result.update == null) throw new MissingMethodException("IKSolverVR", "Update");
                result.holder = new GameObject("RiryTools FBT emulation targets") { hideFlags = HideFlags.HideAndDontSave };
                return result;
            }
            catch (Exception exception) when (exception is TargetInvocationException || exception is MissingMemberException ||
                                              exception is ArgumentException || exception is InvalidCastException || exception is NullReferenceException)
            {
                result.Dispose();
                problem = "Final IK's VRIK could not be set up: " + (exception.InnerException ?? exception).Message;
                return null;
            }
        }

        public void Solve(Dictionary<HumanBodyBones, Pose> targets)
        {
            if (vrik == null || solver == null) return;
            object spine = Field(solver, "spine");
            object leftArm = Field(solver, "leftArm"), rightArm = Field(solver, "rightArm");
            object leftLeg = Field(solver, "leftLeg"), rightLeg = Field(solver, "rightLeg");

            Transform head = Target(targets, HumanBodyBones.Head);
            Set(spine, "headTarget", head);
            Set(spine, "positionWeight", head != null ? 1f : 0f);
            Set(spine, "rotationWeight", head != null ? 1f : 0f);
            Transform pelvis = Target(targets, HumanBodyBones.Hips);
            Set(spine, "pelvisTarget", pelvis);
            Set(spine, "pelvisPositionWeight", pelvis != null ? 1f : 0f);
            Set(spine, "pelvisRotationWeight", pelvis != null ? 1f : 0f);
            Transform chest = Target(targets, HumanBodyBones.Chest) ?? Target(targets, HumanBodyBones.UpperChest);
            Set(spine, "chestGoal", chest);
            Set(spine, "chestGoalWeight", chest != null ? 1f : 0f);

            Part(leftArm, Target(targets, HumanBodyBones.LeftHand), Target(targets, HumanBodyBones.LeftLowerArm) ?? Target(targets, HumanBodyBones.LeftUpperArm));
            Part(rightArm, Target(targets, HumanBodyBones.RightHand), Target(targets, HumanBodyBones.RightLowerArm) ?? Target(targets, HumanBodyBones.RightUpperArm));
            Transform leftFoot = Target(targets, HumanBodyBones.LeftFoot), rightFoot = Target(targets, HumanBodyBones.RightFoot);
            Part(leftLeg, leftFoot, Target(targets, HumanBodyBones.LeftLowerLeg) ?? Target(targets, HumanBodyBones.LeftUpperLeg));
            Part(rightLeg, rightFoot, Target(targets, HumanBodyBones.RightLowerLeg) ?? Target(targets, HumanBodyBones.RightUpperLeg));
            // VRIK's own stepping only places feet that have no tracker.
            Set(Field(solver, "locomotion"), "weight", leftFoot != null && rightFoot != null ? 0f : 1f);

            update.Invoke(solver, null);
        }

        // The hidden target for bone moved to its pose, or null when the bone has none this frame.
        private Transform Target(Dictionary<HumanBodyBones, Pose> targets, HumanBodyBones bone)
        {
            if (!targets.TryGetValue(bone, out Pose pose)) return null;
            if (!targetObjects.TryGetValue(bone, out Transform target) || target == null)
            {
                target = new GameObject(bone.ToString()) { hideFlags = HideFlags.HideAndDontSave }.transform;
                target.SetParent(holder.transform, false);
                targetObjects[bone] = target;
            }
            target.SetPositionAndRotation(pose.position, pose.rotation);
            return target;
        }

        private static void Part(object part, Transform target, Transform bend)
        {
            Set(part, "target", target);
            Set(part, "positionWeight", target != null ? 1f : 0f);
            Set(part, "rotationWeight", target != null ? 1f : 0f);
            Set(part, "bendGoal", bend);
            Set(part, "bendGoalWeight", bend != null ? 1f : 0f);
        }

        private static object Field(object owner, string name)
        {
            FieldInfo field = owner.GetType().GetField(name, Instance);
            if (field == null) throw new MissingFieldException(owner.GetType().Name, name);
            return field.GetValue(owner);
        }

        private static void Set(object owner, string name, object value)
        {
            if (owner == null) return;
            FieldInfo field = owner.GetType().GetField(name, Instance);
            if (field != null) field.SetValue(owner, value);
        }

        public void Dispose()
        {
            if (vrik != null) Object.Destroy(vrik);
            if (holder != null) Object.DestroyImmediate(holder);
            vrik = null;
            solver = null;
            holder = null;
            targetObjects.Clear();
        }
    }
}

// ============================================================================
// GLOSSARY: FBT emulation Final IK
// ============================================================================
//
// FBTEmulationFinalIK (this file)  Final IK's VRIK by reflection.
//   Available                RootMotion.FinalIK.VRIK found with a public AutoDetectReferences() (the Final IK Stub has none).
//   Create(avatar, out problem)  Play Mode: a disabled VRIK added, AutoDetectReferences, InitiateSolver (non-public), its
//                            solver and IKSolverVR.Update kept; a hidden holder for the targets.
//   Solve(targets)           Hidden targets moved to the poses; spine headTarget (Head), pelvisTarget (Hips), chestGoal
//                            (Chest or UpperChest); arms and legs target (hand, foot) and bendGoal (lower, else upper bone);
//                            weights 1 for those set, 0 otherwise; locomotion weight 0 when both feet are bound; then the
//                            solver's Update once.
//   Dispose()                The VRIK destroyed, the targets' holder destroyed.
