using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Riry.RiryTools.Editor
{
    /// <summary>A modal window that keeps the editor unusable until the failed load is dealt with.</summary>
    internal sealed class ScriptLoadGuardFailureWindow : EditorWindow
    {
        private Action pending;
        private Vector2 scroll;

        internal static void Open()
        {
            if (ScriptLoadGuard.Guarded().Count == 0 || HasOpenInstances<ScriptLoadGuardFailureWindow>()) return;
            ScriptLoadGuardFailureWindow window = CreateInstance<ScriptLoadGuardFailureWindow>();
            window.titleContent = new GUIContent("SCRIPT CAUSING FAILED LOAD");
            window.minSize = new Vector2(520f, 360f);
            window.ShowModalUtility();
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            HashSet<string> guarded = ScriptLoadGuard.Guarded();
            string path = string.Join(", ", guarded);
            List<ScriptLoadGuard.Failure> failures = guarded.Select(ScriptLoadGuard.FailureOf).Where(each => each != null).ToList();
            List<string> suspects = failures.SelectMany(each => each.Suspects).Distinct().ToList();
            List<string> errors = failures.SelectMany(each => each.Errors).Distinct().ToList();
            GUIStyle title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 16, wordWrap = true };
            title.normal.textColor = new Color(1f, 0.3f, 0.3f);
            EditorGUILayout.LabelField("SCRIPT CAUSING FAILED LOAD", title, GUILayout.Height(24f));
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (string each in guarded)
            {
                ScriptLoadGuard.Failure failure = ScriptLoadGuard.FailureOf(each);
                EditorGUILayout.LabelField(each + (failure != null
                    ? " has " + failure.Expected + " objects on disk, but only " + failure.Loaded + " loaded."
                    : " did not load correctly."), EditorStyles.wordWrappedLabel);
            }
            EditorGUILayout.HelpBox(suspects.Count > 0
                ? "Suspected script:\n" + string.Join("\n", suspects)
                : "The script could not be identified. Check the Console for errors logged while the file opened.",
                MessageType.Error);
            if (errors.Count > 0)
                EditorGUILayout.LabelField("Errors during the load:\n" + string.Join("\n", errors.Take(6)),
                    EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.HelpBox("Saving now would overwrite the good file with the broken result, so saving is blocked. " +
                "Remove or update the script (or its package), then reload.", MessageType.Warning);
            EditorGUILayout.EndScrollView();

            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            bool prefab = stage != null && guarded.Contains(stage.assetPath);
            // Read now: the stage is gone once Prefab Mode closes.
            string stagePath = stage != null ? stage.assetPath : null;
            List<string> scenes = guarded.Where(each => each.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)).ToList();
            if (GUILayout.Button(prefab ? "Close Prefab Mode" : "Reload From Disk", GUILayout.Height(26f)))
                Finish(() =>
                {
                    if (prefab)
                    {
                        // Blocked scenes behind the prefab stay blocked: the window comes back for them.
                        LeavePrefabMode();
                        ScriptLoadGuard.SetGuarded(stagePath, false);
                        RiryLog.Info(RiryLog.ScriptLoadGuard, "Closed Prefab Mode for " + stagePath + "; nothing broken was saved.");
                        return;
                    }
                    foreach (string guardedPath in guarded) ScriptLoadGuard.SetGuarded(guardedPath, false);
                    // Reopening runs the check again; a second failure blocks again, unless the script throws (then no check runs).
                    ReplaceScenes(scenes, true);
                    RiryLog.Info(RiryLog.ScriptLoadGuard, "Reloaded " + path + " from disk; nothing broken was saved.");
                });
            if (GUILayout.Button("Open Empty Scene"))
                Finish(() =>
                {
                    if (prefab) LeavePrefabMode();
                    foreach (string guardedPath in guarded) ScriptLoadGuard.SetGuarded(guardedPath, false);
                    // Only a prefab was blocked: the open scenes are fine, so their unsaved work is asked about.
                    if (scenes.Count == 0 && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    {
                        RiryLog.Info(RiryLog.ScriptLoadGuard, "Closed " + path + " without saving it; the open scenes were kept.");
                        return;
                    }
                    ReplaceScenes(scenes, false);
                    RiryLog.Info(RiryLog.ScriptLoadGuard, "Opened an empty scene in place of " + path + "; nothing broken was saved.");
                });
            if (GUILayout.Button("Quit Unity Without Saving"))
                Finish(() =>
                {
                    RiryLog.Info(RiryLog.ScriptLoadGuard, "Quitting Unity without saving " + path + ".");
                    EditorApplication.Exit(0);
                });
            if (GUILayout.Button("The File Loaded Correctly (Allow Saving)", EditorStyles.miniButton))
            {
                if (EditorUtility.DisplayDialog("Allow Saving",
                        "Only continue if the file really is complete. Saving a broken load overwrites the good file.",
                        "Allow Saving", "Cancel"))
                    Finish(() => { foreach (string guardedPath in guarded) ScriptLoadGuard.Override(guardedPath); });
                else RiryLog.Info(RiryLog.ScriptLoadGuard, "Allow Saving cancelled; saving " + path + " stays blocked.");
                RiryToolGUI.ExitAfterModal();
            }
        }

        // Without its changed mark, Unity neither saves the broken prefab (Auto Save) nor asks to. The block is lifted after.
        private static void LeavePrefabMode()
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null) stage.ClearDirtiness();
            StageUtility.GoToMainStage();
        }

        // Closes the blocked scenes without saving, then opens them again or one empty scene. Other loaded scenes stay open.
        private static void ReplaceScenes(List<string> blocked, bool reopen)
        {
            var others = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene each = SceneManager.GetSceneAt(i);
                if (each.isLoaded && !blocked.Contains(each.path, StringComparer.OrdinalIgnoreCase)) others.Add(each);
            }
            if (blocked.Count == 0 || others.Count == 0)
            {
                if (!reopen) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                for (int i = 0; reopen && i < blocked.Count; i++)
                    EditorSceneManager.OpenScene(blocked[i], i == 0 ? OpenSceneMode.Single : OpenSceneMode.Additive);
                return;
            }
            string active = SceneManager.GetActiveScene().path;
            foreach (string path in blocked)
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                if (scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
                if (!reopen) continue;
                Scene opened = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                if (path == active) SceneManager.SetActiveScene(opened);
            }
            // Unity allows one scene without a file at a time.
            if (!reopen && others.All(each => !string.IsNullOrEmpty(each.path)))
                SceneManager.SetActiveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive));
        }

        private void Finish(Action action)
        {
            pending = action;
            Close();
        }

        private void OnDestroy()
        {
            Action action = pending;
            // Closing the window any other way brings it back while the block stands.
            EditorApplication.delayCall += () =>
            {
                if (action != null) action();
                Open();
            };
        }
    }
}

// ============================================================================
// GLOSSARY: SCRIPT CAUSING FAILED LOAD window
// Script Load Guard (a Debug tool): the logic is in Editor/Debug/ScriptLoadGuard.cs.
// ============================================================================
//
// ScriptLoadGuardFailureWindow (this file)
//   Open()            Shows the modal window while any file is blocked.
//   OnGUI()           Title, each blocked file with its counts, suspected scripts, errors, and the four buttons.
//   LeavePrefabMode() Clears the stage's changed mark, then goes back to the scenes.
//   ReplaceScenes(blocked, reopen)  Reopens the blocked scenes, or opens an empty one instead; other loaded scenes stay open.
//   Finish(action)    Closes the window, then runs the chosen action.
//   OnDestroy()       Runs the action, then reopens the window if a block remains.
//   pending           Action   The button's action, run after the window closes.
//   scroll            Vector2  Scroll position.
//
