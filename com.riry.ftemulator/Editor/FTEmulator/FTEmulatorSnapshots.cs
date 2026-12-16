using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Snapshots: the face tracking values FTEmulator drives at one moment, kept as a named quick-pose for any project in
    /// Documents/RiryTools/FTEmulator/Snapshots (one .json file each). Apply makes each value's row Manual with the kept
    /// value; Clear stops the snapshot and the recording's playback and drops every value, so the avatar goes back to
    /// its own.
    /// </summary>
    internal static class FTEmulatorSnapshots
    {
        internal const string Title = "Snapshots";
        internal const string Extension = ".json";
        private const string Format = "RiryTools.FTEmulator.Snapshot";

        [Serializable]
        internal sealed class Value
        {
            public string Key = "";
            public float Amount;
        }

        [Serializable]
        private sealed class Stored
        {
            public string Format = "";
            public int Version = 1;
            public List<Value> Values = new List<Value>();
        }

        internal sealed class Snapshot
        {
            internal string Name;
            internal string Path;
            internal DateTime Saved;
        }

        /// <summary>Documents/RiryTools/FTEmulator/Snapshots.</summary>
        internal static string Folder
        {
            get { return RiryToolsPaths.Documents(System.IO.Path.Combine("FTEmulator", "Snapshots")); }
        }

        /// <summary>Every snapshot, by name. Missing folder: none.</summary>
        internal static List<Snapshot> List()
        {
            var found = new List<Snapshot>();
            if (!Directory.Exists(Folder)) return found;
            foreach (string path in Directory.GetFiles(Folder, "*" + Extension))
                found.Add(new Snapshot { Name = System.IO.Path.GetFileNameWithoutExtension(path), Path = path, Saved = File.GetLastWriteTime(path) });
            found.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return found;
        }

        /// <summary>The name made safe for a file name, trimmed; empty when nothing is left.</summary>
        internal static string Clean(string name)
        {
            if (name == null) return "";
            foreach (char bad in System.IO.Path.GetInvalidFileNameChars()) name = name.Replace(bad.ToString(), "");
            // Also what Windows refuses, so a snapshot saved on Linux or macOS opens on Windows too.
            foreach (char bad in WindowsInvalid) name = name.Replace(bad.ToString(), "");
            return name.Trim().Trim('.');
        }

        private static readonly char[] WindowsInvalid = { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };

        /// <summary>"Snapshot 1", "Snapshot 2", …: the first one not in use.</summary>
        internal static string NextName()
        {
            for (int i = 1; ; i++)
            {
                string name = "Snapshot " + i;
                if (!File.Exists(PathOf(name))) return name;
            }
        }

        private static string PathOf(string name)
        {
            return System.IO.Path.Combine(Folder, name + Extension);
        }

        /// <summary>Keeps what the running session drives now as a new snapshot. False with the reason.</summary>
        internal static bool Capture(string name, out string problem)
        {
            FTEmulatorSession session = FTEmulator.Session;
            if (session == null)
            {
                problem = "Start FTEmulator in Play Mode to take a snapshot.";
                return false;
            }
            name = Clean(name);
            if (name.Length == 0)
            {
                problem = "Give the snapshot a name.";
                return false;
            }
            if (File.Exists(PathOf(name)))
            {
                problem = "A snapshot named '" + name + "' already exists.";
                return false;
            }
            var stored = new Stored { Format = Format };
            foreach (KeyValuePair<string, float> pair in session.EffectiveValues()) stored.Values.Add(new Value { Key = pair.Key, Amount = pair.Value });
            if (stored.Values.Count == 0)
            {
                problem = "FTEmulator drives no face tracking value now.";
                return false;
            }
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(PathOf(name), JsonUtility.ToJson(stored, true));
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                problem = "Could not save the snapshot: " + exception.Message;
                RiryLog.Warn(RiryLog.FTEmulator, problem);
                return false;
            }
            problem = null;
            RiryLog.Info(RiryLog.FTEmulator, "Snapshot '" + name + "' saved: " + stored.Values.Count + " value(s), " + PathOf(name));
            return true;
        }

        /// <summary>Each kept value's row becomes Manual with that value; rows the running avatar does not have are left out.</summary>
        internal static bool Apply(Snapshot snapshot, out string problem)
        {
            FTEmulatorSession session = FTEmulator.Session;
            if (session == null)
            {
                problem = "Start FTEmulator in Play Mode to apply a snapshot.";
                return false;
            }
            Stored stored;
            try
            {
                stored = JsonUtility.FromJson<Stored>(File.ReadAllText(snapshot.Path));
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
            {
                problem = "Could not read '" + snapshot.Name + "': " + exception.Message;
                RiryLog.Warn(RiryLog.FTEmulator, problem);
                return false;
            }
            if (stored == null || stored.Format != Format || stored.Values == null)
            {
                problem = "'" + snapshot.Name + "' is not an FTEmulator snapshot.";
                return false;
            }
            int applied = 0;
            foreach (Value value in stored.Values)
                if (value != null && session.SetRowManual(value.Key, value.Amount)) applied++;
            problem = applied == 0 ? "None of '" + snapshot.Name + "''s values are on this avatar." : null;
            if (applied > 0) RiryLog.Info(RiryLog.FTEmulator, "Snapshot '" + snapshot.Name + "' applied: " + applied + " of " + stored.Values.Count + " value(s) set to Manual");
            else RiryLog.Warn(RiryLog.FTEmulator, problem);
            return applied > 0;
        }

        /// <summary>Stops the snapshot and the recording's playback, then drops every value: the avatar goes back to its own.</summary>
        internal static void Clear()
        {
            FTEmulatorRecording.Stop();
            FTEmulatorGesturePlayback.Clear();
            FTEmulatorSession session = FTEmulator.Session;
            if (session != null) session.ClearValues();
            RiryLog.Info(RiryLog.FTEmulator, "Snapshots cleared: playback stopped, every value back to the avatar's own");
        }

        /// <summary>Renames the snapshot's file. False with the reason.</summary>
        internal static bool Rename(Snapshot snapshot, string name, out string problem)
        {
            name = Clean(name);
            problem = null;
            if (name == snapshot.Name) return true;
            if (name.Length == 0)
            {
                problem = "Give the snapshot a name.";
                return false;
            }
            string target = PathOf(name);
            // Only the case changed: the same file on Windows and macOS.
            bool caseOnly = string.Equals(name, snapshot.Name, StringComparison.OrdinalIgnoreCase);
            // On a case-sensitive file system a file differing only in case is another snapshot.
            if (caseOnly && Array.IndexOf(Directory.GetFiles(Folder), target) >= 0) caseOnly = false;
            if (!caseOnly && File.Exists(target))
            {
                problem = "A snapshot named '" + name + "' already exists.";
                return false;
            }
            try
            {
                if (caseOnly)
                {
                    string between = snapshot.Path + ".rename";
                    File.Move(snapshot.Path, between);
                    try
                    {
                        File.Move(between, target);
                    }
                    catch (Exception) when (File.Exists(between))
                    {
                        // Put the snapshot back under its own name, so it never stays hidden as ".rename".
                        File.Move(between, snapshot.Path);
                        throw;
                    }
                }
                else File.Move(snapshot.Path, target);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                problem = "Could not rename '" + snapshot.Name + "': " + exception.Message;
                RiryLog.Warn(RiryLog.FTEmulator, problem);
                return false;
            }
            RiryLog.Info(RiryLog.FTEmulator, "Snapshot '" + snapshot.Name + "' renamed to '" + name + "': " + target);
            return true;
        }

        /// <summary>Deletes the snapshot's file. False with the reason.</summary>
        internal static bool Delete(Snapshot snapshot, out string problem)
        {
            try
            {
                File.Delete(snapshot.Path);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                problem = "Could not delete '" + snapshot.Name + "': " + exception.Message;
                RiryLog.Warn(RiryLog.FTEmulator, problem);
                return false;
            }
            problem = null;
            RiryLog.Info(RiryLog.FTEmulator, "Snapshot '" + snapshot.Name + "' deleted: " + snapshot.Path);
            return true;
        }
    }
}

// ============================================================================
// GLOSSARY: FTEmulator snapshots
// ============================================================================
//
// FTEmulatorSnapshots (this file)  Named quick-poses of the face tracking values, for every project.
//   Folder                   Documents/RiryTools/FTEmulator/Snapshots; one <name>.json each:
//                            {Format "RiryTools.FTEmulator.Snapshot", Version 1, Values [{Key: store key, Amount}]}.
//   List()                   Every snapshot (Name, Path, Saved), by name.
//   Clean(name) / NextName() A name safe for a file; "Snapshot <n>", the first free.
//   Capture(name, ...)       FTEmulatorSession.EffectiveValues (every row with a value now) saved under a new name.
//   Apply(snapshot, ...)     Each value through FTEmulatorSession.SetRowManual (the row becomes Manual); rows the running
//                            avatar lacks are left out.
//   Clear()                  FTEmulatorRecording.Stop, FTEmulatorGesturePlayback.Clear, FTEmulatorSession.ClearValues
//                            (rows back to their default mode, received values dropped): the avatar goes back to its own.
//   Rename(snapshot, name, ...) / Delete(snapshot, ...)  The file; the window asks before Delete.
