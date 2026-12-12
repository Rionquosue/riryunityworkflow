using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// A full-body track recorded by the companion's Recorder: the headset, controllers and trackers SteamVR reported,
    /// attached to its .mkv as body.fbtrack.json (read out through the ffmpeg on PATH), or that file on its own. Poses are
    /// turned from SteamVR's axes (right-handed, -Z forward) into Unity's. Sample gives a device's pose at any time,
    /// linearly interpolated between the recorded poses on either side. Files are read as untrusted data.
    /// </summary>
    internal sealed class FBTEmulationTrack
    {
        internal const string Format = "RiryTools.FBTrack";
        internal const string AttachmentName = "body.fbtrack.json";
        internal const int MaxDevices = 64;
        internal const int MaxFrames = 2000000;
        // A device missing from more than this many seconds of frames is not interpolated across the gap.
        private const double MaxGap = 0.5;

        internal sealed class Device
        {
            internal string Class;
            internal string Serial;
            internal string Role;
            internal string Type;

            /// <summary>"Headset", "Left controller", "Tracker LHR-1234" and so on.</summary>
            internal string Label
            {
                get
                {
                    string name = Class == "hmd" ? "Headset" : Class == "controller"
                        ? (Role == "left" ? "Left controller" : Role == "right" ? "Right controller" : "Controller")
                        : "Tracker";
                    return string.IsNullOrEmpty(Serial) ? name : name + " " + Serial;
                }
            }
        }

        internal readonly List<Device> Devices = new List<Device>();
        internal double[] Times = new double[0];
        // Per device, per frame.
        internal Vector3[][] Positions;
        internal Quaternion[][] Rotations;
        internal bool[][] Valid;
        internal string Path;
        internal DateTime Written;

        internal double Length
        {
            get { return Times.Length > 0 ? Times[Times.Length - 1] : 0; }
        }

        /// <summary>
        /// The track of the recording at path: an .mkv's attached body.fbtrack.json, or a .json track file. Throws
        /// IOException or InvalidDataException.
        /// </summary>
        internal static FBTEmulationTrack Read(string path)
        {
            string full = FTEmulatorRecordingReader.FullPath(path);
            string temporary = null;
            try
            {
                string json = full;
                if (FTEmulatorRecordingReader.IsMatroska(full))
                    json = temporary = FTEmulatorRecordingReader.ExtractAttachment(full, "m:filename:" + AttachmentName, AttachmentName, "full-body track");
                FBTEmulationTrack track = Parse(json);
                track.Path = full;
                track.Written = File.GetLastWriteTimeUtc(full);
                return track;
            }
            finally
            {
                if (temporary != null)
                {
                    try
                    {
                        Directory.Delete(System.IO.Path.GetDirectoryName(temporary), true);
                    }
                    catch (IOException)
                    {
                    }
                }
            }
        }

        // The Recorder writes the header and "frames":[ on the first line, one frame per line, and the end of the frames with
        // the devices list on the last line; each is parsed on its own, so the file can be larger than one JSON text may be.
        private static FBTEmulationTrack Parse(string path)
        {
            var times = new List<double>();
            var frames = new List<Dictionary<string, object>>();
            List<object> devices = null;
            int number = 0;
            using (var reader = new StreamReader(path))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    number++;
                    string text = line.Trim();
                    if (text.Length == 0) continue;
                    if (number == 1)
                    {
                        Dictionary<string, object> header = Object(text + "]}", path, number);
                        if (FTEmulatorJson.Text(header, "format") != Format) throw new InvalidDataException(path + " is not a full-body track.");
                        if (FTEmulatorJson.Text(header, "axes") != "openvr") throw new InvalidDataException(path + " uses axes this version does not read.");
                        continue;
                    }
                    if (text.StartsWith("]", StringComparison.Ordinal))
                    {
                        Dictionary<string, object> end = Object("{\"frames\":[" + text, path, number);
                        devices = FTEmulatorJson.List(end, "devices");
                        break;
                    }
                    if (text.EndsWith(",", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 1);
                    if (text.StartsWith(",", StringComparison.Ordinal)) text = text.Substring(1);
                    Dictionary<string, object> frame = Object(text, path, number);
                    if (!frame.TryGetValue("t", out object t) || !(t is double time) || time < 0 || double.IsNaN(time) || double.IsInfinity(time))
                        throw new InvalidDataException(path + " line " + number + " has no time.");
                    if (!(frame.TryGetValue("p", out object p) && p is Dictionary<string, object> poses))
                        throw new InvalidDataException(path + " line " + number + " has no poses.");
                    if (times.Count > 0 && time < times[times.Count - 1]) time = times[times.Count - 1];
                    times.Add(time);
                    frames.Add(poses);
                    if (times.Count > MaxFrames) throw new InvalidDataException(path + " holds more than " + MaxFrames + " frames.");
                }
            }
            if (number == 0) throw new InvalidDataException(path + " is empty.");
            if (devices == null) throw new InvalidDataException(path + " has no device list: the recording did not finish.");
            if (devices.Count > MaxDevices) throw new InvalidDataException(path + " lists more than " + MaxDevices + " devices.");

            var track = new FBTEmulationTrack();
            foreach (object item in devices)
            {
                if (!(item is Dictionary<string, object> device)) throw new InvalidDataException(path + " has a damaged device list.");
                track.Devices.Add(new Device
                {
                    Class = FTEmulatorJson.Text(device, "class", ""),
                    Serial = FTEmulatorJson.Text(device, "serial", ""),
                    Role = FTEmulatorJson.Text(device, "role", ""),
                    Type = FTEmulatorJson.Text(device, "type", ""),
                });
            }
            int count = track.Devices.Count;
            track.Times = times.ToArray();
            track.Positions = new Vector3[count][];
            track.Rotations = new Quaternion[count][];
            track.Valid = new bool[count][];
            for (int d = 0; d < count; d++)
            {
                track.Positions[d] = new Vector3[times.Count];
                track.Rotations[d] = new Quaternion[times.Count];
                track.Valid[d] = new bool[times.Count];
            }
            for (int f = 0; f < frames.Count; f++)
            {
                foreach (KeyValuePair<string, object> pose in frames[f])
                {
                    if (!int.TryParse(pose.Key, NumberStyles.None, CultureInfo.InvariantCulture, out int slot) || slot >= count)
                        throw new InvalidDataException(path + " has a pose for a device it does not list.");
                    if (!(pose.Value is List<object> values) || values.Count != 7) throw new InvalidDataException(path + " has a damaged pose.");
                    var n = new float[7];
                    for (int i = 0; i < 7; i++)
                    {
                        if (!(values[i] is double v) || double.IsNaN(v) || double.IsInfinity(v) || Math.Abs(v) > 100000) throw new InvalidDataException(path + " has a damaged pose.");
                        n[i] = (float)v;
                    }
                    var rotation = new Quaternion(-n[3], -n[4], n[5], n[6]);
                    float magnitude = Mathf.Sqrt(rotation.x * rotation.x + rotation.y * rotation.y + rotation.z * rotation.z + rotation.w * rotation.w);
                    if (magnitude < 0.5f) continue;
                    track.Positions[slot][f] = new Vector3(n[0], n[1], -n[2]);
                    track.Rotations[slot][f] = new Quaternion(rotation.x / magnitude, rotation.y / magnitude, rotation.z / magnitude, rotation.w / magnitude);
                    track.Valid[slot][f] = true;
                }
            }
            return track;
        }

        private static Dictionary<string, object> Object(string text, string path, int number)
        {
            if (!FTEmulatorJson.TryParse(text, out object value, out string error) || !(value is Dictionary<string, object> entry))
                throw new InvalidDataException(path + " line " + number + ": " + (error ?? "not a JSON object"));
            return entry;
        }

        /// <summary>
        /// The device's pose at time (seconds on the recording's clock), linear between the recorded poses either side:
        /// positions interpolated linearly, rotations by normalized linear interpolation. Before the first or after the
        /// last pose it holds that pose. False when the device has no pose within MaxGap of time.
        /// </summary>
        internal bool Sample(int device, double time, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            if (device < 0 || device >= Devices.Count || Times.Length == 0) return false;
            bool[] valid = Valid[device];
            int after = Array.BinarySearch(Times, time);
            if (after < 0) after = ~after;
            // Frames at or before time, and the first one after it, each with a pose for this device.
            int before = Math.Min(after, Times.Length - 1);
            while (before >= 0 && (Times[before] > time || !valid[before])) before--;
            int next = Math.Max(before + 1, 0);
            while (next < Times.Length && !valid[next]) next++;
            bool hasBefore = before >= 0 && time - Times[before] <= MaxGap;
            bool hasNext = next < Times.Length && Times[next] - time <= MaxGap;
            if (hasBefore && hasNext && Times[next] > Times[before])
            {
                float u = (float)((time - Times[before]) / (Times[next] - Times[before]));
                position = Vector3.Lerp(Positions[device][before], Positions[device][next], u);
                rotation = Quaternion.Lerp(Rotations[device][before], Rotations[device][next], u);
                return true;
            }
            int held = hasBefore ? before : hasNext ? next : -1;
            if (held < 0) return false;
            position = Positions[device][held];
            rotation = Rotations[device][held];
            return true;
        }
    }
}

// ============================================================================
// GLOSSARY: FBT emulation track
// ============================================================================
//
// FBTEmulationTrack (this file)  The companion Recorder's full-body track.
//   Format / AttachmentName  "RiryTools.FBTrack"; body.fbtrack.json, the .mkv's second attachment.
//   MaxDevices / MaxFrames   64 devices, 2,000,000 frames.
//   Device                   Class (hmd, controller, tracker), Serial, Role (left, right for controllers), Type
//                            (SteamVR's controller type); Label for the window.
//   Read(path)               .mkv: the attachment copied out by ffmpeg (FTEmulatorRecordingReader.ExtractAttachment,
//                            m:filename:body.fbtrack.json) into a temporary folder, deleted after. Else the .json itself.
//                            Parsed a line at a time: header with "frames":[ on line 1 (format, axes "openvr"), one frame
//                            per line ({t, p: {slot: [px, py, pz, qx, qy, qz, qw]}}), the devices list on the line starting
//                            with "]". Poses turned into Unity's axes: position (x, y, -z), rotation (-x, -y, z, w).
//   Sample(device, time, out position, out rotation)  Linear between the device's poses either side (Vector3.Lerp,
//                            Quaternion.Lerp); holds the first or last; false with no pose within 0.5 s.
//   Times / Positions / Rotations / Valid  Per frame, and per device per frame.
//   Path / Written / Length  The file read, its write time, the last frame's time.
