using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Vector2 = UnityEngine.Vector2;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// FTEmulator's recording player. Recordings are made by the companion (VRCFT-FtEmuCompanion), never in Unity: a
    /// .ftrec.jsonl file, or an .mkv with one attached (read out through the ffmpeg on PATH). Each OSC packet, avatar
    /// parameter and viseme in it is fed to the running receiver at its recorded time, scaled by Speed, as if the
    /// tracking app sent it. At the end it stops, or with Loop on (FTEmulatorSettings.Loop) starts again from the
    /// beginning. Expression frames (module recordings) are skipped: the module plays those itself.
    /// Files are read as untrusted data.
    /// </summary>
    internal static class FTEmulatorRecording
    {
        internal const int MaxPackets = 2000000;
        internal static readonly float[] Speeds = { 0.25f, 0.5f, 1f, 1.5f, 2f };


        private static List<FTEmulatorRecordingReader.Packet> packets;
        // Every avatar parameter the recording holds, with its recorded type (Remap target's sources).
        private static readonly SortedDictionary<string, FTEmulatorValueType> recorded = new SortedDictionary<string, FTEmulatorValueType>(StringComparer.Ordinal);
        // Each one's lowest and highest recorded value (x, y), for showing values as 0-100.
        private static readonly Dictionary<string, Vector2> ranges = new Dictionary<string, Vector2>(StringComparer.Ordinal);
        private static readonly List<FTEmulatorOscMessage> decoded = new List<FTEmulatorOscMessage>();
        private static string loadedPath;
        private static DateTime loadedWrite;
        private static int index;
        private static double playhead;
        private static double lastNow = -1;
        private static bool playing;
        private static float speed = 1f;
        // A scrub waiting for the next Advance (seconds), or below 0 for none.
        private static double seekTo = -1;

        internal static bool Loaded
        {
            get { return packets != null; }
        }

        internal static bool Playing
        {
            get { return playing; }
        }

        internal static float Speed
        {
            get { return speed; }
            set { speed = Math.Min(Math.Max(value, 0.05f), 8f); }
        }

        internal static int Skipped { get; private set; }

        /// <summary>The loaded recording's full path, or null.</summary>
        internal static string LoadedPath
        {
            get { return packets != null ? loadedPath : null; }
        }

        /// <summary>Every avatar parameter in the loaded recording (without /avatar/parameters/) and its recorded type.</summary>
        internal static IReadOnlyDictionary<string, FTEmulatorValueType> RecordedParameters
        {
            get { return recorded; }
        }

        /// <summary>The lowest and highest value name has in the loaded recording; false when it has none.</summary>
        internal static bool RecordedRange(string name, out float min, out float max)
        {
            bool found = ranges.TryGetValue(name, out Vector2 range);
            min = range.x;
            max = range.y;
            return found;
        }

        /// <summary>Seconds into the recording (0 when stopped or rewound).</summary>
        internal static double Playhead
        {
            get { return playhead; }
        }

        /// <summary>
        /// The playhead at FTEmulatorClock time now: while playing, moved on by the time since the last Advance, so
        /// something read between ticks (FBT emulation) moves smoothly. The playhead itself is unchanged.
        /// </summary>
        internal static double PlayheadAt(double now)
        {
            if (!playing || lastNow < 0) return playhead;
            return Math.Min(playhead + Math.Max(0, now - lastNow) * speed, Length);
        }

        internal static double Length
        {
            get { return packets != null && packets.Count > 0 ? packets[packets.Count - 1].Time : 0; }
        }

        /// <summary>"name · 12.3 / 60.0 s · n packets", or null when nothing is loaded.</summary>
        internal static string Status
        {
            get
            {
                if (packets == null) return null;
                return Path.GetFileName(loadedPath) + " · " + playhead.ToString("0.0", CultureInfo.InvariantCulture) + " / " +
                    Length.ToString("0.0", CultureInfo.InvariantCulture) + " s · " + packets.Count + " packet(s)" +
                    (Skipped > 0 ? " · " + Skipped + " expression frame(s) skipped" : "");
            }
        }

        /// <summary>Loads path unless it is already loaded and unchanged. Throws IOException or InvalidDataException.</summary>
        internal static void Load(string path)
        {
            path = FTEmulatorRecordingReader.FullPath(path);
            DateTime write = File.GetLastWriteTimeUtc(path);
            if (packets != null && loadedPath == path && loadedWrite == write) return;
            List<FTEmulatorRecordingReader.Packet> read = FTEmulatorRecordingReader.Read(path, out int skipped);
            Unload();
            packets = read;
            Skipped = skipped;
            loadedPath = path;
            loadedWrite = write;
            foreach (FTEmulatorRecordingReader.Packet packet in read)
            {
                decoded.Clear();
                if (!FTEmulatorOscCodec.TryDecode(packet.Data, packet.Data.Length, decoded, out string _)) continue;
                foreach (FTEmulatorOscMessage message in decoded)
                {
                    if (!FTEmulatorOscCodec.TryDecodeParameter(message, out FTEmulatorParameterValue value)) continue;
                    if (!recorded.ContainsKey(value.Name)) recorded.Add(value.Name, value.Type);
                    ranges[value.Name] = ranges.TryGetValue(value.Name, out Vector2 range)
                        ? new Vector2(Math.Min(range.x, value.Value), Math.Max(range.y, value.Value))
                        : new Vector2(value.Value, value.Value);
                }
            }
            FTEmulatorRemap.RecordingChanged();
        }

        /// <summary>
        /// Loads path (when changed) and plays: from the start with rewind, else from the playhead. False with the reason
        /// when the file can't be read.
        /// </summary>
        internal static bool TryPlay(string path, bool rewind, out string problem)
        {
            try
            {
                Load(path);
                if (rewind)
                {
                    playing = false;
                    Rewind();
                }
                Play();
                problem = null;
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidDataException ||
                                              exception is UnauthorizedAccessException || exception is ArgumentException || exception is NotSupportedException)
            {
                problem = exception.Message;
                return false;
            }
        }

        internal static void Unload()
        {
            packets = null;
            loadedPath = null;
            recorded.Clear();
            ranges.Clear();
            playing = false;
            Rewind();
        }

        internal static void Play()
        {
            if (packets == null) return;
            if (index >= packets.Count) Rewind();
            playing = true;
            lastNow = -1;
            RiryLog.Info(RiryLog.FTEmulator, "Playback started: " + Path.GetFileName(loadedPath) + " from " + playhead.ToString("0.0", CultureInfo.InvariantCulture) + " s");
        }

        internal static void Pause()
        {
            if (!playing) return;
            playing = false;
            RiryLog.Info(RiryLog.FTEmulator, "Playback paused at " + playhead.ToString("0.0", CultureInfo.InvariantCulture) + " s");
        }

        /// <summary>Moves the playhead to seconds; the next tick plays every value due by then, playing or paused.</summary>
        internal static void Seek(double seconds)
        {
            if (packets == null) return;
            seekTo = Math.Min(Math.Max(seconds, 0), Length);
            playhead = seekTo;
        }

        /// <summary>Stops and goes back to the start; the recording stays loaded.</summary>
        internal static void Stop()
        {
            if (playing || playhead > 0) RiryLog.Info(RiryLog.FTEmulator, "Playback stopped at " + playhead.ToString("0.0", CultureInfo.InvariantCulture) + " s and rewound");
            playing = false;
            Rewind();
        }

        private static void Rewind()
        {
            seekTo = -1;
            index = 0;
            playhead = 0;
            lastNow = -1;
        }

        /// <summary>
        /// Passes every packet due by the playhead to FTEmulatorPlaybackRouter (Remap target, then face tracking to the
        /// receiver and, with Gesture playback on, the gesture track to the avatar); after the last one playback stops, or
        /// with Loop on starts again.
        /// </summary>
        internal static void Advance(double now, FTEmulatorOscReceiver receiver)
        {
            if (seekTo >= 0 && packets != null && receiver != null)
            {
                // Backwards: from the start again, as values are only sent when they change.
                if (index > 0 && packets[index - 1].Time > seekTo) index = 0;
                while (index < packets.Count && packets[index].Time <= seekTo) FTEmulatorPlaybackRouter.Route(packets[index++].Data, receiver);
                playhead = seekTo;
                seekTo = -1;
                lastNow = playing ? now : -1;
                return;
            }
            if (!playing || packets == null || receiver == null)
            {
                lastNow = -1;
                return;
            }
            if (lastNow >= 0) playhead += Math.Max(0, now - lastNow) * speed;
            lastNow = now;
            while (index < packets.Count && packets[index].Time <= playhead)
            {
                FTEmulatorPlaybackRouter.Route(packets[index++].Data, receiver);
            }
            if (index < packets.Count) return;
            if (FTEmulatorSettings.Loop && packets.Count > 0)
            {
                // Starts again carrying the time past the end, so a loop does not drift.
                index = 0;
                playhead = Length > 0 ? (playhead - Length) % Length : 0;
            }
            else
            {
                playhead = Math.Min(playhead, Length);
                playing = false;
                RiryLog.Info(RiryLog.FTEmulator, "Playback finished: " + Path.GetFileName(loadedPath));
            }
        }

        // ---- Reading ----

        /// <summary>
        /// Reads path exactly as Load does and decodes every packet, without changing what is loaded or playing.
        /// True with a summary, or false with what is wrong.
        /// </summary>
        internal static bool Check(string path, out string report)
        {
            try
            {
                path = FTEmulatorRecordingReader.FullPath(path);
                List<FTEmulatorRecordingReader.Packet> read = FTEmulatorRecordingReader.Read(path, out int skipped);
                var messages = new List<FTEmulatorOscMessage>();
                int parameters = 0;
                for (int i = 0; i < read.Count; i++)
                {
                    messages.Clear();
                    if (!FTEmulatorOscCodec.TryDecode(read[i].Data, read[i].Data.Length, messages, out string error))
                        throw new InvalidDataException("Packet " + (i + 1) + " at " + read[i].Time.ToString("0.000", CultureInfo.InvariantCulture) + " s cannot be decoded: " + error);
                    parameters += messages.Count;
                }
                if (read.Count == 0)
                {
                    report = skipped > 0
                        ? "Nothing to play: it holds only expression frames (a module recording). Play it through the module's playback source instead."
                        : "Nothing to play: the recording has no entries.";
                    return false;
                }
                report = "Valid: " + read.Count + " packet(s), " + parameters + " message(s), " +
                    read[read.Count - 1].Time.ToString("0.0", CultureInfo.InvariantCulture) + " s" +
                    (skipped > 0 ? "; " + skipped + " expression frame(s) will be skipped" : "") + ".";
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidDataException || exception is UnauthorizedAccessException ||
                                              exception is ArgumentException || exception is NotSupportedException)
            {
                report = exception.Message;
                return false;
            }
        }
    }
}

// ============================================================================
// GLOSSARY: FTEmulator recording player
// ============================================================================
//
// FTEmulatorRecording (this file)  Plays the companion's recordings; nothing is recorded in Unity.
//   Load(path)               .ftrec.jsonl, or .mkv (its attachment copied out by ffmpeg on PATH into a temporary folder,
//                            deleted after). Skipped when the same unchanged file is loaded. Header format
//                            "RiryTools.FTRecorder". Entries: "osc" (base64 packet), "param" (i/f/b, sent as
//                            /avatar/parameters/NAME), "viseme"+"voice" (Viseme and Voice); "unified" frames are counted
//                            in Skipped. At most MaxPackets (2,000,000).
//   Check(path, out report)  The same read as Load plus decoding every packet; loaded state untouched. For the window's
//                            Check validity button.
//   Play() / Pause() / Stop()  Stop rewinds; the recording stays loaded. Unload() forgets it.
//   TryPlay(path, rewind, out problem)  Load, Stop when rewind (Autoplay), Play; the read error as problem (Autoplay, Play button).
//   Speed                    Playback rate (Speeds: 0.25, 0.5, 1, 1.5, 2 in the window).
//   Advance(now, receiver)   Called each session tick: moves the playhead by elapsed time × Speed and gives due packets to
//                            FTEmulatorPlaybackRouter.Route (remapped, then to the receiver or the gesture track).
//   RecordedParameters       Every /avatar/parameters/ name in the loaded recording and its type, read at Load; Load
//                            tells FTEmulatorRemap the recording changed. LoadedPath: the loaded file.
//   RecordedRange(name, ...) The lowest and highest value recorded for name (the debug window's 0-100).
//   Seek(seconds)            The Snapshots tab's scrub: the playhead moves at once; the next Advance plays every packet due
//                            by then (from the start when going back), playing or paused.
//   PlayheadAt(now)          The playhead moved on by the time since the last Advance while playing (FBT emulation).
//   Status / Length / Loaded / Playing / Skipped  For the window.
