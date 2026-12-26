using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Pipeline Manager Detach and Re-attach: every VRChat Pipeline Manager in the open scenes has its avatar ID (blueprintId)
    /// saved to UserSettings/RiryTools/PipelineManager/&lt;scene GUID&gt;.json and then cleared, so a scene, once saved,
    /// can be shared without them (prefab assets keep theirs). Re-attach checks each saved ID with VRChat (it exists and belongs to the logged-in account) and puts the
    /// valid ones back; the rest are reported for the user to fix by hand. The SDK is reached by type name, so this works
    /// without a compile-time reference. The prompts are UI/Debug/PipelineManagerAttachPrompts.cs.
    /// </summary>
    internal static class PipelineManagerAttach
    {
        internal const string DetachTitle = "Pipeline Manager Detach";
        internal const string ReattachTitle = "Pipeline Manager Re-attach";
        private const string PipelineManagerType = "VRC.Core.PipelineManager";
        private const string IdField = "blueprintId";
        private const string ApiType = "VRC.SDKBase.Editor.Api.VRCApi";
        private const string UserType = "VRC.Core.APIUser";

        [Serializable]
        internal sealed class SavedEntry
        {
            // The Pipeline Manager's GameObject as a GlobalObjectId string, its hierarchy path (for messages) and the ID.
            public string Object = "";
            public string Path = "";
            public string BlueprintId = "";
        }

        [Serializable]
        private sealed class SavedScene
        {
            public List<SavedEntry> Entries = new List<SavedEntry>();
        }

        /// <summary>A saved entry and what Re-attach found for it: null Problem means it can be put back (or already is).</summary>
        internal sealed class Check
        {
            internal string ScenePath;
            internal SavedEntry Entry;
            internal Component Manager;
            // Shown in the dialog only: it can hold an avatar ID.
            internal string Detail;
            internal string Problem;
            // Its Pipeline Manager already has this same ID (re-attached before): nothing to do, not a problem.
            internal bool AlreadyAttached;
            // An earlier ID of an object whose newer one is valid: it stays saved and isn't used.
            internal bool Superseded;
            // VRChat gave no answer about it, so the ID may well be right.
            internal bool Unreachable;
        }

        /// <summary>Whether the VRChat SDK's Pipeline Manager type is in the project.</summary>
        internal static bool SdkPresent
        {
            get { return RiryToolsTypes.Named(PipelineManagerType) != null; }
        }

        private static string FileFor(Scene scene)
        {
            return RiryToolsPaths.SceneSettings("PipelineManager", scene.path);
        }

        private static List<Component> Managers(Scene scene)
        {
            var found = new List<Component>();
            Type type = RiryToolsTypes.Named(PipelineManagerType);
            if (type == null || !scene.isLoaded) return found;
            foreach (GameObject root in scene.GetRootGameObjects())
                found.AddRange(root.GetComponentsInChildren(type, true));
            return found;
        }

        /// <summary>False when this SDK's Pipeline Manager has no blueprintId field, so its IDs can't be read or set.</summary>
        internal static bool HasIdField()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                foreach (Component manager in Managers(SceneManager.GetSceneAt(i)))
                    return new SerializedObject(manager).FindProperty(IdField) != null;
            }
            return true;
        }

        private static string IdOf(Component manager)
        {
            SerializedProperty id = new SerializedObject(manager).FindProperty(IdField);
            return id != null ? id.stringValue ?? "" : "";
        }

        private static void SetId(Component manager, string value, string undoName)
        {
            var serialized = new SerializedObject(manager);
            SerializedProperty id = serialized.FindProperty(IdField);
            if (id == null) return;
            Undo.RecordObject(manager, undoName);
            id.stringValue = value;
            serialized.ApplyModifiedProperties();
            PrefabUtility.RecordPrefabInstancePropertyModifications(manager);
            // An instance that had its prefab's ID gets it back from the prefab, without an override.
            var source = PrefabUtility.GetCorrespondingObjectFromSource(manager);
            if (value.Length > 0 && source != null && IdOf(source) == value)
            {
                SerializedProperty own = new SerializedObject(manager).FindProperty(IdField);
                if (own.prefabOverride) PrefabUtility.RevertPropertyOverride(own, InteractionMode.UserAction);
            }
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        }

        private static SavedScene Read(string file)
        {
            if (file == null || !File.Exists(file)) return new SavedScene();
            return JsonUtility.FromJson<SavedScene>(File.ReadAllText(file)) ?? new SavedScene();
        }

        private static void Write(string file, SavedScene saved)
        {
            if (saved.Entries.Count == 0)
            {
                if (File.Exists(file)) File.Delete(file);
                return;
            }
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            File.WriteAllText(file, JsonUtility.ToJson(saved, true));
        }

        /// <summary>A line for each scene in the Hierarchy that isn't loaded, and for a prefab open in Prefab Mode: neither is looked at.</summary>
        internal static List<string> LeftOut()
        {
            var lines = new List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) lines.Add(System.IO.Path.GetFileNameWithoutExtension(scene.path) + " isn't loaded, so it was left out.");
            }
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null) lines.Add("The prefab open in Prefab Mode, " + stage.prefabContentsRoot.name + ", was left out.");
            return lines;
        }

        /// <summary>The prefab files behind the open scenes' Pipeline Managers that hold an ID of their own: they keep it.</summary>
        internal static List<string> PrefabsWithIds()
        {
            var paths = new List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                foreach (Component manager in Managers(SceneManager.GetSceneAt(i)))
                {
                    for (Component source = PrefabUtility.GetCorrespondingObjectFromSource(manager); source != null;
                        source = PrefabUtility.GetCorrespondingObjectFromSource(source))
                    {
                        string path = AssetDatabase.GetAssetPath(source);
                        if (IdOf(source).Length > 0 && !paths.Contains(path)) paths.Add(path);
                    }
                }
            }
            return paths;
        }

        // Whether the last Detach cleared any ID, so there is something for Ctrl+Z to undo.
        internal static bool Changed { get; private set; }

        /// <summary>
        /// Saves every attached Pipeline Manager's ID in each open scene's file, then clears the IDs (one Undo step). An ID
        /// is cleared only after its file is written. All entries saved by an earlier Detach are kept, also an
        /// object's earlier ID and those whose object is gone. Returns one line per scene that has attached managers; unsaved scenes are left as they are
        /// (they have no GUID to save under).
        /// </summary>
        internal static List<string> Detach()
        {
            var lines = new List<string>();
            Changed = false;
            int group = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                List<Component> managers = Managers(scene);
                var attached = managers.FindAll(manager => IdOf(manager).Length > 0);
                if (attached.Count == 0) continue;
                string file = FileFor(scene);
                if (file == null)
                {
                    lines.Add((scene.name.Length > 0 ? scene.name : "Untitled") + ": not saved yet, so its " + attached.Count + " Pipeline Manager(s) were left attached. Save the scene first.");
                    continue;
                }
                try
                {
                    SavedScene saved = Read(file);
                    int both = 0;
                    foreach (Component manager in attached)
                    {
                        string id = SceneObjectId.Of(manager.gameObject);
                        string blueprint = IdOf(manager);
                        saved.Entries.RemoveAll(entry => entry.Object == id && entry.BlueprintId == blueprint);
                        if (saved.Entries.Exists(entry => entry.Object == id)) both++;
                        // The newest is last.
                        saved.Entries.Add(new SavedEntry { Object = id, Path = HierarchyPath.Of(manager.transform), BlueprintId = blueprint });
                    }
                    Write(file, saved);
                    // The undo step starts with the first change, so none is left when there is nothing to detach.
                    if (!Changed) group = StartUndo(DetachTitle);
                    foreach (Component manager in attached) SetId(manager, "", DetachTitle);
                    Changed = true;
                    lines.Add(scene.name + ": detached " + attached.Count + " Pipeline Manager(s); their IDs are saved in " +
                        file.Substring(RiryToolsPaths.ProjectRoot.Length).Replace('\\', '/').TrimStart('/') + "." +
                        (both > 0 ? " " + both + " had another ID saved before; both stay saved, and Re-attach uses the newest valid one." : ""));
                }
                catch (Exception exception)
                {
                    // Such as a damaged saved file: this scene's IDs stay, and the other scenes go on.
                    RiryLog.Exception(RiryLog.PipelineManager, "Could not detach " + scene.path, exception);
                    lines.Add(scene.name + ": not detached: " + exception.Message);
                }
            }
            if (Changed) Undo.CollapseUndoOperations(group);
            return lines;
        }

        /// <summary>
        /// The saved entries of every open scene, each checked: its object still has a detached Pipeline Manager, and VRChat
        /// says the avatar exists and belongs to the logged-in account. Null when nobody is logged in to the SDK. progress gets
        /// the number checked and the total, also while VRChat is waited for; when it returns false, the check ends with an
        /// OperationCanceledException.
        /// </summary>
        internal static async Task<List<Check>> CheckSaved(Func<int, int, bool> progress)
        {
            object user = CurrentUser();
            string userId = user != null ? Member(user, "id") as string : null;
            var checks = new List<Check>();
            if (string.IsNullOrEmpty(userId)) return null;
            bool cancelled = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                string file = FileFor(scene);
                if (file == null || !File.Exists(file)) continue;
                try
                {
                    // The newest first: an object's earlier ID is only used when the newer ones can't be.
                    foreach (SavedEntry entry in Enumerable.Reverse(Read(file).Entries)) checks.Add(new Check { ScenePath = scene.path, Entry = entry });
                }
                catch (Exception exception)
                {
                    RiryLog.Exception(RiryLog.PipelineManager, "Could not read the saved IDs of " + scene.path, exception);
                    checks.Add(new Check
                    {
                        ScenePath = scene.path, Entry = new SavedEntry { Path = scene.name }, Problem = "its saved IDs can't be read", Detail = exception.Message
                    });
                }
            }
            for (int i = 0; i < checks.Count; i++)
            {
                Check check = checks[i];
                SavedEntry entry = check.Entry;
                if (check.Problem != null) continue;
                if (!progress(i, checks.Count)) throw new OperationCanceledException();
                GameObject owner = SceneObjectId.Find<GameObject>(entry.Object);
                Type type = RiryToolsTypes.Named(PipelineManagerType);
                check.Manager = owner != null && type != null ? owner.GetComponent(type) : null;
                if (check.Manager == null)
                {
                    // Unpacking an object or making it into a prefab gives it another id: the one at the saved path, if there is only one.
                    List<Component> there = Managers(SceneManager.GetSceneByPath(check.ScenePath))
                        .FindAll(manager => HierarchyPath.Of(manager.transform) == entry.Path);
                    if (there.Count == 1) check.Manager = there[0];
                }
                if (check.Manager == null)
                {
                    check.Problem = "its object is no longer in the scene";
                    continue;
                }
                if (checks.Take(i).Any(newer => newer.Manager == check.Manager && newer.Problem == null))
                {
                    check.Superseded = true;
                    continue;
                }
                if (IdOf(check.Manager) == entry.BlueprintId)
                {
                    check.AlreadyAttached = true;
                    continue;
                }
                if (IdOf(check.Manager).Length > 0)
                {
                    check.Problem = "it already has another ID";
                    check.Detail = IdOf(check.Manager);
                    continue;
                }
                // A world's Pipeline Manager holds a world ID.
                bool world = entry.BlueprintId.StartsWith("wrld_", StringComparison.Ordinal);
                string kind = world ? "world" : "avatar";
                MethodInfo lookup = RiryToolsTypes.Named(ApiType)?.GetMethod(world ? "GetWorld" : "GetAvatar", BindingFlags.Public | BindingFlags.Static);
                if (lookup == null)
                {
                    check.Problem = "the VRChat SDK's " + kind + " lookup was not found";
                    continue;
                }
                try
                {
                    // GetAvatar and GetWorld(id, forceRefresh, cancellationToken): the ID, a fresh lookup, the rest left at their defaults.
                    ParameterInfo[] parameters = lookup.GetParameters();
                    var arguments = new object[parameters.Length];
                    for (int p = 0; p < parameters.Length; p++)
                        arguments[p] = p == 0 ? entry.BlueprintId : parameters[p].ParameterType == typeof(bool) ? (object)true : Type.Missing;
                    var task = (Task)lookup.Invoke(null, BindingFlags.OptionalParamBinding, null, arguments, null);
                    while (!task.IsCompleted)
                    {
                        await Task.Delay(100);
                        cancelled = !progress(i, checks.Count);
                        if (cancelled) throw new OperationCanceledException();
                    }
                    await task;
                    object found = task.GetType().GetProperty("Result")?.GetValue(task);
                    string author = found != null ? Member(found, "AuthorId") as string : null;
                    if (found == null) check.Problem = "VRChat did not find this " + kind;
                    else if (author != userId) check.Problem = "the " + kind + " belongs to another account";
                }
                catch (Exception exception) when (!cancelled)
                {
                    Exception inner = exception is TargetInvocationException && exception.InnerException != null ? exception.InnerException : exception;
                    // Only VRChat's 404 means that it is gone; no connection, too many requests or an expired login don't.
                    check.Unreachable = !(Member(inner, "StatusCode") is System.Net.HttpStatusCode status && status == System.Net.HttpStatusCode.NotFound);
                    check.Problem = check.Unreachable ? "it couldn't be checked, try again" : "VRChat did not find this " + kind;
                    check.Detail = inner.Message;
                }
            }
            return checks;
        }

        /// <summary>
        /// Puts the valid checks' IDs back (one Undo step). The saved files keep every entry, so a Ctrl+Z after Re-attach
        /// loses nothing; a later Detach adds to them. Returns how many were re-attached.
        /// </summary>
        internal static int Reattach(List<Check> checks)
        {
            if (!checks.Exists(CanAttach)) return 0;
            int group = StartUndo(ReattachTitle);
            int done = 0;
            foreach (Check check in checks)
            {
                if (!CanAttach(check)) continue;
                SetId(check.Manager, check.Entry.BlueprintId, ReattachTitle);
                done++;
            }
            Undo.CollapseUndoOperations(group);
            return done;
        }

        private static bool CanAttach(Check check)
        {
            return check.Problem == null && !check.AlreadyAttached && !check.Superseded && check.Manager != null;
        }

        private static int StartUndo(string name)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(name);
            return Undo.GetCurrentGroup();
        }

        /// <summary>The scenes that have saved IDs: their paths, or the GUID of one that is no longer in the project.</summary>
        internal static List<string> ScenesWithIds()
        {
            string folder = System.IO.Path.Combine(RiryToolsPaths.ProjectRoot, "UserSettings", "RiryTools", "PipelineManager");
            var scenes = new List<string>();
            if (!Directory.Exists(folder)) return scenes;
            foreach (string file in Directory.GetFiles(folder, "*.json"))
            {
                string guid = System.IO.Path.GetFileNameWithoutExtension(file);
                string path = AssetDatabase.GUIDToAssetPath(guid);
                scenes.Add(path.Length > 0 ? path : "a scene that is gone (" + guid + ")");
            }
            return scenes;
        }

        /// <summary>Deletes the open scenes' saved IDs from disk; returns how many there were. Can't be undone.</summary>
        internal static int Forget()
        {
            int count = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                string file = FileFor(SceneManager.GetSceneAt(i));
                if (file == null || !File.Exists(file)) continue;
                count += Read(file).Entries.Count;
                File.Delete(file);
            }
            return count;
        }

        // The VRChat SDK's logged-in user (VRC.Core.APIUser.CurrentUser), or null.
        private static object CurrentUser()
        {
            Type type = RiryToolsTypes.Named(UserType);
            PropertyInfo property = type?.GetProperty("CurrentUser", BindingFlags.Public | BindingFlags.Static);
            return property?.GetValue(null);
        }

        private static object Member(object target, string name)
        {
            Type type = target.GetType();
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (property != null) return property.GetValue(target);
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            return field?.GetValue(target);
        }
    }
}

// ============================================================================
// GLOSSARY: PipelineManagerAttach
//   DetachTitle / ReattachTitle  "Pipeline Manager Detach" / "Pipeline Manager Re-attach": menu entries, Undo groups, logs.
//   SavedEntry / SavedScene  The saved file: the manager's GameObject (GlobalObjectId), its path and its blueprintId.
//   Check                    A saved entry, its Pipeline Manager now, why it can't be re-attached (null when it can), and
//                            AlreadyAttached when it already has that ID, Superseded when a newer ID of the same object is valid, Unreachable
//                            when VRChat gave no answer.
//   SdkPresent               VRC.Core.PipelineManager is in the project.
//   HasIdField()             False when an open scene's Pipeline Manager has no blueprintId field (another SDK version).
//   Detach()                 Saves, then clears, every attached Pipeline Manager's ID in the open scenes; one Undo step.
//   LeftOut()                A line for each scene that isn't loaded and for the prefab open in Prefab Mode.
//   PrefabsWithIds()         The prefab files behind the open scenes' Pipeline Managers that hold an ID.
//   Changed                  Whether the last Detach cleared any ID.
//   CheckSaved(progress)     Each saved entry checked (object present, by id or else by its path, and detached; VRCApi.GetAvatar or GetWorld finds it and
//                            its AuthorId is the logged-in APIUser's id); null when nobody is logged in to the SDK.
//   Reattach(checks)         Puts the valid IDs back (one Undo step); the files keep every entry.
//   CanAttach / StartUndo    A check whose ID can be put back / a new, named undo group.
//   ScenesWithIds()          The scenes that have a saved file.
//   Forget()                 Deletes the open scenes' saved files (not undoable); returns the number of IDs.
//   FileFor / Read / Write   A scene's saved file (null for a scene never saved), read and written as JSON.
//   Managers / IdOf / SetId  A scene's Pipeline Managers (inactive too); one's blueprintId, read and set with Undo (no override
//                            left where the prefab has the same ID).
//   CurrentUser / Member     The SDK's logged-in APIUser; a property or field read by name.
// ============================================================================
