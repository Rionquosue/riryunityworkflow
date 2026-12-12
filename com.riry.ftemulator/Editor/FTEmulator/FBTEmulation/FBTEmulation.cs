using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// FBT emulation: the full-body track of FTEmulator's recording played onto the avatar alongside it. The track follows
    /// the recording's playhead (FTEmulatorRecording.PlayheadAt), each device's pose interpolated linearly between its
    /// recorded poses; the avatar's binding maps each bound device to its bone's target, and the solver (Final IK's VRIK
    /// when installed, else RiryTools' own) poses the avatar toward them each frame after FTEmulator's own step, so after
    /// the animation it plays. Play Mode only; its changes to the avatar end with Play Mode.
    /// </summary>
    [InitializeOnLoad]
    internal static class FBTEmulation
    {
        internal const string Title = "FBT emulation";

        private struct StepMarker
        {
        }

        private static IFBTEmulationSolver solver;
        private static GameObject runningAvatar;
        private static FBTEmulationBinding runningBinding;
        private static bool stepInstalled;
        private static readonly Dictionary<HumanBodyBones, Pose> Targets = new Dictionary<HumanBodyBones, Pose>();

        static FBTEmulation()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.ExitingPlayMode) Stop();
            };
        }

        /// <summary>The track read last, or null.</summary>
        internal static FBTEmulationTrack Track { get; private set; }

        /// <summary>Why the track could not be read, or null.</summary>
        internal static string TrackProblem { get; private set; }

        internal static bool Running
        {
            get { return solver != null; }
        }

        internal static string SolverName
        {
            get { return solver != null ? solver.Name : FBTEmulationFinalIK.Available ? "Final IK (VRIK)" : "RiryTools solver (Final IK is not installed)"; }
        }

        /// <summary>Reads the track of the recording at path (FTEmulator's Recording) unless it is already read and unchanged.</summary>
        internal static bool LoadTrack(string path)
        {
            try
            {
                string full = FTEmulatorRecordingReader.FullPath(path);
                if (Track != null && Track.Path == full && Track.Written == File.GetLastWriteTimeUtc(full)) return true;
                Track = FBTEmulationTrack.Read(full);
                TrackProblem = null;
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidDataException || exception is UnauthorizedAccessException ||
                                              exception is ArgumentException || exception is NotSupportedException)
            {
                Track = null;
                TrackProblem = exception.Message;
                return false;
            }
        }

        /// <summary>The recording time binding and playback use: the recording's playhead, or 0 with none loaded.</summary>
        internal static double Time
        {
            get { return FTEmulatorRecording.Loaded ? FTEmulatorRecording.PlayheadAt(FTEmulatorClock.Now) : 0; }
        }

        /// <summary>
        /// Starts posing avatar from the track. Needs Play Mode, a read track, a Humanoid avatar and a binding with at
        /// least one bound device. False with the problem.
        /// </summary>
        internal static bool Start(GameObject avatar, out string problem)
        {
            Stop();
            problem = null;
            if (!EditorApplication.isPlaying) problem = "Enter Play Mode first.";
            else if (Track == null) problem = "Read the body track first.";
            else if (avatar == null) problem = "Pick the avatar in the FTEmulator tab.";
            if (problem != null) return false;
            Animator animator = avatar.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                problem = "The avatar needs a Humanoid Animator.";
                return false;
            }
            FBTEmulationBinding binding = FBTEmulationBinding.For(avatar);
            bool any = false;
            foreach (FBTEmulationBinding.Entry entry in binding.Entries)
                any |= entry.HasOffset && entry.Bone >= 0 && entry.Bone < FBTEmulationBinding.NotBound;
            if (!binding.Bound || !any)
            {
                problem = "Bind the avatar first (T pose).";
                return false;
            }
            if (FBTEmulationFinalIK.Available)
            {
                solver = FBTEmulationFinalIK.Create(avatar, out problem);
                if (solver == null) return false;
            }
            else solver = new FBTEmulationSolver(animator);
            runningAvatar = avatar;
            runningBinding = binding;
            InstallStep();
            return true;
        }

        internal static void Stop()
        {
            RemoveStep();
            if (solver != null) solver.Dispose();
            solver = null;
            runningAvatar = null;
            runningBinding = null;
        }

        /// <summary>
        /// Device's pose in world space at the current time: through the avatar's binding when it is bound, else as recorded
        /// with the avatar root as the tracking origin. False when there is no pose then.
        /// </summary>
        internal static bool DevicePose(GameObject avatar, int device, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            if (Track == null || avatar == null || !Track.Sample(device, Time, out Vector3 tracked, out Quaternion turned)) return false;
            FBTEmulationBinding binding = FBTEmulationBinding.For(avatar);
            Transform root = avatar.transform;
            Vector3 local = binding.Bound ? binding.MapPosition(tracked) : tracked;
            Quaternion localRotation = binding.Bound ? binding.MapRotation(turned) : turned;
            position = root.TransformPoint(local);
            rotation = root.rotation * localRotation;
            return true;
        }

        // ---- The player loop step: after FTEmulator's late step (and the animation it samples) ----

        private static void InstallStep()
        {
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            if (Place(ref loop, true)) PlayerLoop.SetPlayerLoop(loop);
            stepInstalled = true;
        }

        private static void RemoveStep()
        {
            if (!stepInstalled) return;
            stepInstalled = false;
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            if (Place(ref loop, false)) PlayerLoop.SetPlayerLoop(loop);
        }

        // In PostLateUpdate, right after FTEmulator's late step when it is there, else first. False when nothing changed.
        private static bool Place(ref PlayerLoopSystem loop, bool add)
        {
            if (loop.subSystemList == null) return false;
            for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                if (loop.subSystemList[i].type != typeof(PostLateUpdate)) continue;
                var steps = new List<PlayerLoopSystem>(loop.subSystemList[i].subSystemList ?? new PlayerLoopSystem[0]);
                int removed = steps.RemoveAll(item => item.type == typeof(StepMarker));
                if (add)
                {
                    int at = steps.FindIndex(item => item.type != null && item.type.Name == "LateTickStep") + 1;
                    steps.Insert(at, new PlayerLoopSystem { type = typeof(StepMarker), updateDelegate = Step });
                }
                else if (removed == 0) return false;
                loop.subSystemList[i].subSystemList = steps.ToArray();
                return true;
            }
            return false;
        }

        private static void Step()
        {
            if (solver == null) return;
            try
            {
                if (runningAvatar == null || Track == null)
                {
                    Stop();
                    return;
                }
                double time = Time;
                Transform root = runningAvatar.transform;
                Targets.Clear();
                for (int i = 0; i < Track.Devices.Count; i++)
                {
                    FBTEmulationBinding.Entry entry = runningBinding.EntryFor(Track.Devices[i]);
                    if (entry == null || !entry.HasOffset || entry.Bone < 0 || entry.Bone >= FBTEmulationBinding.NotBound) continue;
                    if (!Track.Sample(i, time, out Vector3 tracked, out Quaternion turned)) continue;
                    Vector3 device = runningBinding.MapPosition(tracked);
                    Quaternion deviceRotation = runningBinding.MapRotation(turned);
                    Vector3 local = device + deviceRotation * entry.Position;
                    Quaternion localRotation = deviceRotation * entry.Rotation;
                    Targets[(HumanBodyBones)entry.Bone] = new Pose(root.TransformPoint(local), root.rotation * localRotation);
                }
                if (Targets.Count > 0) solver.Solve(Targets);
            }
            catch (Exception exception)
            {
                RiryLog.Exception(RiryLog.FTEmulator, "FBT emulation stopped after an error", exception);
                Stop();
            }
        }
    }
}

// ============================================================================
// GLOSSARY: FBT emulation
// ============================================================================
//
// FBTEmulation (this file)  Entry point: the track, start and stop, and the per-frame step.
//   Title                    "FBT emulation" (FTEmulator's sub-tab).
//   Track / TrackProblem     The track read by LoadTrack(path) (FTEmulator's Recording; skipped when unchanged), or why not.
//   Time                     FTEmulatorRecording.PlayheadAt(FTEmulatorClock.Now) with a recording loaded, else 0.
//   Start(avatar, out problem)  Play Mode, a track, a Humanoid avatar, a bound binding with an offset: the solver
//                            (FBTEmulationFinalIK when Final IK is installed, else FBTEmulationSolver), then the step.
//   Stop()                   Step removed, solver disposed. Also when Play Mode is exiting.
//   Running / SolverName     For the window.
//   DevicePose(avatar, device, out position, out rotation)  World pose at Time: mapped by the binding when bound, else as
//                            recorded from the avatar root. For the Scene view's octahedrons.
//   Step                     PostLateUpdate, after FTEmulator's LateTickStep: each bound device sampled at Time (linear
//                            between recorded poses), mapped, offset to its bone, then solver.Solve. Errors stop it.
