using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The FTEmulator window (logic in com.riry.ftemulator/Editor/FTEmulator/): the avatar, backend and hardware choices, the
    /// mode tabs (Playback, OSC, Manual: each picks the input), the Start, Active listening, Freeze output and Stop
    /// controls. It shows the session's snapshot
    /// and sends commands to FTEmulator and its session; it opens no socket, reads no avatar and works out no value
    /// itself. Opening or closing it starts and stops nothing: a session a user started keeps running without it, and is
    /// shown again when the window is reopened. Settings can be changed in Edit Mode; Start needs Play Mode.
    /// Tools > RiryTools > FTEmulator, and the Main Menu's FTEmulator tab. The tables are in
    /// FTEmulatorDebugWindow.
    /// </summary>
    internal sealed class FTEmulatorWindow : EditorWindow, IRiryHostedTool
    {
        internal const string Title = "FTEmulator";
        // In FTEmulatorMode's order.
        private static readonly string[] ModeNames = { "Playback", "OSC", "Manual" };
        private static readonly string[] BehaviorNames = { "Strict hardware", "Documented module behavior" };
        // The sub-tabs: FTEmulator (everything below DrawSnapshots) and Snapshots.
        private static readonly string[] SubTabNames = { Title, FTEmulatorSnapshots.Title };

        // The Main Menu's copy (CreateHosted): never shown on its own.
        [SerializeField] private bool hosted;
        // The avatar picked by the user; FTEmulatorAvatarFinder keeps its name to find it again after VRCFury's build.
        [SerializeField] private GameObject avatarObject;
        [NonSerialized] private string checkReport;
        [NonSerialized] private bool checkPassed;
        [NonSerialized] private string driverText;
        [NonSerialized] private bool gestureManagerRunning;
        [SerializeField] private bool showEvidence;
        [SerializeField] private int subTab;
        [SerializeField] private bool showFbt;
        [SerializeField] private bool showGesture;
        [NonSerialized] private List<FTEmulatorSnapshots.Snapshot> snapshots;
        [NonSerialized] private string snapshotProblem;
        // The snapshot being renamed (its path) and the name typed so far.
        [NonSerialized] private string renaming;
        [NonSerialized] private string renameText = "";
        // The rename field's control name, so Return confirms only while it has keyboard focus.
        private const string RenameControl = "RiryTools.FTEmulator.Rename";
        // The narrowest the window goes with the Playback / OSC / Manual tabs on one row.
        private static readonly Vector2 MinSize = new Vector2(360f, 300f);
        [SerializeField] private Vector2 scroll;
        [NonSerialized] private string startProblem;
        [NonSerialized] private FTEmulatorSessionSnapshot snapshot;
        // The Main Menu while this window is hosted in its FTEmulator tab (IRiryHostedTool); null on its own.
        [NonSerialized] private EditorWindow surface;

        public EditorWindow Surface
        {
            set { surface = value; }
        }

        // Nothing is drawn outside IMGUI.
        public void NotDrawn()
        {
        }

        /// <summary>The Main Menu's copy (RiryToolsVRChatMenus sets RiryToolsMainMenu.CreateFTEmulator to this): never shown on its own.</summary>
        internal static EditorWindow CreateHosted()
        {
            var window = CreateInstance<FTEmulatorWindow>();
            window.hosted = true;
            return window;
        }

        internal static void Open()
        {
            // Never the Main Menu's copy: GetWindow could find that one and show it as a second window drawing the same tool.
            FTEmulatorWindow window = null;
            foreach (FTEmulatorWindow found in Resources.FindObjectsOfTypeAll<FTEmulatorWindow>())
            {
                if (found.hosted) continue;
                window = found;
                break;
            }
            if (window == null) window = CreateInstance<FTEmulatorWindow>();
            window.titleContent = new GUIContent(Title);
            window.minSize = MinSize;
            window.Show();
            window.Focus();
        }

        // Also for a window restored from a saved layout, which keeps the minSize it was saved with.
        private void OnEnable()
        {
            if (!hosted) minSize = MinSize;
        }

        // Ten times a second (the Main Menu passes it on to its hosted copy): a new snapshot, then a repaint.
        private void OnInspectorUpdate()
        {
            if (StopAllToolScripts.Active) return;
            FTEmulatorSession session = FTEmulator.Session;
            snapshot = session != null ? session.Snapshot() : FTEmulator.LastSnapshot;
            driverText = FTEmulator.DriverText();
            gestureManagerRunning = FTEmulator.GestureManagerRunning();
            // The picked avatar was replaced (VRCFury's build): show the one found again by name. Nothing picked, or the
            // pick is not in the scene: the avatar Gesture Manager works on, or the scene's only active one.
            if (avatarObject == null || !avatarObject.activeInHierarchy && EditorApplication.isPlaying)
            {
                GameObject resolved = FTEmulatorAvatarFinder.Resolve();
                if (resolved != null) avatarObject = resolved;
            }
            Repaint();
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            if (hosted)
            {
                Draw();
                return;
            }
            using (var view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                Draw();
            }
        }

        private void Draw()
        {
            subTab = RiryToolsMainMenu.TabStrip(surface != null ? surface : this, subTab, SubTabNames, hosted ? GUI.skin.verticalScrollbar.fixedWidth + 4f : 0f,
                RiryToolsMainMenu.SubTabs);
            FTEmulatorCatalog catalog = FTEmulator.Catalog;
            if (!catalog.Usable)
            {
                EditorGUILayout.HelpBox("FTEmulator's profile data could not be read.\n" + string.Join("\n", catalog.Problems.ToArray()), MessageType.Error);
                if (GUILayout.Button("Read profile data again", GUILayout.Height(24f))) FTEmulator.ReloadCatalog();
                return;
            }
            FTEmulatorSession session = FTEmulator.Session;
            if (snapshot == null) snapshot = session != null ? session.Snapshot() : FTEmulator.LastSnapshot;
            bool playing = EditorApplication.isPlaying;
            if (subTab == 1)
            {
                DrawSnapshots(session);
                return;
            }

            EditorGUILayout.Space(4f);
            string state = session != null && snapshot != null ? snapshot.StateText : snapshot != null && playing ? snapshot.StateText : "Stopped";
            EditorGUILayout.LabelField("State", state + (playing ? " · Play Mode" : " · Edit Mode"), EditorStyles.boldLabel);
            if (!playing) EditorGUILayout.HelpBox("Enter Play Mode to start tracking.", MessageType.Info);

            DrawAvatar(session, catalog, playing);
            EditorGUILayout.Space(6f);
            DrawHardware(session, catalog);
            EditorGUILayout.Space(4f);
            DrawModes(session);
            EditorGUILayout.Space(6f);
            DrawControls(session, playing);
        }

        // The mode tabs, below View allowed channels. The tab picks the input: Playback and OSC use VRCFT OSC (a recording
        // plays through the OSC receiver), Manual the Manual input.
        private void DrawModes(FTEmulatorSession session)
        {
            int mode = (int)FTEmulatorSettings.Mode;
            int picked = RiryToolsMainMenu.TabStrip(surface != null ? surface : this, mode, ModeNames, hosted ? GUI.skin.verticalScrollbar.fixedWidth + 4f : 0f,
                RiryToolsMainMenu.ToolTabs);
            if (picked != mode)
            {
                FTEmulatorMode value = (FTEmulatorMode)picked;
                FTEmulatorSettings.Mode = value;
                FTEmulatorInput input = value == FTEmulatorMode.Manual ? FTEmulatorInput.Manual : FTEmulatorInput.VrcftOsc;
                FTEmulatorSettings.Input = input;
                if (session != null)
                {
                    session.SetInput(input);
                    RiryLog.Info(RiryLog.FTEmulator, "Input switched to " + ModeNames[picked] + " while running");
                }
            }
            EditorGUILayout.Space(4f);
            switch (FTEmulatorSettings.Mode)
            {
                case FTEmulatorMode.Playback: DrawRecording(session); break;
                case FTEmulatorMode.Osc: DrawOsc(session); break;
                default: DrawManual(session); break;
            }
        }

        private void DrawAvatar(FTEmulatorSession session, FTEmulatorCatalog catalog, bool playing)
        {
            // Always editable, in Edit or Play Mode, with or without a session.
            if (avatarObject == null && FTEmulatorAvatarFinder.Chosen != null) avatarObject = FTEmulatorAvatarFinder.Chosen;
            GameObject pickedAvatar = (GameObject)EditorGUILayout.ObjectField(new GUIContent("Avatar",
                    "The avatar to drive. After VRCFury's build replaces it in Play Mode, it is found again by name."), avatarObject, typeof(GameObject), true);
            if (pickedAvatar != avatarObject)
            {
                avatarObject = pickedAvatar;
                FTEmulatorAvatarFinder.Choose(pickedAvatar);
            }
            if (avatarObject == null && FTEmulatorSettings.AvatarName.Length > 0)
                EditorGUILayout.LabelField(" ", "Looking for \"" + FTEmulatorSettings.AvatarName + "\"", EditorStyles.miniLabel);
            EditorGUILayout.LabelField(new GUIContent("Driver", "Found automatically in the scene."), new GUIContent(driverText ?? (driverText = FTEmulator.DriverText())));
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Driving", session != null && snapshot != null ? snapshot.Avatar : "None");
                using (new EditorGUI.DisabledScope(session == null))
                {
                    if (GUILayout.Button(new GUIContent("Rescan", "Read the avatar's parameters and face tracking settings again."), GUILayout.Width(70f)))
                        session.Rescan();
                }
            }

            // Backend: Auto, Native, then the catalog's avatar profiles.
            var ids = new List<string> { FTEmulatorTemplateResolver.Auto, FTEmulatorTemplateResolver.NativeChoice };
            var names = new List<string> { "Auto", "Native" };
            foreach (FTEmulatorAvatarProfile profile in catalog.Avatars)
            {
                if (profile.Kind == FTEmulatorAvatarProfile.Template && profile.Backend == FTEmulatorAvatarProfile.Native) continue;
                ids.Add(profile.Id);
                names.Add(profile.Name);
            }
            int chosen = Mathf.Max(0, ids.IndexOf(FTEmulatorSettings.Backend));
            int picked = EditorGUILayout.Popup(new GUIContent("Avatar backend", "Auto detects it. A choice made here does not skip the checks."), chosen, names.ToArray());
            if (picked != chosen)
            {
                FTEmulatorSettings.Backend = ids[picked];
                if (session != null) session.SetBackend(ids[picked]);
            }
            if (session == null || snapshot == null || snapshot.Resolution == null) return;
            EditorGUILayout.LabelField(" ", snapshot.Resolution.Summary);
            showEvidence = EditorGUILayout.Foldout(showEvidence, "Evidence", true);
            if (showEvidence)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    if (snapshot.Resolution.Evidence.Count == 0) EditorGUILayout.LabelField("None", EditorStyles.wordWrappedMiniLabel);
                    foreach (string line in snapshot.Resolution.Evidence) EditorGUILayout.LabelField(line, EditorStyles.wordWrappedMiniLabel);
                }
            }
            if (snapshot.Partial)
            {
                EditorGUILayout.HelpBox((snapshot.Resolution.Backend == null ? "Nothing is written" : "Partial preview") + "\n" +
                    string.Join("\n", snapshot.PartialReasons.ToArray()), MessageType.Warning);
            }
        }

        private void DrawHardware(FTEmulatorSession session, FTEmulatorCatalog catalog)
        {
            var labels = new string[catalog.Hardware.Count];
            int hardware = 0;
            for (int i = 0; i < catalog.Hardware.Count; i++)
            {
                // EditorGUILayout.Popup reads '/' as a submenu: shown as the division slash instead.
                labels[i] = catalog.Hardware[i].Label.Replace('/', '\u2215');
                if (catalog.Hardware[i].Id == FTEmulatorSettings.Hardware) hardware = i;
            }
            int pickedHardware = EditorGUILayout.Popup(new GUIContent("Hardware limits", "Which channels a device has. A capability list, not a model of its accuracy."), hardware, labels);
            int behavior = FTEmulatorSettings.Behavior == FTEmulatorBehavior.ModuleBehavior ? 1 : 0;
            int pickedBehavior = EditorGUILayout.Popup(new GUIContent("Behavior", "Strict: only what the sensors measure. Documented module behavior: also what the device's VRCFT module derives."),
                behavior, BehaviorNames);
            if (pickedHardware != hardware || pickedBehavior != behavior)
            {
                FTEmulatorBehavior value = pickedBehavior == 1 ? FTEmulatorBehavior.ModuleBehavior : FTEmulatorBehavior.Strict;
                FTEmulatorSettings.Hardware = catalog.Hardware[pickedHardware].Id;
                FTEmulatorSettings.Behavior = value;
                if (session != null) session.SetHardware(catalog.Hardware[pickedHardware].Id, value);
            }
            if (GUILayout.Button("View allowed channels", GUILayout.Height(22f))) EditorApplication.delayCall += () => FTEmulatorDebugWindow.Open(FTEmulatorDebugWindow.HardwareTab);
        }

        private void DrawControls(FTEmulatorSession session, bool playing)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!playing || session != null || !FTEmulatorAvatarFinder.HasChoice))
                {
                    if (GUILayout.Button("Start", GUILayout.Height(26f)))
                    {
                        FTEmulator.StartChosen(out startProblem);
                        snapshot = null;
                    }
                }
                using (new EditorGUI.DisabledScope(session == null))
                {
                    if (GUILayout.Button("Stop", GUILayout.Height(26f)))
                    {
                        FTEmulator.Stop("Stop pressed");
                        snapshot = null;
                    }
                }
            }
            if (!string.IsNullOrEmpty(startProblem) && session == null) EditorGUILayout.HelpBox(startProblem, MessageType.Warning);
            if (playing && FTEmulatorSettings.Autoplay && !string.IsNullOrEmpty(FTEmulator.AutoplayProblem))
                EditorGUILayout.HelpBox("Autoplay: " + FTEmulator.AutoplayProblem, MessageType.Info);
            using (new EditorGUI.DisabledScope(session == null))
            {
                using (new EditorGUI.DisabledScope(FTEmulatorSettings.Input != FTEmulatorInput.VrcftOsc))
                {
                    bool listening = session != null && session.Listening;
                    bool wanted = EditorGUILayout.ToggleLeft(new GUIContent("Active listening", "Off closes the receiver and keeps the last values."), listening);
                    if (session != null && wanted != listening) session.SetListening(wanted);
                }
                bool frozen = session != null && session.Frozen;
                bool freeze = EditorGUILayout.ToggleLeft(new GUIContent("Freeze output", "Keeps the values written to the avatar while input goes on being shown."), frozen);
                if (session != null && freeze != frozen) session.SetFrozen(freeze);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Open debug window", GUILayout.Height(22f))) EditorApplication.delayCall += () => FTEmulatorDebugWindow.Open(-1);
                using (new EditorGUI.DisabledScope(session == null))
                {
                    if (GUILayout.Button(new GUIContent("Reset overrides", "Every row back to Live. Values held by Freeze output or Active listening off stay."), GUILayout.Height(22f))) session.ResetOverrides();
                }
            }
        }

        private void DrawOsc(FTEmulatorSession session)
        {
            EditorGUILayout.LabelField("OSC connection", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Bind address", "127.0.0.1");
            int port = EditorGUILayout.DelayedIntField(new GUIContent("Receive port", "The port VRCFaceTracking sends to (its OSC out port)."), FTEmulatorSettings.Port);
            if (port != FTEmulatorSettings.Port) FTEmulatorSettings.Port = port;
            bool discovery = EditorGUILayout.ToggleLeft(new GUIContent("Discovery", "The OSCQuery service VRCFaceTracking finds the avatar through."), FTEmulatorSettings.Discovery);
            if (discovery != FTEmulatorSettings.Discovery) FTEmulatorSettings.Discovery = discovery;
            if (session != null && snapshot != null)
            {
                if (!string.IsNullOrEmpty(snapshot.SourceProblem)) EditorGUILayout.HelpBox(snapshot.SourceProblem, MessageType.Error);
                EditorGUILayout.LabelField("Advertised identity", string.IsNullOrEmpty(snapshot.ServiceName) ? "Not advertised"
                    : snapshot.ServiceName + (snapshot.Discoverable ? "" : " (no network interface)"));
                EditorGUILayout.LabelField("Tracking app", snapshot.Peers.Count > 0 ? string.Join(", ", snapshot.Peers.ToArray()) : "Waiting");
                EditorGUILayout.LabelField("Last payload", snapshot.LastPayload ?? "None");
                EditorGUILayout.LabelField("Traffic", "Received " + snapshot.PacketsPerSecond + "/s · Rejected " + snapshot.Rejected +
                    (snapshot.SampleAge >= 0 ? " · Last sample " + (snapshot.SampleAge * 1000.0).ToString("0", CultureInfo.InvariantCulture) + " ms" : ""));
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(session == null))
                {
                    if (GUILayout.Button(new GUIContent("Restart connection", "Close and open the receiver with the port and discovery set above."), GUILayout.Height(22f)))
                        session.RestartConnection(FTEmulatorSettings.Port, FTEmulatorSettings.Discovery);
                }
                using (new EditorGUI.DisabledScope(session == null && string.IsNullOrEmpty(FTEmulator.LastDiagnostics)))
                {
                    if (GUILayout.Button("Copy diagnostics", GUILayout.Height(22f))) EditorGUIUtility.systemCopyBuffer = FTEmulatorDebugWindow.DiagnosticsText();
                }
            }
        }

        // The Playback tab: a companion recording (.mkv or .ftrec.jsonl) anywhere on this PC, played through the
        // receiver. Recording itself is the companion's job.
        private void DrawRecording(FTEmulatorSession session)
        {
            EditorGUILayout.LabelField("Recording playback", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                string path = EditorGUILayout.DelayedTextField(new GUIContent("Recording", "A recording made by the companion: .mkv or .ftrec.jsonl, anywhere on this PC."),
                    FTEmulatorSettings.RecordingPath);
                if (path != FTEmulatorSettings.RecordingPath) SetRecordingPath(path);
                if (GUILayout.Button("Browse…", GUILayout.Width(70f)))
                {
                    string folder = string.IsNullOrEmpty(FTEmulatorSettings.RecordingPath) ? "" : System.IO.Path.GetDirectoryName(FTEmulatorSettings.RecordingPath);
                    string chosen = EditorUtility.OpenFilePanelWithFilters("Recording", folder, new[] { "Recordings", "mkv,jsonl", "All files", "*" });
                    if (!string.IsNullOrEmpty(chosen)) SetRecordingPath(chosen);
                    GUIUtility.ExitGUI();
                }
            }
            AnimationClip clip = FTEmulator.Animation;
            var pickedClip = (AnimationClip)EditorGUILayout.ObjectField(new GUIContent("Animation",
                "Plays with the recording, looping on its own length: put on the avatar each frame after Gesture Manager's animation. Needs a recording."),
                clip, typeof(AnimationClip), false);
            if (pickedClip != clip) FTEmulator.Animation = pickedClip;
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(FTEmulatorSettings.RecordingPath)))
                {
                    if (GUILayout.Button(new GUIContent("Check validity", "Reads the whole recording and decodes every packet, without playing it."), GUILayout.Height(22f)))
                        checkPassed = FTEmulatorRecording.Check(FTEmulatorSettings.RecordingPath, out checkReport);
                }
            }
            if (!string.IsNullOrEmpty(checkReport)) EditorGUILayout.HelpBox(checkReport, checkPassed ? MessageType.Info : MessageType.Error);
            if (FTEmulatorRecording.Loaded) EditorGUILayout.LabelField(FTEmulatorRecording.Playing ? "Playing" : "Loaded", FTEmulatorRecording.Status);
            DrawPlaybackControls(session, false);
            if (session == null) EditorGUILayout.LabelField("Start FTEmulator in Play Mode to play.", EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.Space(6f);
            showGesture = EditorGUILayout.Foldout(showGesture, FTEmulatorGesturePlayback.Title, true, EditorStyles.foldoutHeader);
            if (showGesture)
            {
                using (new EditorGUI.IndentLevelScope()) DrawGesturePlayback();
            }
            showFbt = EditorGUILayout.Foldout(showFbt, FBTEmulation.Title, true, EditorStyles.foldoutHeader);
            if (showFbt)
            {
                using (new EditorGUI.IndentLevelScope()) FBTEmulationPanel.Draw();
            }
        }

        // The recording's Gesture/Expression parameters, split from face tracking in Unity and written onto the avatar.
        private static void DrawGesturePlayback()
        {
            bool enabled = EditorGUILayout.ToggleLeft(new GUIContent("Play gesture track",
                "On: the recording's parameters that are not face tracking (gestures, toggles, the avatar's own, VRChat's) are written to the avatar under their Remap target names."),
                FTEmulatorGesturePlayback.Enabled);
            if (enabled != FTEmulatorGesturePlayback.Enabled) FTEmulatorGesturePlayback.Enabled = enabled;
            EditorGUILayout.LabelField(FTEmulatorRecording.Loaded
                ? FTEmulatorGesturePlayback.Rows.Count + " gesture parameter(s) in the recording."
                : "No recording loaded: VRChat's default parameters, for Manual values.", EditorStyles.wordWrappedMiniLabel);
            if (GUILayout.Button(new GUIContent("Gesture parameters", "Each parameter's Remap target, On / Pause / Manual / Off and value, in the debug window."), GUILayout.Height(22f)))
                EditorApplication.delayCall += () => FTEmulatorDebugWindow.Open(FTEmulatorDebugWindow.GestureTab);
        }

        // Play/Pause, Stop, Loop, Autoplay and Speed: the Playback tab's and the Snapshots tab's.
        // optionsNeedRecording: the Snapshots tab, where Loop, Autoplay and Speed only apply to a loaded recording.
        private void DrawPlaybackControls(FTEmulatorSession session, bool optionsNeedRecording)
        {
            // Play/Pause and Stop only in Play Mode with Gesture Manager running an avatar; Loop, Autoplay and Speed always
            // on the Playback tab, and on the Snapshots tab only while a recording is loaded.
            bool ready = EditorApplication.isPlaying && gestureManagerRunning;
            bool options = !optionsNeedRecording || FTEmulatorRecording.Loaded;
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!ready || session == null || string.IsNullOrWhiteSpace(FTEmulatorSettings.RecordingPath)))
                {
                    if (!FTEmulatorRecording.Playing)
                    {
                        if (GUILayout.Button("Play", GUILayout.Height(22f))) PlayRecording();
                    }
                    else if (GUILayout.Button("Pause", GUILayout.Height(22f))) FTEmulatorRecording.Pause();
                }
                using (new EditorGUI.DisabledScope(!ready || !FTEmulatorRecording.Loaded))
                {
                    if (GUILayout.Button(new GUIContent("Stop", "Stops and rewinds."), GUILayout.Height(22f))) FTEmulatorRecording.Stop();
                }
                using (new EditorGUI.DisabledScope(!options))
                {
                    bool loop = GUILayout.Toggle(FTEmulatorSettings.Loop, new GUIContent("Loop", "On: playback starts again from the beginning when the recording ends."),
                        "Button", GUILayout.Height(22f));
                    if (loop != FTEmulatorSettings.Loop) FTEmulatorSettings.Loop = loop;
                    bool autoplay = EditorGUILayout.ToggleLeft(new GUIContent("Autoplay", "On: entering Play Mode starts FTEmulator on the avatar and plays the recording."),
                        FTEmulatorSettings.Autoplay, GUILayout.Width(80f));
                    if (autoplay != FTEmulatorSettings.Autoplay) FTEmulatorSettings.Autoplay = autoplay;
                }
            }
            if (FTEmulatorSettings.Autoplay) EditorGUILayout.LabelField("Plays from the start each time Play Mode starts.", EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(!options))
            {
                EditorGUILayout.LabelField("Speed", GUILayout.Width(EditorGUIUtility.labelWidth - 4f));
                foreach (float rate in FTEmulatorRecording.Speeds)
                {
                    bool on = Mathf.Approximately(FTEmulatorRecording.Speed, rate);
                    if (GUILayout.Toggle(on, rate.ToString("0.##", CultureInfo.InvariantCulture) + "×", "Button") && !on) FTEmulatorRecording.Speed = rate;
                }
            }
        }

        // The Snapshots tab: the scrub slider and playback options, New Snapshot and Clear, then each snapshot.
        private void DrawSnapshots(FTEmulatorSession session)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUI.DisabledScope(!FTEmulatorRecording.Loaded))
            {
                float length = (float)FTEmulatorRecording.Length;
                EditorGUI.BeginChangeCheck();
                float at = EditorGUILayout.Slider(new GUIContent("Scrub", "Moves the recording's playhead; the values due by then are played."),
                    (float)FTEmulatorRecording.Playhead, 0f, Mathf.Max(length, 0.01f));
                if (EditorGUI.EndChangeCheck()) FTEmulatorRecording.Seek(at);
            }
            EditorGUILayout.LabelField(FTEmulatorRecording.Loaded ? FTEmulatorRecording.Status : "No recording loaded: choose one in the FTEmulator tab's Playback.",
                EditorStyles.wordWrappedMiniLabel);
            DrawPlaybackControls(session, true);

            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(session == null))
                {
                    if (GUILayout.Button(new GUIContent("New Snapshot", "Keeps the face tracking values FTEmulator drives now, for any project."), GUILayout.Height(24f)))
                    {
                        if (FTEmulatorSnapshots.Capture(FTEmulatorSnapshots.NextName(), out snapshotProblem)) snapshots = null;
                    }
                }
                // Nothing to clear without a session (no applied values) and without a loaded recording (no playback).
                using (new EditorGUI.DisabledScope(session == null && !FTEmulatorRecording.Loaded))
                {
                    if (GUILayout.Button(new GUIContent("Clear", "Stops the snapshot and playback; the avatar goes back to its default values."), GUILayout.Height(24f)))
                    {
                        FTEmulatorSnapshots.Clear();
                        snapshotProblem = null;
                    }
                }
            }
            if (session == null) EditorGUILayout.LabelField("Start FTEmulator in Play Mode to take or apply a snapshot.", EditorStyles.wordWrappedMiniLabel);
            if (!string.IsNullOrEmpty(snapshotProblem)) EditorGUILayout.HelpBox(snapshotProblem, MessageType.Warning);

            EditorGUILayout.Space(6f);
            if (snapshots == null) snapshots = FTEmulatorSnapshots.List();
            if (snapshots.Count == 0) EditorGUILayout.LabelField("No snapshots yet.", EditorStyles.miniLabel);
            foreach (FTEmulatorSnapshots.Snapshot item in snapshots)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (renaming == item.Path)
                    {
                        // Read before the field draws: the TextField uses the Return key event.
                        bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
                            && GUI.GetNameOfFocusedControl() == RenameControl;
                        GUI.SetNextControlName(RenameControl);
                        renameText = EditorGUILayout.TextField(renameText);
                        if (GUILayout.Button("OK", GUILayout.Width(60f)) || enter)
                        {
                            if (FTEmulatorSnapshots.Rename(item, renameText, out snapshotProblem)) renaming = null;
                            snapshots = null;
                            GUIUtility.ExitGUI();
                        }
                        if (GUILayout.Button("Cancel", GUILayout.Width(60f))) renaming = null;
                        continue;
                    }
                    // MinWidth: a long name is cut off instead of widening the window past its edge.
                    GUILayout.Label(new GUIContent(item.Name, item.Path), EditorStyles.label, GUILayout.MinWidth(40f), GUILayout.ExpandWidth(true));
                    using (new EditorGUI.DisabledScope(session == null))
                    {
                        if (GUILayout.Button("Apply", GUILayout.Width(60f))) FTEmulatorSnapshots.Apply(item, out snapshotProblem);
                    }
                    if (GUILayout.Button("Rename", GUILayout.Width(60f)))
                    {
                        renaming = item.Path;
                        renameText = item.Name;
                        EditorGUI.FocusTextInControl(RenameControl);
                    }
                    if (GUILayout.Button("Delete", GUILayout.Width(60f)))
                    {
                        if (EditorUtility.DisplayDialog("Delete snapshot", "Delete '" + item.Name + "'? This can't be undone.", "Delete", "Cancel"))
                        {
                            FTEmulatorSnapshots.Delete(item, out snapshotProblem);
                            snapshots = null;
                        }
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        private void SetRecordingPath(string path)
        {
            FTEmulatorSettings.RecordingPath = path.Trim().Trim('"');
            checkReport = null;
        }

        // Loads (only when changed) and plays from the playhead.
        private void PlayRecording()
        {
            if (!FTEmulatorRecording.TryPlay(FTEmulatorSettings.RecordingPath, false, out string problem))
            {
                checkPassed = false;
                checkReport = problem;
            }
        }

        private void DrawManual(FTEmulatorSession session)
        {
            EditorGUILayout.LabelField("Manual input", EditorStyles.boldLabel);
            bool write = EditorGUILayout.ToggleLeft(new GUIContent("Write manual values to the avatar", "Off: typed values are shown but not written."), FTEmulatorSettings.ManualOutput);
            if (write != FTEmulatorSettings.ManualOutput)
            {
                FTEmulatorSettings.ManualOutput = write;
                if (session != null) session.Options.ManualOutput = write;
            }
            EditorGUILayout.LabelField("Type values in the debug window's Hardware controls tab.", EditorStyles.wordWrappedMiniLabel);
        }
    }
}

// ============================================================================
// GLOSSARY: FTEmulator window
// ============================================================================
//
// FTEmulatorWindow (this file)
//   CreateHosted()           The Main Menu's copy (hosted): drawn in the Main Menu's FTEmulator tab, never shown.
//   Open()                   Tools > RiryTools > FTEmulator: the window of its own (never the hosted copy), in a scroll view.
//   OnInspectorUpdate()      Ten times a second: FTEmulatorSession.Snapshot (or FTEmulator.LastSnapshot); with no avatar
//                            shown (or, in Play Mode, an inactive one) FTEmulatorAvatarFinder.Resolve; then Repaint.
//   Draw()                   The sub-tabs FTEmulator and Snapshots (DrawSnapshots, nothing else drawn); then State; Avatar (a GameObject field, always editable; FTEmulatorAvatarFinder.Choose keeps its
//                            name and path to find it again after VRCFury's build); Driver (FTEmulator.DriverText, found
//                            automatically); Driving and Rescan; Avatar backend with its summary, Evidence and Partial
//                            preview reasons; Input; Hardware limits; Behavior; View allowed channels; Start
//                            (FTEmulator.StartChosen) and Stop; the Autoplay problem; Active listening; Freeze output; Open
//                            debug window; Reset overrides; then the OSC connection and Recording playback, or the Manual
//                            input's toggle.
//   DrawRecording            Recording (path + Browse…, any folder; .mkv or .ftrec.jsonl), Animation, Check validity
//                            (FTEmulatorRecording.Check, result shown), DrawPlaybackControls; then the foldouts Gesture
//                            playback (DrawGesturePlayback: Play gesture track, FTEmulatorGesturePlayback.Enabled; the count;
//                            Gesture parameters opens the debug window's GestureTab) and FBT emulation (FBTEmulationPanel.Draw). No recording is made in Unity.
//   DrawPlaybackControls     Play/Pause, Stop (rewind), Loop, Autoplay and Speed 0.25–2×: the Playback tab's and Snapshots'
//                            (there Loop, Autoplay and Speed are greyed out while no recording is loaded).
//   DrawSnapshots            Scrub (FTEmulatorRecording.Seek) and DrawPlaybackControls; New Snapshot
//                            (FTEmulatorSnapshots.Capture under NextName) and Clear (FTEmulatorSnapshots.Clear; greyed
//                            out with no session and no recording loaded); then each snapshot with Apply, Rename (the
//                            name edited in place, OK or Return) and Delete (asks first).
//   Every choice is stored in FTEmulatorSettings and sent to the running session; the window keeps only the
//   avatar field, the Check validity result, the Evidence, FBT emulation and Gesture playback foldouts, the snapshot list
//   and the rename in progress, and its scroll position.
