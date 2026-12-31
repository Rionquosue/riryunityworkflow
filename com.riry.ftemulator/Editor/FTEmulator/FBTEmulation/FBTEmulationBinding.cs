using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// FBT emulation's binding for one avatar: which bone each recorded device drives, and the offsets found at the T
    /// pose. Stored per avatar in this project's UserSettings (EditorUserSettings), apart from the recording and the
    /// animation FTEmulator plays with it. Kept in memory as a hidden object so every change is one Undo step.
    /// The tracking space is mapped onto the avatar root: local = Origin + Yaw * (tracked position * Scale).
    /// </summary>
    internal sealed class FBTEmulationBinding : ScriptableObject
    {
        internal const string KeyPrefix = "RiryTools.FTEmulator.FBTBinding.";
        // Entry.Bone when the user picked "Not bound"; -1 means not picked yet (Bind assigns one).
        internal const int NotBound = (int)HumanBodyBones.LastBone;
        internal const int Unassigned = -1;

        [Serializable]
        internal sealed class Entry
        {
            public string Serial = "";
            public string Class = "";
            public string Role = "";
            public int Bone = Unassigned;
            // The bone's pose relative to the device at the T pose, in avatar-root space.
            public Vector3 Position;
            public Quaternion Rotation = Quaternion.identity;
            public bool HasOffset;
        }

        [Serializable]
        private sealed class Stored
        {
            public float Scale = 1f;
            public float Yaw;
            public Vector3 Origin;
            public double BindTime = -1;
            public List<Entry> Entries = new List<Entry>();
        }

        [SerializeField] internal string AvatarKey = "";
        [SerializeField] internal float Scale = 1f;
        [SerializeField] internal float Yaw;
        [SerializeField] internal Vector3 Origin;
        // The recording time the T pose was bound at; -1 before the first Bind.
        [SerializeField] internal double BindTime = -1;
        [SerializeField] internal List<Entry> Entries = new List<Entry>();

        private static FBTEmulationBinding current;

        static FBTEmulationBinding()
        {
            // Undo and Redo change the hidden object; the stored copy follows.
            Undo.undoRedoPerformed += () =>
            {
                if (current != null && !StopAllToolScripts.Active) current.Save();
            };
        }

        internal bool Bound
        {
            get { return BindTime >= 0; }
        }

        /// <summary>The key part for avatar: its name without bracketed parts, "clone" or trailing digits.</summary>
        internal static string KeyOf(GameObject avatar)
        {
            return avatar == null ? "" : FTEmulatorAvatarFinder.Normalize(avatar.name);
        }

        /// <summary>The binding of avatar, read from UserSettings (empty when it has none yet); the same object while the avatar is the same.</summary>
        internal static FBTEmulationBinding For(GameObject avatar)
        {
            string key = KeyOf(avatar);
            if (current != null && current.AvatarKey == key) return current;
            if (current != null) DestroyImmediate(current);
            current = CreateInstance<FBTEmulationBinding>();
            current.hideFlags = HideFlags.HideAndDontSave;
            current.name = "FBT emulation binding";
            current.AvatarKey = key;
            string text = key.Length > 0 ? EditorUserSettings.GetConfigValue(KeyPrefix + key) : null;
            if (!string.IsNullOrEmpty(text))
            {
                try
                {
                    Stored stored = JsonUtility.FromJson<Stored>(text);
                    if (stored != null)
                    {
                        current.Scale = stored.Scale > 0f && !float.IsInfinity(stored.Scale) ? stored.Scale : 1f;
                        current.Yaw = stored.Yaw;
                        current.Origin = stored.Origin;
                        current.BindTime = stored.BindTime;
                        current.Entries = stored.Entries ?? new List<Entry>();
                    }
                }
                catch (ArgumentException)
                {
                    // A damaged stored binding reads as none; the next Bind replaces it.
                }
            }
            return current;
        }

        internal void Save()
        {
            if (AvatarKey.Length == 0) return;
            var stored = new Stored { Scale = Scale, Yaw = Yaw, Origin = Origin, BindTime = BindTime, Entries = Entries };
            EditorUserSettings.SetConfigValue(KeyPrefix + AvatarKey, JsonUtility.ToJson(stored));
        }

        internal Entry EntryFor(FBTEmulationTrack.Device device)
        {
            foreach (Entry entry in Entries)
                if (entry.Serial == device.Serial && entry.Class == device.Class) return entry;
            return null;
        }

        /// <summary>Tracking position to avatar-root space.</summary>
        internal Vector3 MapPosition(Vector3 tracked)
        {
            return Origin + Quaternion.Euler(0f, Yaw, 0f) * (tracked * Scale);
        }

        internal Quaternion MapRotation(Quaternion tracked)
        {
            return Quaternion.Euler(0f, Yaw, 0f) * tracked;
        }

        /// <summary>Sets device's bone (NotBound for none) as one Undo step, then binds again at the same T pose when the track allows.</summary>
        internal bool SetBone(FBTEmulationTrack track, int device, int bone, GameObject avatar, out string problem)
        {
            problem = null;
            FBTEmulationTrack.Device recorded = track.Devices[device];
            Undo.RecordObject(this, "Set FBT emulation bone");
            Entry entry = EntryFor(recorded);
            if (entry == null)
            {
                entry = new Entry { Serial = recorded.Serial, Class = recorded.Class, Role = recorded.Role };
                Entries.Add(entry);
            }
            entry.Bone = bone;
            entry.HasOffset = false;
            bool bound = !Bound || Bind(track, BindTime, avatar, false, out problem);
            Save();
            return bound;
        }

        /// <summary>
        /// Binds at the T pose: the recording at time (seconds) is taken to be the user standing in a T pose, and the
        /// avatar is put in its own T pose (its rig's skeleton) to work out the tracking space and each device's offset to
        /// its bone. Devices without a bone get one: the headset the Head, controllers their hand, trackers the nearest free
        /// body bone. One Undo step (undoable false when the caller already recorded it). False with the problem.
        /// </summary>
        internal bool Bind(FBTEmulationTrack track, double time, GameObject avatar, bool undoable, out string problem)
        {
            problem = null;
            Animator animator = avatar != null ? avatar.GetComponent<Animator>() : null;
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                problem = "The avatar needs a Humanoid Animator.";
                return false;
            }
            if (!FBTEmulationTPose.TryGet(animator, out Dictionary<HumanBodyBones, Pose> tpose, out problem)) return false;
            int head = -1;
            for (int i = 0; i < track.Devices.Count; i++)
                if (track.Devices[i].Class == "hmd") head = i;
            if (head < 0 || !track.Sample(head, time, out Vector3 headPosition, out Quaternion headRotation))
            {
                problem = "The track has no headset pose at " + time.ToString("0.00") + " s.";
                return false;
            }
            if (headPosition.y < 0.3f)
            {
                problem = "The headset is too low at " + time.ToString("0.00") + " s to be standing in a T pose.";
                return false;
            }
            Vector3 view = ViewPosition(avatar, tpose);
            if (undoable) Undo.RecordObject(this, "Bind FBT emulation");
            Scale = view.y / headPosition.y;
            Vector3 forward = headRotation * Vector3.forward;
            Yaw = -Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            Vector3 flat = Quaternion.Euler(0f, Yaw, 0f) * new Vector3(headPosition.x, 0f, headPosition.z) * Scale;
            Origin = new Vector3(view.x - flat.x, 0f, view.z - flat.z);
            BindTime = time;

            // Every device sampled at the T pose, in avatar-root space.
            var positions = new Vector3[track.Devices.Count];
            var rotations = new Quaternion[track.Devices.Count];
            var present = new bool[track.Devices.Count];
            for (int i = 0; i < track.Devices.Count; i++)
            {
                if (!track.Sample(i, time, out Vector3 p, out Quaternion r)) continue;
                positions[i] = MapPosition(p);
                rotations[i] = MapRotation(r);
                present[i] = true;
                if (EntryFor(track.Devices[i]) == null)
                    Entries.Add(new Entry { Serial = track.Devices[i].Serial, Class = track.Devices[i].Class, Role = track.Devices[i].Role });
            }
            Assign(track, positions, present, tpose);
            for (int i = 0; i < track.Devices.Count; i++)
            {
                Entry entry = EntryFor(track.Devices[i]);
                if (entry == null) continue;
                entry.HasOffset = false;
                if (!present[i] || entry.Bone < 0 || entry.Bone >= NotBound || !tpose.TryGetValue((HumanBodyBones)entry.Bone, out Pose bone)) continue;
                Quaternion inverse = Quaternion.Inverse(rotations[i]);
                entry.Position = inverse * (bone.position - positions[i]);
                entry.Rotation = inverse * bone.rotation;
                entry.HasOffset = true;
            }
            Save();
            return true;
        }

        // Bones for devices not given one yet: the headset the Head, controllers their hand by role, then each tracker
        // the nearest free bone of the body (closest pair first).
        private void Assign(FBTEmulationTrack track, Vector3[] positions, bool[] present, Dictionary<HumanBodyBones, Pose> tpose)
        {
            var taken = new HashSet<int>();
            foreach (Entry entry in Entries)
                if (entry.Bone >= 0 && entry.Bone < NotBound) taken.Add(entry.Bone);
            var open = new List<int>();
            for (int i = 0; i < track.Devices.Count; i++)
            {
                Entry entry = EntryFor(track.Devices[i]);
                if (entry == null || entry.Bone != Unassigned || !present[i]) continue;
                int wanted = entry.Class == "hmd" ? (int)HumanBodyBones.Head
                    : entry.Class == "controller" && entry.Role == "left" ? (int)HumanBodyBones.LeftHand
                    : entry.Class == "controller" && entry.Role == "right" ? (int)HumanBodyBones.RightHand
                    : -1;
                if (wanted >= 0 && !taken.Contains(wanted))
                {
                    entry.Bone = wanted;
                    taken.Add(wanted);
                }
                else open.Add(i);
            }
            while (open.Count > 0)
            {
                int bestDevice = -1, bestBone = -1;
                float best = float.MaxValue;
                foreach (int i in open)
                {
                    foreach (HumanBodyBones bone in TrackerBones)
                    {
                        if (taken.Contains((int)bone) || !tpose.TryGetValue(bone, out Pose pose)) continue;
                        float distance = (pose.position - positions[i]).sqrMagnitude;
                        if (distance >= best) continue;
                        best = distance;
                        bestDevice = i;
                        bestBone = (int)bone;
                    }
                }
                if (bestDevice < 0) break;
                EntryFor(track.Devices[bestDevice]).Bone = bestBone;
                taken.Add(bestBone);
                open.Remove(bestDevice);
            }
        }

        // The bones a tracker is given automatically.
        internal static readonly HumanBodyBones[] TrackerBones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.Head,
        };

        // The avatar's view position (VRC Avatar Descriptor) in avatar-root space; without a descriptor, the T pose's Head.
        private static Vector3 ViewPosition(GameObject avatar, Dictionary<HumanBodyBones, Pose> tpose)
        {
            var descriptor = avatar.GetComponent<VRCAvatarDescriptor>();
            if (descriptor != null && descriptor.ViewPosition.y > 0.01f) return descriptor.ViewPosition;
            return tpose.TryGetValue(HumanBodyBones.Head, out Pose head) ? head.position : new Vector3(0f, 1.6f, 0f);
        }
    }
}

// ============================================================================
// GLOSSARY: FBT emulation binding
// ============================================================================
//
// FBTEmulationBinding (this file)  One avatar's binding: hidden ScriptableObject (HideAndDontSave), each change one Undo
//                            step; Undo/Redo save it again.
//   KeyPrefix                "RiryTools.FTEmulator.FBTBinding." + KeyOf(avatar), in EditorUserSettings (UserSettings/),
//                            a JSON object: Scale, Yaw, Origin, BindTime, Entries.
//   KeyOf(avatar)            FTEmulatorAvatarFinder.Normalize of its name, so Play Mode's copies share it.
//   For(avatar)              The binding for avatar (one at a time in memory); empty when none is stored.
//   Entry                    Serial, Class, Role, Bone (HumanBodyBones; Unassigned -1, NotBound = LastBone), Position and
//                            Rotation (the bone relative to the device at the T pose, avatar-root space), HasOffset.
//   Scale / Yaw / Origin     Tracking to avatar root: Origin + Euler(0, Yaw, 0) * (position * Scale). Scale = view height /
//                            headset height; Yaw turns the headset's facing to the root's forward; Origin puts the headset
//                            over the view position.
//   BindTime / Bound         The recording time of the T pose; -1 before the first Bind.
//   Bind(track, time, avatar, undoable, out problem)  T pose from FBTEmulationTPose; Assign for devices with no bone; offsets
//                            for every device with a bone and a pose at time. Saved.
//   SetBone(track, device, bone, avatar, out problem)  One Undo step; binds again at BindTime when bound before.
//   Assign                   Headset Head, controllers LeftHand/RightHand by role, trackers the nearest free TrackerBones
//                            bone (closest pair first).
//   MapPosition / MapRotation  Tracking to avatar-root space.
