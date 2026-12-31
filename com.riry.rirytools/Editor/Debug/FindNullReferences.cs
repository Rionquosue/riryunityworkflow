using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Find Null References: reads the Console's errors about an empty or missing reference, shows where each was thrown (the
    /// first frame in a project or package file), and looks for empty or missing references on the component that threw, or
    /// else on the scene's components of that class, and on those of the types its frames were handed. If the log gives
    /// nothing, it scans every component in the open scenes for missing references and missing scripts.
    /// Its popup is Editor/UI/Debug/FindNullReferencesWindow.cs.
    /// </summary>
    internal static class FindNullReferences
    {
        /// <summary>One line of a report: its text and the object it is about.</summary>
        [Serializable]
        internal sealed class Hit
        {
            public string Text = "";
            public GameObject Owner;
        }

        /// <summary>One error, or the scan of the whole scene.</summary>
        [Serializable]
        internal sealed class Report
        {
            public string Title = "";
            public string Location = "";
            // The file and line the location names; empty for none.
            public string File = "";
            public int Line;
            public string Source = "";
            public bool IsError;
            public List<Hit> Hits = new List<Hit>();
            // The hits left out after MostHits.
            public int More;
        }

        private struct Entry
        {
            internal string Text;
            internal int InstanceId;
        }

        private const int MostHits = 200;
        // An exception's line, in Debug.LogException's and Debug.LogError(exception)'s texts and inside a wrapping exception's.
        private static readonly Regex Thrown = new Regex(
            @"^\s*(?:Rethrow as )?(?:[\w.]+\.)?(?:NullReferenceException|UnassignedReferenceException|MissingReferenceException|MissingComponentException)\s*(?::|$)",
            RegexOptions.Multiline | RegexOptions.CultureInvariant);
        // Frames that only log, whose arguments say nothing about the error.
        private static readonly string[] LogTypes = { "UnityEngine.Debug", "UnityEngine.Logger", "UnityEngine.DebugLogHandler" };
        // A method that takes one of these says nothing about which component it was.
        private static readonly Type[] BaseTypes = { typeof(Object), typeof(Component), typeof(Behaviour), typeof(MonoBehaviour), typeof(Transform) };

        internal static List<Report> Find()
        {
            var reports = new List<Report>();
            Component[] components = Roots().SelectMany(root => root.GetComponentsInChildren<Component>(true)).Where(each => each != null).ToArray();
            var scanned = new Dictionary<Component, List<Hit>>();
            foreach (Entry entry in Entries())
            {
                var report = new Report { IsError = true };
                var types = new HashSet<Type>();
                Type thrower = null;
                string firstFrame = null;
                string[] lines = entry.Text.Split('\n');
                report.Title = lines[0].Trim();
                foreach (string raw in lines.Skip(1))
                {
                    string line = raw.Trim();
                    string frame = StackFrames.TypeOf(line);
                    if (frame == null || LogTypes.Contains(frame)) continue;
                    foreach (Type type in ArgumentTypes(line)) types.Add(type);
                    if (firstFrame == null) firstFrame = line;
                    if (report.File.Length > 0 || !StackFrames.FileOf(line, out string path, out int number) || !InProject(path)) continue;
                    report.File = path;
                    report.Line = number;
                    report.Location = StackFrames.MethodOf(line) + "  (" + path + ":" + number + ")";
                    report.Source = SourceLine(path, number);
                    thrower = RiryToolsTypes.Named(frame.Replace('/', '+'));
                }
                if (report.File.Length == 0 && firstFrame != null)
                    report.Location = StackFrames.MethodOf(firstFrame) + "  (no source file: a DLL or Unity itself)";

                // The component that threw when the Console knows it, else every one of its class.
                var suspects = new HashSet<Component>();
                var source = EditorUtility.InstanceIDToObject(entry.InstanceId) as Component;
                if (source != null) suspects.Add(source);
                else if (thrower != null && typeof(Component).IsAssignableFrom(thrower)) suspects.UnionWith(components.Where(thrower.IsInstanceOfType));
                foreach (Type type in types) suspects.UnionWith(components.Where(type.IsInstanceOfType));
                foreach (Component component in suspects)
                {
                    if (!scanned.TryGetValue(component, out List<Hit> hits)) scanned[component] = hits = Scan(component, true);
                    report.Hits.AddRange(hits);
                }
                Shorten(report);
                reports.Add(report);
            }

            if (reports.All(r => r.Hits.Count == 0))
            {
                var scene = new Report { Title = (reports.Count == 0
                    ? "No error about an empty or missing reference in the Console."
                    : "No empty or missing reference found for the error(s) above.") + " Scanned: " + ScannedNames() + "." };
                foreach (Transform transform in Roots().SelectMany(root => root.GetComponentsInChildren<Transform>(true)))
                {
                    foreach (Component component in transform.GetComponents<Component>())
                    {
                        if (component == null) scene.Hits.Add(new Hit { Text = HierarchyPath.Of(transform, " > ") + " > Missing script", Owner = transform.gameObject });
                        else scene.Hits.AddRange(Scan(component, false));
                    }
                }
                Shorten(scene);
                reports.Add(scene);
            }
            RiryLog.Info(RiryLog.FindNullReferences, reports.Count(r => r.IsError) + " error(s) read from the Console, " +
                reports.Sum(r => r.Hits.Count + r.More) + " empty or missing reference(s) found.");
            return reports;
        }

        private static void Shorten(Report report)
        {
            report.Hits.Sort((left, right) => StringComparer.Ordinal.Compare(left.Text, right.Text));
            report.More = Math.Max(0, report.Hits.Count - MostHits);
            if (report.More > 0) report.Hits.RemoveRange(MostHits, report.More);
        }

        // The Console's errors about an empty or missing reference, each text once (UnityEditor.LogEntries is internal). The Console
        // only gives what its Error button and search text show, so those are set while reading and put back.
        private static List<Entry> Entries()
        {
            var found = new List<Entry>();
            Assembly editor = typeof(EditorWindow).Assembly;
            Type entries = editor.GetType("UnityEditor.LogEntries");
            Type entryType = editor.GetType("UnityEditor.LogEntry");
            if (entries == null || entryType == null) return found;
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            MethodInfo start = entries.GetMethod("StartGettingEntries", flags);
            MethodInfo end = entries.GetMethod("EndGettingEntries", flags);
            MethodInfo get = entries.GetMethod("GetEntryInternal", flags);
            FieldInfo text = entryType.GetField("message", instance);
            FieldInfo id = entryType.GetField("instanceID", instance);
            if (start == null || end == null || get == null || text == null) return found;
            PropertyInfo shown = entries.GetProperty("consoleFlags", flags);
            MethodInfo getFilter = entries.GetMethod("GetFilteringText", flags);
            MethodInfo setFilter = entries.GetMethod("SetFilteringText", flags);
            // UnityEditor.ConsoleWindow.ConsoleFlags.LogLevelError.
            const int errors = 1 << 9;
            object shownBefore = shown != null ? shown.GetValue(null) : null;
            object filterBefore = getFilter != null && setFilter != null ? getFilter.Invoke(null, null) : null;
            var seen = new HashSet<string>();
            try
            {
                if (shownBefore != null) shown.SetValue(null, (int)shownBefore | errors);
                if (filterBefore != null) setFilter.Invoke(null, new object[] { "" });
                object entry = Activator.CreateInstance(entryType);
                int count = (int)start.Invoke(null, null);
                try
                {
                    for (int i = 0; i < count; i++)
                    {
                        get.Invoke(null, new[] { i, entry });
                        var message = text.GetValue(entry) as string;
                        if (message == null || !Thrown.IsMatch(message) || !seen.Add(message)) continue;
                        found.Add(new Entry { Text = message, InstanceId = id != null ? (int)id.GetValue(entry) : 0 });
                    }
                }
                finally
                {
                    end.Invoke(null, null);
                }
            }
            finally
            {
                if (shownBefore != null) shown.SetValue(null, shownBefore);
                if (filterBefore != null) setFilter.Invoke(null, new[] { filterBefore });
            }
            return found;
        }

        private static bool InProject(string path)
        {
            return path.StartsWith("Assets/") || path.StartsWith("Packages/") || path.StartsWith("Library/PackageCache/");
        }

        private static string SourceLine(string path, int number)
        {
            try
            {
                string full = Path.GetFullPath(path);
                if (!File.Exists(full)) return "";
                string[] lines = File.ReadAllLines(full);
                if (number < 1 || number > lines.Length) return "";
                return lines[number - 1].Trim() + (ChangedSinceCompiled(path, full) ? "\n(The file changed since it was compiled, so this may be another line.)" : "");
            }
            catch (Exception)
            {
                return "";
            }
        }

        private static bool ChangedSinceCompiled(string path, string full)
        {
            string assembly = UnityEditor.Compilation.CompilationPipeline.GetAssemblyNameFromScriptPath(path);
            if (string.IsNullOrEmpty(assembly)) return false;
            string compiled = Path.Combine(RiryToolsPaths.ProjectRoot, "Library", "ScriptAssemblies", assembly);
            return File.Exists(compiled) && File.GetLastWriteTimeUtc(full) > File.GetLastWriteTimeUtc(compiled);
        }

        // The component types among a frame's arguments, without BaseTypes: "(Ns.Type name, ...)" or "(Ns.Type,...)".
        private static IEnumerable<Type> ArgumentTypes(string frame)
        {
            int open = frame.IndexOf('(');
            if (open < 0) yield break;
            int close = frame.IndexOf(')', open);
            if (close < 0) yield break;
            foreach (string argument in frame.Substring(open + 1, close - open - 1).Split(','))
            {
                string name = argument.Trim().Split(' ')[0];
                if (name.Length == 0) continue;
                Type type = Resolve(name);
                if (type != null && typeof(Component).IsAssignableFrom(type) && !BaseTypes.Contains(type)) yield return type;
            }
        }

        // Stack traces write nested types as "Outer/Inner".
        private static Type Resolve(string name)
        {
            return RiryToolsTypes.Named(name.Replace('/', '+'));
        }

        // The loaded scenes' root objects (Play Mode's DontDestroyOnLoad included) and the prefab open in Prefab Mode.
        private static IEnumerable<GameObject> Roots()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (GameObject root in scene.GetRootGameObjects()) yield return root;
            }
            foreach (GameObject root in KeptRoots()) yield return root;
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null) yield return stage.prefabContentsRoot;
        }

        // The objects in DontDestroyOnLoad, whose scene Unity doesn't list.
        private static List<GameObject> KeptRoots()
        {
            if (!Application.isPlaying) return new List<GameObject>();
            return Resources.FindObjectsOfTypeAll<Transform>().Where(each => each.parent == null && !EditorUtility.IsPersistent(each) &&
                each.gameObject.scene.IsValid() && each.gameObject.scene.name == "DontDestroyOnLoad").Select(each => each.gameObject).ToList();
        }

        private static string ScannedNames()
        {
            var names = new List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded) names.Add(scene.name.Length > 0 ? scene.name : "Untitled");
            }
            if (KeptRoots().Count > 0) names.Add("DontDestroyOnLoad");
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null) names.Add("the prefab " + stage.prefabContentsRoot.name);
            return string.Join(", ", names);
        }

        // A component's broken references: missing ones (pointing at something deleted), in Play Mode null fields that Unity saves
        // (outside it, Unity fills them at the next load), and, when empty is true, empty object fields (except under a layer
        // marked as default, which has none by design).
        private static List<Hit> Scan(Component component, bool empty)
        {
            string owner = HierarchyPath.Of(component.transform, " > ") + " > " + ObjectNames.NicifyVariableName(component.GetType().Name);
            var hits = new List<Hit>();
            using (var serializedObject = new SerializedObject(component))
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                for (Type type = component.GetType(); Application.isPlaying && type != null && type != typeof(MonoBehaviour); type = type.BaseType)
                {
                    foreach (FieldInfo field in type.GetFields(flags))
                    {
                        // [SerializeReference] fields may be left empty on purpose.
                        if (field.FieldType.IsValueType || typeof(Object).IsAssignableFrom(field.FieldType) || field.IsDefined(typeof(SerializeReference), true) ||
                            serializedObject.FindProperty(field.Name) == null) continue;
                        object value;
                        try { value = field.GetValue(component); }
                        catch (Exception) { continue; }
                        if (value == null) hits.Add(new Hit { Text = owner + " > " + ObjectNames.NicifyVariableName(field.Name) + ": null", Owner = component.gameObject });
                    }
                }

                foreach (SerializedProperty property in SerializedReferences.Each(serializedObject, SerializedReferences.ObjectLinks))
                {
                    if (property.objectReferenceValue != null) continue;
                    bool missing = SerializedReferences.IsMissing(property);
                    if (!missing && (!empty || UnderDefault(serializedObject, property.propertyPath))) continue;
                    hits.Add(new Hit
                    {
                        Text = owner + " > " + Label(serializedObject, property.propertyPath) + (missing ? ": missing" : ": empty"), Owner = component.gameObject
                    });
                }
            }
            return hits;
        }

        // Whether an array element above the property has an isDefault field set (a VRChat playable layer left default).
        private static bool UnderDefault(SerializedObject serializedObject, string path)
        {
            foreach (string element in Elements(path))
            {
                SerializedProperty flag = serializedObject.FindProperty(element + ".isDefault");
                if (flag != null && flag.propertyType == SerializedPropertyType.Boolean && flag.boolValue) return true;
            }
            return false;
        }

        // "a.Array.data[4].b" gives "a.Array.data[4]".
        private static IEnumerable<string> Elements(string path)
        {
            int index = 0;
            while ((index = path.IndexOf(".Array.data[", index, StringComparison.Ordinal)) >= 0)
            {
                int close = path.IndexOf(']', index);
                if (close < 0) yield break;
                yield return path.Substring(0, close + 1);
                index = close;
            }
        }

        // The property's display names from the component down; an array element is "Element n", or on an avatar descriptor the
        // playable layer's name ("FX layer").
        private static string Label(SerializedObject serializedObject, string path)
        {
            bool descriptor = serializedObject.targetObject.GetType().FullName == AvatarRoot.DescriptorType;
            var parts = new List<string>();
            string[] pieces = path.Split('.');
            string at = "";
            for (int i = 0; i < pieces.Length; i++)
            {
                string piece = pieces[i];
                if (piece == "Array" && i + 1 < pieces.Length && pieces[i + 1].StartsWith("data["))
                {
                    at += ".Array." + pieces[i + 1];
                    i++;
                    SerializedProperty kind = descriptor ? serializedObject.FindProperty(at + ".type") : null;
                    if (kind != null && kind.propertyType == SerializedPropertyType.Enum && kind.enumValueIndex >= 0
                        && kind.enumValueIndex < kind.enumDisplayNames.Length)
                        parts[parts.Count - 1] = kind.enumDisplayNames[kind.enumValueIndex] + " layer";
                    else
                        parts.Add("Element " + pieces[i].Substring(5).TrimEnd(']'));
                    continue;
                }
                at = at.Length == 0 ? piece : at + "." + piece;
                SerializedProperty property = serializedObject.FindProperty(at);
                parts.Add(property != null ? property.displayName : piece);
            }
            return string.Join(" > ", parts);
        }
    }
}

// ============================================================================
// GLOSSARY: Find Null References
// ============================================================================
//
// FindNullReferences        Reads the Console and scans the open scenes; no UI (FindNullReferencesWindow.Run calls Find).
//   Report / Hit            Title, Location (method, file and line; File and Line for the link), Source (that line's text), IsError,
//                           Hits (text and object) and More (those left out after MostHits, 200).
//   Thrown / LogTypes / BaseTypes  An exception's line; frames that only log; argument types too general to look for.
//   Find                    One report per error (StackFrames gives its first project or package frame), with the hits on the component
//                           that threw (the entry's instanceID, else all of the frame's class) and on the frames' argument
//                           types; a report of everything scanned when none has hits.
//   Entries                 The Console's matching errors (UnityEditor.LogEntries by reflection), each text once, read with its Error
//                           button on and its search text empty, both put back.
//   InProject               Whether a path is in Assets, Packages or the package cache.
//   Scan                    A component's missing references, null fields (Play Mode) and, for an error, empty references.
//   UnderDefault / Elements Whether an array element above the property is a layer left default (isDefault); those elements.
//   Label                   A property's display names, "FX layer > Animator Controller"; the object's path is HierarchyPath.Of.
//   SourceLine / ChangedSinceCompiled  The text of a file's line, with a note when the file is newer than its assembly.
//   ArgumentTypes / Resolve The component types among a frame's arguments, found by name.
//   Roots / KeptRoots / ScannedNames  The roots of the loaded scenes, of DontDestroyOnLoad and of the open prefab; their names.
