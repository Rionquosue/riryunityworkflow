using System;
using System.Collections.Generic;
using UnityEditor;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Gesture playback: the recording's Gesture/Expression parameters (everything that is not face tracking) played onto
    /// the avatar under their Remap target names, each On (the recorded value), Pause (the value it had when paused),
    /// Manual (the value typed) or Off (not written, the avatar keeps its own). Without a loaded recording the rows are
    /// VRChat's default parameters, for Manual values. Written each frame while FTEmulator runs and Gesture playback is
    /// on; whatever stops being written goes back to the value it had.
    /// </summary>
    internal static class FTEmulatorGesturePlayback
    {
        internal const string Title = "Gesture playback";
        private const string EnabledKey = "RiryTools.FTEmulator.GesturePlayback";

        internal sealed class Row
        {
            internal string Name;
            internal FTEmulatorValueType Type;
            internal float Min;
            internal float Max = 1f;
            internal FTEmulatorRowMode Mode;
            internal bool HasRecorded;
            internal float Recorded;
            internal float Paused;
            internal float Manual;

            /// <summary>The value written, by Mode; false when nothing is written (Off, or On before a value arrived).</summary>
            internal bool TryEffective(out float value)
            {
                switch (Mode)
                {
                    case FTEmulatorRowMode.Live: value = Recorded; return HasRecorded;
                    case FTEmulatorRowMode.Held: value = Paused; return true;
                    case FTEmulatorRowMode.Manual: value = Manual; return true;
                    default: value = 0f; return false;
                }
            }
        }

        // VRChat's default parameters that are not face tracking (Viseme and Voice are), with the range shown as 0-100.
        private static readonly Row[] Defaults =
        {
            Default("AFK", FTEmulatorValueType.Bool, 0f, 1f),
            Default("AngularY", FTEmulatorValueType.Float, -10f, 10f),
            Default("AvatarVersion", FTEmulatorValueType.Int, 0f, 3f),
            Default("Earmuffs", FTEmulatorValueType.Bool, 0f, 1f),
            Default("EyeHeightAsMeters", FTEmulatorValueType.Float, 0f, 10f),
            Default("EyeHeightAsPercent", FTEmulatorValueType.Float, 0f, 1f),
            Default("GestureLeft", FTEmulatorValueType.Int, 0f, 7f),
            Default("GestureLeftWeight", FTEmulatorValueType.Float, 0f, 1f),
            Default("GestureRight", FTEmulatorValueType.Int, 0f, 7f),
            Default("GestureRightWeight", FTEmulatorValueType.Float, 0f, 1f),
            Default("Grounded", FTEmulatorValueType.Bool, 0f, 1f),
            Default("InStation", FTEmulatorValueType.Bool, 0f, 1f),
            Default("IsAnimatorEnabled", FTEmulatorValueType.Bool, 0f, 1f),
            Default("IsLocal", FTEmulatorValueType.Bool, 0f, 1f),
            Default("IsOnFriendsList", FTEmulatorValueType.Bool, 0f, 1f),
            Default("MuteSelf", FTEmulatorValueType.Bool, 0f, 1f),
            Default("ScaleFactor", FTEmulatorValueType.Float, 0f, 10f),
            Default("ScaleFactorInverse", FTEmulatorValueType.Float, 0f, 10f),
            Default("ScaleModified", FTEmulatorValueType.Bool, 0f, 1f),
            Default("Seated", FTEmulatorValueType.Bool, 0f, 1f),
            Default("TrackingType", FTEmulatorValueType.Int, 0f, 6f),
            Default("Upright", FTEmulatorValueType.Float, 0f, 1f),
            Default("VelocityMagnitude", FTEmulatorValueType.Float, 0f, 10f),
            Default("VelocityX", FTEmulatorValueType.Float, -10f, 10f),
            Default("VelocityY", FTEmulatorValueType.Float, -10f, 10f),
            Default("VelocityZ", FTEmulatorValueType.Float, -10f, 10f),
            Default("VRMode", FTEmulatorValueType.Int, 0f, 1f),
        };

        // Every row made so far, by recorded name: a mode set while one recording is loaded stays for the session.
        private static readonly Dictionary<string, Row> Known = new Dictionary<string, Row>(StringComparer.Ordinal);
        private static readonly List<Row> Listed = new List<Row>();
        private static string listedFor;
        private static int listedCount;
        // The value each avatar parameter had before it was first written, and the parameters written this frame.
        private static readonly Dictionary<string, float> Owned = new Dictionary<string, float>(StringComparer.Ordinal);
        private static readonly HashSet<string> WrittenNow = new HashSet<string>(StringComparer.Ordinal);
        private static readonly List<string> Release = new List<string>();

        private static Row Default(string name, FTEmulatorValueType type, float min, float max)
        {
            return new Row { Name = name, Type = type, Min = min, Max = max };
        }

        /// <summary>On: FTEmulator writes the rows each frame.</summary>
        internal static bool Enabled
        {
            get { return EditorUserSettings.GetConfigValue(EnabledKey) == "1"; }
            set { EditorUserSettings.SetConfigValue(EnabledKey, value ? "1" : "0"); }
        }

        /// <summary>
        /// The Gesture parameters tab's rows, by name: every recorded parameter that is not face tracking when a
        /// recording is loaded, else VRChat's default parameters.
        /// </summary>
        internal static IReadOnlyList<Row> Rows
        {
            get
            {
                string path = FTEmulatorRecording.LoadedPath;
                int count = FTEmulatorRecording.RecordedParameters.Count;
                if (listedFor == (path ?? "") && listedCount == count && Listed.Count > 0) return Listed;
                listedFor = path ?? "";
                listedCount = count;
                Listed.Clear();
                if (path == null)
                {
                    foreach (Row row in Defaults) Listed.Add(Find(row.Name, row.Type, row.Min, row.Max));
                }
                else
                {
                    foreach (KeyValuePair<string, FTEmulatorValueType> pair in FTEmulatorRecording.RecordedParameters)
                    {
                        if (FTEmulatorRemap.CategoryOf(pair.Key) != FTEmulatorRemap.Category.Gesture) continue;
                        RangeOf(pair.Key, pair.Value, out float min, out float max);
                        Listed.Add(Find(pair.Key, pair.Value, min, max));
                    }
                }
                Listed.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
                return Listed;
            }
        }

        // Bool 0-1; otherwise the default parameter's range, else 0-1, widened to every recorded value.
        private static void RangeOf(string name, FTEmulatorValueType type, out float min, out float max)
        {
            min = 0f;
            max = 1f;
            foreach (Row row in Defaults)
            {
                if (row.Name != name) continue;
                min = row.Min;
                max = row.Max;
            }
            if (type == FTEmulatorValueType.Bool || !FTEmulatorRecording.RecordedRange(name, out float low, out float high)) return;
            min = Math.Min(min, low);
            max = Math.Max(max, high);
        }

        private static Row Find(string name, FTEmulatorValueType type, float min, float max)
        {
            if (!Known.TryGetValue(name, out Row row)) Known[name] = row = new Row { Name = name };
            row.Type = type;
            row.Min = min;
            row.Max = max;
            return row;
        }

        /// <summary>A recorded Gesture/Expression value from playback (FTEmulatorPlaybackRouter).</summary>
        internal static void Recorded(FTEmulatorParameterValue value)
        {
            if (!Known.TryGetValue(value.Name, out Row row)) Known[value.Name] = row = new Row { Name = value.Name, Type = value.Type };
            row.Recorded = value.Value;
            row.HasRecorded = true;
        }

        /// <summary>On, Pause (keeps the value it has now), Manual (starts from the value it has now) or Off.</summary>
        internal static void SetMode(Row row, FTEmulatorRowMode mode)
        {
            if (row.Mode == mode) return;
            float now = row.TryEffective(out float value) ? value : row.Recorded;
            if (mode == FTEmulatorRowMode.Held) row.Paused = now;
            if (mode == FTEmulatorRowMode.Manual && row.Mode != FTEmulatorRowMode.Manual) row.Manual = now;
            row.Mode = mode;
        }

        /// <summary>A typed value: the row becomes Manual.</summary>
        internal static void SetManual(Row row, float value)
        {
            row.Manual = row.Type == FTEmulatorValueType.Bool ? (value != 0f ? 1f : 0f) : row.Type == FTEmulatorValueType.Int ? (float)Math.Round(value) : value;
            row.Mode = FTEmulatorRowMode.Manual;
        }

        /// <summary>Where a row plays: its Remap target names, or its own name without a remap.</summary>
        internal static string[] Targets(Row row)
        {
            FTEmulatorRemap remap = FTEmulatorRemap.Current;
            return remap != null ? remap.Route(row.Name) : new[] { row.Name };
        }

        /// <summary>One frame: each row's value to its targets; what is no longer written goes back.</summary>
        internal static void Write(IFTEmulatorOutput output)
        {
            WrittenNow.Clear();
            if (output != null && output.Valid && Enabled)
            {
                foreach (Row row in Rows)
                {
                    if (!row.TryEffective(out float value)) continue;
                    foreach (string target in Targets(row))
                    {
                        if (!WrittenNow.Add(target)) continue;
                        if (!Owned.ContainsKey(target))
                        {
                            if (!output.TryRead(target, out float before)) continue;
                            Owned[target] = before;
                        }
                        output.Write(target, value);
                    }
                }
            }
            Release.Clear();
            foreach (string name in Owned.Keys)
                if (!WrittenNow.Contains(name)) Release.Add(name);
            foreach (string name in Release)
            {
                if (output != null && output.Valid) output.Write(name, Owned[name]);
                Owned.Remove(name);
            }
        }

        /// <summary>Clear (Snapshots tab): every row back to On with no recorded value, so nothing is written and the avatar goes back to its own.</summary>
        internal static void Clear()
        {
            foreach (Row row in Known.Values)
            {
                row.Mode = FTEmulatorRowMode.Live;
                row.HasRecorded = false;
            }
        }

        /// <summary>The session ended: everything written goes back; nothing more is written.</summary>
        internal static void Stop(IFTEmulatorOutput output)
        {
            if (output != null && output.Valid)
                foreach (KeyValuePair<string, float> pair in Owned) output.Write(pair.Key, pair.Value);
            Owned.Clear();
            foreach (Row row in Known.Values) row.HasRecorded = false;
        }
    }
}

// ============================================================================
// GLOSSARY: FTEmulator gesture playback
// ============================================================================
//
// FTEmulatorGesturePlayback (this file)  The Gesture/Expression half of a recording, split from face tracking in Unity.
//   Title                    "Gesture playback" (the Playback tab's foldout).
//   Enabled                  RiryTools.FTEmulator.GesturePlayback in EditorUserSettings ("1": written each frame).
//   Row                      Name, Type, Min/Max (shown as 0-100), Mode (FTEmulatorRowMode: Live is On, Held is Pause),
//                            the recorded, paused and manual values; TryEffective(out value) by Mode.
//   Defaults                 VRChat's default parameters that are not face tracking, with display ranges.
//   Rows                     The Gesture parameters tab's rows, by name: the loaded recording's Gesture/Expression
//                            parameters (FTEmulatorRemap.CategoryOf), ranges widened to what was recorded; else Defaults.
//   Recorded(value)          A recorded value from FTEmulatorPlaybackRouter.
//   SetMode(row, mode)       Pause keeps the value it has now; Manual starts from it.
//   SetManual(row, value)    A typed value (Bool 0/1, Int rounded): the row becomes Manual.
//   Targets(row)             FTEmulatorRemap.Current.Route, else its own name.
//   Write(output)            Each frame (FTEmulator.Tick) while Enabled: each listed row's effective value to its targets, each
//                            target once; the value before the first write is kept and written back when it stops.
//   Clear()                  Every row On with no recorded value (the Snapshots tab's Clear).
//   Stop(output)             Session end: everything written goes back.
