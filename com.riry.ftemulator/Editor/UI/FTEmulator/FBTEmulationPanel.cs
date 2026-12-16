using System;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The FBT emulation foldout of FTEmulator's Playback tab (logic in com.riry.ftemulator/Editor/FTEmulator/FBTEmulation/): reads the body
    /// track of FTEmulator's Recording, shows the solver, sets each device's bone, binds at the T pose and starts or stops
    /// posing the avatar. FBTEmulationSceneView draws the devices.
    /// </summary>
    internal static class FBTEmulationPanel
    {
        private static string[] boneNames;
        private static string problem;

        // Popup entries: "Assigned by Bind" (Unassigned), "Not bound" (NotBound), then every human bone.
        private static string[] BoneNames
        {
            get
            {
                if (boneNames != null) return boneNames;
                int count = (int)HumanBodyBones.LastBone;
                boneNames = new string[count + 2];
                boneNames[0] = "Assigned by Bind";
                boneNames[1] = "Not bound";
                for (int i = 0; i < count; i++) boneNames[i + 2] = ObjectNames.NicifyVariableName(((HumanBodyBones)i).ToString());
                return boneNames;
            }
        }

        // A label and its value; the value wraps onto more lines in a narrow window instead of being cut off.
        private static void WrappedField(string label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(label, EditorStyles.label, GUILayout.Width(EditorGUIUtility.labelWidth - 2f));
                GUILayout.Label(value, EditorStyles.wordWrappedLabel);
            }
        }

        internal static void Draw()
        {
            GameObject avatar = FTEmulatorAvatarFinder.HasChoice ? FTEmulatorAvatarFinder.Find() : null;
            FBTEmulationTrack track = FBTEmulation.Track;

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Body track", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("The full-body track the companion's Recorder attaches to the .mkv in Recording above.",
                EditorStyles.wordWrappedMiniLabel);
            string path = FTEmulatorSettings.RecordingPath;
            WrappedField("Recording", path.Length > 0 ? System.IO.Path.GetFileName(path) : "None: choose it in Recording above");
            using (new EditorGUI.DisabledScope(path.Length == 0))
            {
                if (GUILayout.Button("Read body track", GUILayout.Height(24f)))
                {
                    problem = null;
                    FBTEmulation.LoadTrack(path);
                    track = FBTEmulation.Track;
                }
            }
            if (FBTEmulation.TrackProblem != null) EditorGUILayout.HelpBox(FBTEmulation.TrackProblem, MessageType.Warning);
            else if (track != null)
                EditorGUILayout.LabelField(track.Devices.Count + " device(s) · " + track.Length.ToString("0.0", CultureInfo.InvariantCulture) + " s",
                    EditorStyles.miniLabel);

            EditorGUILayout.Space(6f);
            WrappedField("Avatar", avatar != null ? avatar.name : "None: pick it in the FTEmulator tab");
            WrappedField("Solver", FBTEmulation.SolverName);
            if (track == null || avatar == null) return;

            FBTEmulationBinding binding = FBTEmulationBinding.For(avatar);
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Binding", EditorStyles.boldLabel);
            for (int i = 0; i < track.Devices.Count; i++)
            {
                FBTEmulationTrack.Device device = track.Devices[i];
                FBTEmulationBinding.Entry entry = binding.EntryFor(device);
                int bone = entry != null ? entry.Bone : FBTEmulationBinding.Unassigned;
                int shown = bone == FBTEmulationBinding.Unassigned ? 0 : bone == FBTEmulationBinding.NotBound ? 1 : bone + 2;
                int picked = EditorGUILayout.Popup(new GUIContent(device.Label, "The bone this device drives."), shown, BoneNames);
                if (picked == shown) continue;
                int value = picked == 0 ? FBTEmulationBinding.Unassigned : picked == 1 ? FBTEmulationBinding.NotBound : picked - 2;
                problem = null;
                if (!binding.SetBone(track, i, value, avatar, out string error)) problem = error;
            }
            string time = FBTEmulation.Time.ToString("0.00", CultureInfo.InvariantCulture);
            EditorGUILayout.LabelField(binding.Bound ? "Bound at " + binding.BindTime.ToString("0.00", CultureInfo.InvariantCulture) + " s" : "Not bound yet",
                EditorStyles.miniLabel);
            if (GUILayout.Button(new GUIContent("Bind (T pose at " + time + " s)",
                    "Pause the recording where you stand in a T pose, then bind: the avatar's T pose sets each device's offset to its bone."),
                    GUILayout.Height(24f)))
            {
                problem = binding.Bind(track, FBTEmulation.Time, avatar, true, out string error) ? null : error;
            }

            EditorGUILayout.Space(6f);
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying && !FBTEmulation.Running))
            {
                if (FBTEmulation.Running)
                {
                    if (GUILayout.Button("Stop FBT emulation", GUILayout.Height(28f))) FBTEmulation.Stop();
                }
                else if (GUILayout.Button("Start FBT emulation", GUILayout.Height(28f)))
                {
                    problem = FBTEmulation.Start(avatar, out string error) ? null : error;
                }
            }
            if (!EditorApplication.isPlaying) EditorGUILayout.HelpBox("Enter Play Mode to start FBT emulation.", MessageType.Info);
            if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Warning);
        }
    }
}

// ============================================================================
// GLOSSARY: FBT emulation panel
// ============================================================================
//
// FBTEmulationPanel (this file)  The FBT emulation foldout in FTEmulator's Playback tab (FTEmulatorWindow.DrawRecording).
//   Draw()                   Body track: Recording (FTEmulatorSettings.RecordingPath, set in Recording above), Read body
//                            track (FBTEmulation.LoadTrack), the devices and length or the problem. Avatar (FTEmulator's)
//                            and Solver. Binding: one bone popup per device ("Assigned by Bind", "Not bound", every human
//                            bone; FBTEmulationBinding.SetBone), Bound at, Bind (T pose at the playhead). Start / Stop FBT
//                            emulation (Play Mode). The last problem.
//   BoneNames                The popup's entries.
