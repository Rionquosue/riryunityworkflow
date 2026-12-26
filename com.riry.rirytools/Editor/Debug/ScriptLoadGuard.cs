using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Detects a scene or prefab that loaded with far fewer objects than its file
    /// holds (for example a package script that makes a scene load empty), names the
    /// script that logged errors during the load, blocks saving it so the good file
    /// is not overwritten, and holds the editor in a modal window until it is resolved.
    /// The window is in Editor/UI/Debug/ScriptLoadGuardFailureWindow.cs. Like Stop Auto Game, it
    /// can be turned off: its menu toggle is in Editor/UI/RiryToolsMenuBar.cs and the Main Menu's
    /// Debug Tools tab has the same toggle.
    /// </summary>
    internal static class ScriptLoadGuard
    {
        private const string EnabledPref = "RiryTools.ScriptLoadGuard.Enabled";
        private const string GuardedKey = "RiryTools.ScriptLoadGuard.Guarded";
        private const double CaptureSeconds = 5.0;
        // A prefab's opening has no start event: an error logged longer than this before it opened may be unrelated.
        private const double PrefabLoadSeconds = 1.0;
        private const int RecentLimit = 50;
        // The guard's own Console lines are no errors of a load.
        private static readonly string OwnPrefix = RiryLog.Format(RiryLog.ScriptLoadGuard, "");

        internal sealed class Failure
        {
            public string Path;
            public int Expected;
            public int Loaded;
            public readonly List<string> Suspects = new List<string>();
            public readonly List<string> Errors = new List<string>();
        }

        private struct LoggedError
        {
            public double Time;
            public string Message;
            public string StackTrace;
        }

        // A stack frame's file: "(at path:line)", or "in path:line" in an exception's own trace.
        private static readonly Regex FramePath = new Regex(@"(?:\(at | in )(?<path>[^()]+?):\d+\)?\s*$", RegexOptions.CultureInvariant);
        // Generic arguments: "[System.Int32]", "`1", "<T>" after a name (not a lambda's "<Method>").
        private static readonly Regex Generic = new Regex(@"\[[^\[\]]*\]|`\d+(?:<[^<>]*>)?", RegexOptions.CultureInvariant);
        private static readonly Regex TypeName = new Regex(@"^[\w.+/]+$", RegexOptions.CultureInvariant);
        private static readonly string[] EngineNamespaces = { "UnityEngine.", "UnityEditor.", "Unity.", "System.", "Mono.", "Riry.RiryTools." };
        private static readonly List<LoggedError> recent = new List<LoggedError>();
        private static double openingStarted;

        // The failed loads by path, until the next script reload.
        private static readonly Dictionary<string, Failure> failures = new Dictionary<string, Failure>(StringComparer.OrdinalIgnoreCase);

        /// <summary>What is known about a blocked file's failed load; null after a script reload.</summary>
        internal static Failure FailureOf(string path)
        {
            return failures.TryGetValue(path, out Failure failure) ? failure : null;
        }

        /// <summary>On by default; per user, shared by every project (EditorPrefs).</summary>
        internal static bool Enabled
        {
            get { return EditorPrefs.GetBool(EnabledPref, true); }
            set
            {
                EditorPrefs.SetBool(EnabledPref, value);
                // Turned off: nothing stays blocked.
                if (!value) SessionState.EraseString(GuardedKey);
                RefreshHook();
            }
        }

        [InitializeOnLoadMethod]
        private static void RefreshHook()
        {
            if (StopAllToolScripts.Active) return;
            Application.logMessageReceived -= LogReceived;
            EditorSceneManager.sceneOpening -= SceneOpening;
            EditorSceneManager.sceneOpened -= SceneOpened;
            PrefabStage.prefabStageOpened -= PrefabOpened;
            EditorSceneManager.sceneClosed -= SceneClosed;
            PrefabStage.prefabStageClosing -= PrefabClosing;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            if (!Enabled) return;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            Application.logMessageReceived += LogReceived;
            EditorSceneManager.sceneOpening += SceneOpening;
            EditorSceneManager.sceneOpened += SceneOpened;
            PrefabStage.prefabStageOpened += PrefabOpened;
            // A closed file is no longer in memory. Unity's own question to save a prefab comes while it closes, after this.
            EditorSceneManager.sceneClosed += SceneClosed;
            PrefabStage.prefabStageClosing += PrefabClosing;
            // A script reload keeps the block: the scene is still the broken one in memory.
            if (Guarded().Count > 0) EditorApplication.delayCall += ScriptLoadGuardFailureWindow.Open;
        }

        // Without domain reload, Play Mode drops the log event.
        private static void PlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode) RefreshHook();
        }

        private static void LogReceived(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning || message.StartsWith(OwnPrefix, StringComparison.Ordinal)) return;
            recent.Add(new LoggedError { Time = EditorApplication.timeSinceStartup, Message = message, StackTrace = stackTrace });
            if (recent.Count > RecentLimit) recent.RemoveAt(0);
        }

        private static void SceneOpening(string path, OpenSceneMode mode) { openingStarted = EditorApplication.timeSinceStartup; }

        private static void SceneOpened(Scene scene, OpenSceneMode mode)
        {
            double since = openingStarted;
            EditorApplication.delayCall += () => CheckScene(scene.path, since);
        }

        private static void PrefabOpened(PrefabStage stage)
        {
            double opened = EditorApplication.timeSinceStartup;
            EditorApplication.delayCall += () => CheckPrefab(stage, opened);
        }

        private static void SceneClosed(Scene scene) { SetGuarded(scene.path, false); }

        private static void PrefabClosing(PrefabStage stage) { SetGuarded(stage.assetPath, false); }

        internal static bool IsGuarded(string path)
        {
            return Guarded().Contains(path);
        }

        internal static HashSet<string> Guarded()
        {
            return new HashSet<string>(SessionState.GetString(GuardedKey, "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries),
                StringComparer.OrdinalIgnoreCase);
        }

        internal static void SetGuarded(string path, bool guarded)
        {
            HashSet<string> paths = Guarded();
            if (guarded) paths.Add(path);
            else paths.Remove(path);
            SessionState.SetString(GuardedKey, string.Join("\n", paths));
        }

        /// <summary>Allow Saving: lifts the block for this load only; opening the file again checks it again.</summary>
        internal static void Override(string path)
        {
            SetGuarded(path, false);
            // On record: a broken load may now be saved over the good file.
            RiryLog.Warn(RiryLog.ScriptLoadGuard, "Saving " + path + " was allowed by the user although it did not load correctly; " +
                "a save now replaces the file on disk.", AssetDatabase.LoadMainAssetAtPath(path));
        }

        private static void CheckScene(string path, double since)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            if (string.IsNullOrEmpty(path) || !scene.IsValid() || !scene.isLoaded) return;
            int loaded = 0;
            foreach (GameObject root in scene.GetRootGameObjects()) loaded += root.GetComponentsInChildren<Transform>(true).Length;
            Evaluate(path, loaded, since, since);
        }

        private static void CheckPrefab(PrefabStage stage, double opened)
        {
            if (stage == null || string.IsNullOrEmpty(stage.assetPath)) return;
            Evaluate(stage.assetPath,
                stage.prefabContentsRoot == null ? 0 : stage.prefabContentsRoot.GetComponentsInChildren<Transform>(true).Length,
                opened - CaptureSeconds, opened - PrefabLoadSeconds);
        }

        // Errors from since on are listed; those before loading are marked as older.
        private static void Evaluate(string path, int loaded, double since, double loading)
        {
            int expected = CountSerializedObjects(Path.Combine(RiryToolsPaths.ProjectRoot, path));
            if (!LoadFailed(expected, loaded))
            {
                SetGuarded(path, false);
                return;
            }
            var failure = new Failure { Path = path, Expected = expected, Loaded = loaded };
            foreach (LoggedError error in recent)
            {
                if (error.Time < since) continue;
                string older = error.Time < loading ? " (logged before it opened, may be unrelated)" : "";
                failure.Errors.Add(error.Message.Split('\n')[0] + older);
                foreach (string found in Suspects(error.StackTrace))
                {
                    string suspect = found + older;
                    if (!failure.Suspects.Contains(suspect)) failure.Suspects.Add(suspect);
                }
            }
            failures[path] = failure;
            SetGuarded(path, true);
            RiryLog.Error(RiryLog.ScriptLoadGuard, "SCRIPT CAUSING FAILED LOAD: " + path + " has " + expected + " objects on disk but loaded " + loaded +
                ". Saving it is blocked." + (failure.Suspects.Count > 0 ? " Suspected: " + string.Join(", ", failure.Suspects) : ""),
                AssetDatabase.LoadMainAssetAtPath(path));
            ScriptLoadGuardFailureWindow.Open();
        }

        /// <summary>A load failed when the file has objects and none, or fewer than half, loaded.</summary>
        internal static bool LoadFailed(int expected, int loaded)
        {
            return expected > 0 && (loaded == 0 || loaded * 2 < expected);
        }

        /// <summary>
        /// GameObjects the file owns (prefab-owned "stripped" ones excluded), plus one
        /// for each prefab instance. -1 for a binary or unreadable file.
        /// </summary>
        internal static int CountSerializedObjects(string fullPath)
        {
            if (!File.Exists(fullPath) || !GuidToolRegenerate.LooksLikeText(fullPath, new byte[4096])) return -1;
            int count = 0;
            foreach (string line in File.ReadLines(fullPath))
            {
                if ((line.StartsWith("--- !u!1 &", StringComparison.Ordinal) && !line.EndsWith(" stripped", StringComparison.Ordinal)) ||
                    line.StartsWith("--- !u!1001 &", StringComparison.Ordinal))
                    count++;
            }
            return count;
        }

        /// <summary>The first frame of a stack trace outside Unity, .NET and this package: "Type (path)".</summary>
        internal static List<string> Suspects(string stackTrace)
        {
            var suspects = new List<string>();
            foreach (string line in (stackTrace ?? "").Split('\n'))
            {
                string type = FrameType(line);
                if (type == null || Array.Exists(EngineNamespaces, prefix => type.StartsWith(prefix, StringComparison.Ordinal))) continue;
                Match path = FramePath.Match(line);
                suspects.Add(type + (path.Success ? " (" + path.Groups["path"].Value.TrimStart('.', '/') + ")" : ""));
                break;
            }
            return suspects;
        }

        // The type of a frame like "Name.Space.Type:Method (args)" or "at Name.Space.Type.Method (args)", without generic
        // arguments; a lambda's or iterator's is the type it is written in. Null when the line is no frame.
        private static string FrameType(string line)
        {
            string head = line.Trim();
            if (head.StartsWith("at ", StringComparison.Ordinal)) head = head.Substring(3);
            int arguments = head.IndexOf('(');
            if (arguments <= 0) return null;
            head = head.Substring(0, arguments).Trim();
            for (string before = null; before != head;)
            {
                before = head;
                head = Generic.Replace(head, "");
            }
            // Compiler-made parts start with "<": "Type+<>c:<Method>b__0", "Type.<Method>b__0", "Type/<Method>d__1:MoveNext".
            int made = head.IndexOf('<');
            if (made > 0 && "+/.:".IndexOf(head[made - 1]) >= 0) head = head.Substring(0, made - 1);
            else
            {
                int split = head.IndexOf(':');
                if (split < 0) split = head.LastIndexOf('.');
                if (split <= 0) return null;
                head = head.Substring(0, split);
            }
            // A constructor's name starts with a dot of its own: "Type..ctor".
            head = head.TrimEnd('.', ':');
            return TypeName.IsMatch(head) ? head : null;
        }
    }
}

// ============================================================================
// GLOSSARY: Script Load Guard
// The window is Editor/UI/Debug/ScriptLoadGuardFailureWindow.cs; saves are blocked by ScriptLoadGuardSaveBlocker.cs.
// ============================================================================
//
// ScriptLoadGuard (this file)
//   FailureOf(path) / failures  Failure of each blocked file: Path, Expected and Loaded object counts, Suspects, Errors.
//   Guarded()         Paths whose saving is blocked (kept through script reloads, until the file is closed or Unity is).
//   Enabled / RefreshHook()  The EditorPrefs switch; subscribes the load and log events, or takes them off;
//                     again on EnteredEditMode (PlayModeChanged), since Play Mode without domain reload drops the log event.
//   CheckScene / CheckPrefab / Evaluate  Count what loaded one editor update after opening, compare with the file, block and report.
//   recent            The last RecentLimit logged errors, without the guard's own (OwnPrefix).
//   IsGuarded(path) / SetGuarded(path, guarded) / Override(path)
//   LoadFailed(expected, loaded)  None, or fewer than half, of the objects loaded.
//   CountSerializedObjects(path)  GameObjects and prefab instances in a scene or prefab file.
//   Suspects(stackTrace)          First stack frame outside Unity, .NET and this package: its type (FrameType) and file (FramePath).
//   FrameType(line)               A frame's type without generic arguments (Generic); for a lambda, the type it is written in.
//   CaptureSeconds / PrefabLoadSeconds  For a prefab, errors from 5 s before it opened are listed; those older than 1 s are marked.
