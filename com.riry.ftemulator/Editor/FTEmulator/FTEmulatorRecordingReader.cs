using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Reads an FTEmulator recording into timed OSC packets: the path checked, an .mkv's attached recording copied out by
    /// ffmpeg into a temporary folder (deleted afterwards), and every entry parsed as untrusted data. Shared by the player's
    /// Load and Check; playback state stays in FTEmulatorRecording.
    /// </summary>
    internal static class FTEmulatorRecordingReader
    {
        private const string Format = "RiryTools.FTRecorder";
        private const string ParameterPrefix = "/avatar/parameters/";

        /// <summary>One OSC packet and the time (seconds) it is due.</summary>
        internal struct Packet
        {
            internal double Time;
            internal byte[] Data;
        }

        /// <summary>The recording's full path. Throws IOException when it is empty or there is no file there.</summary>
        internal static string FullPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new IOException("Enter the recording's path.");
            path = Path.GetFullPath(path.Trim().Trim('"'));
            if (!File.Exists(path)) throw new FileNotFoundException("No recording at " + path, path);
            return path;
        }

        /// <summary>
        /// The packets of the recording at fullPath (.ftrec.jsonl, or .mkv through ffmpeg), and how many expression frames
        /// were skipped. Throws IOException or InvalidDataException.
        /// </summary>
        internal static List<Packet> Read(string fullPath, out int skipped)
        {
            string temporary = null;
            try
            {
                string jsonl = fullPath;
                if (IsMatroska(fullPath)) jsonl = temporary = ExtractAttachment(fullPath, "t:0", "recording.ftrec.jsonl", "recorded parameters");
                return ReadJsonl(jsonl, out skipped);
            }
            finally
            {
                if (temporary != null) DeleteTemporary(Path.GetDirectoryName(temporary));
            }
        }

        /// <summary>Removes a temporary folder ExtractAttachment made; one that can't be removed is left to the OS.</summary>
        internal static void DeleteTemporary(string folder)
        {
            try
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
            }
        }

        internal static bool IsMatroska(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            {
                var magic = new byte[4];
                return stream.Read(magic, 0, 4) == 4 && magic[0] == 0x1A && magic[1] == 0x45 && magic[2] == 0xDF && magic[3] == 0xA3;
            }
        }

        // ffmpeg copies the .mkv's attachment picked by stream (an ffmpeg stream specifier: t:0 for the first attachment,
        // recording.ftrec.jsonl) into a new temporary folder as name. what names it in the error when there is none. The
        // caller deletes the folder.
        internal static string ExtractAttachment(string mkv, string stream, string name, string what)
        {
            string folder = Path.Combine(Path.GetTempPath(), "RiryTools.FTEmulator." + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string target = Path.Combine(folder, name);
            var start = new ProcessStartInfo("ffmpeg")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true,
            };
            start.Arguments = "-hide_banner -loglevel error -nostdin -y -dump_attachment:" + stream + " " + ProcessArguments.Quote(target) + " -i " + ProcessArguments.Quote(mkv) + " -t 0 -f null -";
            // The folder goes again when nothing could be extracted (no ffmpeg, a timeout, no attachment).
            try
            {
                try
                {
                    using (Process process = Process.Start(start))
                    {
                        process.StandardOutput.ReadToEndAsync();
                        string errors = process.StandardError.ReadToEnd();
                        if (!process.WaitForExit(120000))
                        {
                            process.Kill();
                            throw new IOException("ffmpeg took too long reading " + mkv);
                        }
                        if (!File.Exists(target)) throw new InvalidDataException(mkv + " has no attached " + what + ". " + errors.Trim());
                    }
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    throw new IOException("ffmpeg was not found on PATH: it is needed to read .mkv recordings. Install it from https://ffmpeg.org, or open the .ftrec.jsonl instead.");
                }
            }
            catch
            {
                DeleteTemporary(folder);
                throw;
            }
            return target;
        }

        private static List<Packet> ReadJsonl(string path, out int skipped)
        {
            var result = new List<Packet>();
            skipped = 0;
            int number = 0;
            double last = 0;
            using (var reader = new StreamReader(path))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    number++;
                    if (line.Trim().Length == 0) continue;
                    if (!FTEmulatorJson.TryParse(line, out object value, out string error) || !(value is Dictionary<string, object> entry))
                        throw new InvalidDataException(path + " line " + number + ": " + (error ?? "not a JSON object"));
                    if (number == 1)
                    {
                        if (FTEmulatorJson.Text(entry, "format") != Format) throw new InvalidDataException(path + " is not a FTRecorder recording.");
                        continue;
                    }
                    if (!entry.TryGetValue("t", out object t) || !(t is double time) || time < 0)
                        throw new InvalidDataException(path + " line " + number + " has no time.");
                    if (time < last) time = last;
                    last = time;
                    int before = result.Count;
                    if (entry.TryGetValue("osc", out object osc) && osc is string base64)
                    {
                        byte[] data;
                        try
                        {
                            data = Convert.FromBase64String(base64);
                        }
                        catch (FormatException)
                        {
                            throw new InvalidDataException(path + " line " + number + " has a damaged packet.");
                        }
                        if (data.Length == 0 || data.Length > FTEmulatorOscCodec.MaxPacketLength) throw new InvalidDataException(path + " line " + number + " has a packet of the wrong size.");
                        result.Add(new Packet { Time = time, Data = data });
                    }
                    else if (entry.TryGetValue("param", out object name) && name is string parameter && parameter.Length > 0 && parameter.Length < 256)
                    {
                        object argument = null;
                        if (entry.TryGetValue("f", out object f) && f is double floating) argument = (float)floating;
                        else if (entry.TryGetValue("i", out object i) && i is double whole) argument = (int)whole;
                        else if (entry.TryGetValue("b", out object b) && b is bool flag) argument = flag;
                        if (argument != null) result.Add(new Packet { Time = time, Data = FTEmulatorOscCodec.Encode(ParameterPrefix + parameter, argument) });
                    }
                    else if (entry.TryGetValue("viseme", out object viseme) && viseme is double visemeIndex)
                    {
                        result.Add(new Packet { Time = time, Data = FTEmulatorOscCodec.Encode(ParameterPrefix + "Viseme", (int)visemeIndex) });
                        if (entry.TryGetValue("voice", out object voice) && voice is double loudness)
                            result.Add(new Packet { Time = time, Data = FTEmulatorOscCodec.Encode(ParameterPrefix + "Voice", (float)loudness) });
                    }
                    else if (entry.ContainsKey("unified"))
                    {
                        skipped++;
                    }
                    if (result.Count > FTEmulatorRecording.MaxPackets) throw new InvalidDataException(path + " holds more than " + FTEmulatorRecording.MaxPackets + " packets.");
                    if (result.Count == before) continue;
                }
            }
            if (number == 0) throw new InvalidDataException(path + " is empty.");
            return result;
        }
    }
}

// ============================================================================
// GLOSSARY: FTEmulatorRecordingReader
//   Packet                   Time (s) and the OSC bytes.
//   FullPath(path)           Trimmed, unquoted full path; IOException when empty or missing.
//   Read(fullPath, skipped)  .mkv: ffmpeg copies its attachment to a temporary folder, removed after; then ReadJsonl.
//   IsMatroska(path)         The EBML magic 1A 45 DF A3.
//   ExtractAttachment(mkv, stream, name, what)  ffmpeg -dump_attachment:STREAM into a new temporary folder as name; the
//                            caller deletes the folder. t:0 is the recording; FBT emulation's track is
//                            m:filename:body.fbtrack.json.
//   ReadJsonl                Header format "RiryTools.FTRecorder"; "osc" (base64), "param" (i/f/b as /avatar/parameters/NAME),
//                            "viseme"+"voice"; "unified" frames counted in skipped; at most FTEmulatorRecording.MaxPackets.
// ============================================================================
