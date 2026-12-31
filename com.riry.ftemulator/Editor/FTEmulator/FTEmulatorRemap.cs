using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Remap target: which avatar parameter each recorded parameter plays into, for the avatar and recording in use. The
    /// recorded parameters fall in two categories, face tracking (Face) and everything else (Gesture/Expression: gestures,
    /// toggles, the avatar's own, VRChat's built-ins), split by name in Unity. A parameter the user has not remapped is
    /// connected automatically: the same name on the avatar, else the closest name by name matching and fuzzy search,
    /// else its own name. The user's choices are stored per avatar and recording in UserSettings; each is one Undo step.
    /// </summary>
    internal sealed class FTEmulatorRemap : ScriptableObject
    {
        internal const string KeyPrefix = "RiryTools.FTEmulator.Remap.";
        /// <summary>Row.Target meaning the parameter is not played.</summary>
        internal const string NotPlayed = "\u0000none";
        // A fuzzy match needs at least this score (FuzzyMatch.Score × 10: the name contains the other) to connect itself.
        private const int MinimumAuto = 20;
        private static readonly Regex VrcfuryPrefix = new Regex(@"^VF\d+_", RegexOptions.CultureInvariant);

        internal enum Category
        {
            Face,
            Gesture,
        }

        [Serializable]
        internal sealed class Row
        {
            public string Source = "";
            public string Target = "";
        }

        [Serializable]
        private sealed class Stored
        {
            public List<Row> Rows = new List<Row>();
        }

        [SerializeField] internal string Key = "";
        // The user's choices: a recorded parameter (Source) played into Target. Several rows may share a source.
        [SerializeField] internal List<Row> Rows = new List<Row>();

        private static FTEmulatorRemap current;
        private static HashSet<string> faceNames;
        // Source to where it plays, rebuilt when the rows, recording or targets change.
        private readonly Dictionary<string, string[]> routes = new Dictionary<string, string[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> automatic = new Dictionary<string, string>(StringComparer.Ordinal);
        private List<FTEmulatorRemapTargets.Target> targets = new List<FTEmulatorRemapTargets.Target>();

        static FTEmulatorRemap()
        {
            Undo.undoRedoPerformed += () =>
            {
                if (current == null || StopAllToolScripts.Active) return;
                current.Save();
                current.Rebuild();
            };
        }

        /// <summary>Face tracking's names: FT/ and v2/ parameters, the tracking keys, Viseme and Voice. Everything else is Gesture/Expression.</summary>
        internal static Category CategoryOf(string name)
        {
            if (name.StartsWith("FT/", StringComparison.Ordinal) || name.StartsWith("v2/", StringComparison.Ordinal) || name == "Viseme" || name == "Voice")
                return Category.Face;
            if (faceNames == null)
            {
                faceNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (string key in FTEmulator.Catalog.Keys) faceNames.Add(key);
            }
            return faceNames.Contains(name) ? Category.Face : Category.Gesture;
        }

        /// <summary>The remap for the avatar FTEmulator uses and the loaded recording; null without both.</summary>
        internal static FTEmulatorRemap Current
        {
            get
            {
                GameObject avatar = FTEmulator.OutputAvatar ?? (FTEmulatorAvatarFinder.HasChoice ? FTEmulatorAvatarFinder.Find() : null);
                string recording = FTEmulatorRecording.LoadedPath;
                if (avatar == null || recording == null) return null;
                string key = FTEmulatorAvatarFinder.Normalize(avatar.name) + "." + Path.GetFileName(recording).ToLowerInvariant();
                if (current != null && current.Key == key) return current;
                if (current != null) DestroyImmediate(current);
                current = CreateInstance<FTEmulatorRemap>();
                current.hideFlags = HideFlags.HideAndDontSave;
                current.name = "Remap target";
                current.Key = key;
                string text = EditorUserSettings.GetConfigValue(KeyPrefix + key);
                if (!string.IsNullOrEmpty(text))
                {
                    try
                    {
                        Stored stored = JsonUtility.FromJson<Stored>(text);
                        if (stored != null && stored.Rows != null) current.Rows = stored.Rows;
                    }
                    catch (ArgumentException)
                    {
                        // A damaged stored remap reads as none.
                    }
                }
                current.Refresh(avatar);
                return current;
            }
        }

        /// <summary>The loaded recording changed: its parameters are connected again.</summary>
        internal static void RecordingChanged()
        {
            if (current != null) current.Rebuild();
        }

        /// <summary>The avatar's parameters, read again (Menu Tools' scan and Gesture Manager's), then every connection rebuilt.</summary>
        internal void Refresh(GameObject avatar)
        {
            targets = FTEmulatorRemapTargets.Collect(avatar);
            Rebuild();
        }

        internal IReadOnlyList<FTEmulatorRemapTargets.Target> Targets
        {
            get { return targets; }
        }

        private void Save()
        {
            if (Key.Length == 0) return;
            EditorUserSettings.SetConfigValue(KeyPrefix + Key, JsonUtility.ToJson(new Stored { Rows = Rows }));
        }

        private void Rebuild()
        {
            routes.Clear();
            automatic.Clear();
            var names = new List<string>(targets.Count);
            foreach (FTEmulatorRemapTargets.Target target in targets) names.Add(target.Name);
            var chosen = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (Row row in Rows)
            {
                if (!chosen.TryGetValue(row.Source, out List<string> list)) chosen[row.Source] = list = new List<string>();
                if (row.Target != NotPlayed && row.Target.Length > 0) list.Add(row.Target);
            }
            foreach (KeyValuePair<string, List<string>> pair in chosen) routes[pair.Key] = pair.Value.ToArray();
            foreach (string source in FTEmulatorRecording.RecordedParameters.Keys)
            {
                if (routes.ContainsKey(source)) continue;
                string best = Best(source, names);
                automatic[source] = best ?? source;
                routes[source] = new[] { best ?? source };
            }
        }

        // Exact name, then ignoring case, then without VRCFury's VF<n>_ prefix, then a whole path part ("Toggles/Hat" for
        // "Hat"), then fuzzy search (the name contains the other); ties go to the closest length. Null for none.
        private static string Best(string source, List<string> names)
        {
            string best = null;
            float bestScore = 0f;
            foreach (string name in names)
            {
                float score;
                if (name == source) return name;
                if (string.Equals(name, source, StringComparison.OrdinalIgnoreCase)) score = 90f;
                else if (string.Equals(VrcfuryPrefix.Replace(name, ""), source, StringComparison.OrdinalIgnoreCase)) score = 85f;
                else if (name.EndsWith("/" + source, StringComparison.OrdinalIgnoreCase) || source.EndsWith("/" + name, StringComparison.OrdinalIgnoreCase)) score = 80f;
                else
                {
                    int fuzzy = Math.Max(FuzzyMatch.Score(name, source), FuzzyMatch.Score(source, name)) * 10;
                    if (fuzzy < MinimumAuto) continue;
                    score = fuzzy;
                }
                score -= Math.Abs(name.Length - source.Length) * 0.01f;
                if (score <= bestScore) continue;
                bestScore = score;
                best = name;
            }
            return best;
        }

        /// <summary>Where source plays: the avatar parameters chosen for it, or the automatic one; empty when it is not played.</summary>
        internal string[] Route(string source)
        {
            if (routes.TryGetValue(source, out string[] found)) return found;
            return new[] { source };
        }

        /// <summary>The automatic target of source, or null when the user chose one.</summary>
        internal string Automatic(string source)
        {
            return automatic.TryGetValue(source, out string target) ? target : null;
        }

        /// <summary>The recorded parameter that plays into target (the first), or null.</summary>
        internal string SourceOf(string target)
        {
            foreach (KeyValuePair<string, string[]> pair in routes)
                if (Array.IndexOf(pair.Value, target) >= 0) return pair.Key;
            return null;
        }

        /// <summary>Source plays into target (NotPlayed: not played; null: connected automatically again). One Undo step.</summary>
        internal void SetTarget(string source, string target)
        {
            Undo.RecordObject(this, "Remap target");
            Rows.RemoveAll(row => row.Source == source);
            if (target != null) Rows.Add(new Row { Source = source, Target = target });
            Save();
            Rebuild();
        }

        /// <summary>Target is played from source instead of whatever played into it (null: back to automatic). One Undo step.</summary>
        internal void SetSource(string target, string source)
        {
            Undo.RecordObject(this, "Remap target");
            foreach (KeyValuePair<string, string[]> pair in routes)
            {
                if (Array.IndexOf(pair.Value, target) < 0 || pair.Key == source) continue;
                // The old source stops playing into target, keeping its other targets.
                Rows.RemoveAll(row => row.Source == pair.Key);
                bool any = false;
                foreach (string other in pair.Value)
                {
                    if (other == target) continue;
                    Rows.Add(new Row { Source = pair.Key, Target = other });
                    any = true;
                }
                if (!any) Rows.Add(new Row { Source = pair.Key, Target = NotPlayed });
            }
            if (source != null)
            {
                bool user = Rows.Exists(row => row.Source == source);
                if (!user && automatic.TryGetValue(source, out string kept) && kept != target) Rows.Add(new Row { Source = source, Target = kept });
                Rows.RemoveAll(row => row.Source == source && row.Target == NotPlayed);
                if (!Rows.Exists(row => row.Source == source && row.Target == target)) Rows.Add(new Row { Source = source, Target = target });
            }
            Save();
            Rebuild();
        }
    }
}

// ============================================================================
// GLOSSARY: FTEmulator remap
// ============================================================================
//
// FTEmulatorRemap (this file)  Remap target: recorded parameter (source) to avatar parameter (target). Hidden
//                            ScriptableObject (HideAndDontSave), each change one Undo step; Undo/Redo save it again.
//   KeyPrefix                "RiryTools.FTEmulator.Remap." + Normalize(avatar name) + "." + the recording's file name
//                            (lowercase), in EditorUserSettings: {Rows: [{Source, Target}]}.
//   NotPlayed                Row.Target for a source that is not played.
//   Category / CategoryOf(name)  Face: FT/ and v2/ names, the catalog's tracking keys, Viseme, Voice. Gesture: the rest.
//   Current                  The remap for FTEmulator's output avatar (else the chosen one) and FTEmulatorRecording's
//                            loaded file; null without both. Targets read when it is made (Refresh).
//   Refresh(avatar)          FTEmulatorRemapTargets.Collect, then Rebuild.
//   RecordingChanged()       Rebuild (called by FTEmulatorRecording.Load).
//   Rebuild                  Routes: the user's rows per source; every other recorded parameter connected by Best, else
//                            its own name.
//   Best(source, names)      Exact; ignoring case 90; without VF<n>_ 85; whole path part 80; FuzzyMatch.Score × 10 (both
//                            ways, at least 20); minus 0.01 per character of length difference. Null for none.
//   Route(source)            The targets source plays into (empty: not played); unknown sources play as themselves.
//   Automatic(source)        Its automatic target, or null when the user chose.
//   SourceOf(target)         The first source playing into target.
//   SetTarget(source, target) / SetSource(target, source)  The Gesture/Expression tab's and the Parameters tab's dropdowns.
