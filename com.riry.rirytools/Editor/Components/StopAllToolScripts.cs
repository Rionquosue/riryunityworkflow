using System;
using System.IO;
using UnityEditor;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Stop all tool scripts: an emergency switch that keeps every RiryTools script from running. While it is on, nothing
    /// starts on load (each tool's InitializeOnLoad and editor hooks return at once), importers and save processors pass
    /// files through untouched, every RiryTools window draws only a notice, and every menu entry is greyed out but this
    /// toggle, the Main Menu and Documentation. Saved for this user in this project (UserSettings), so it stays on through
    /// script reloads and restarts until turned off. Turning it on or off asks for a script reload; tools stop or
    /// start with it, so with a compile error or a delayed reload in Play Mode they do so later.
    /// </summary>
    internal static class StopAllToolScripts
    {
        internal const string DisplayName = "Stop all tool scripts";
        private const string Key = "RiryTools.StopAllToolScripts.Enabled";
        private const string StartLoggedKey = "RiryTools.StopAllToolScripts.StartLogged";
        private const string StoppedMessage = "Every RiryTools script is stopped until " + DisplayName +
            " is turned off (Tools > RiryTools > Debug Tools).";

        private static bool read;
        private static bool active;

        /// <summary>True while every RiryTools script is stopped.</summary>
        internal static bool Active
        {
            get
            {
                if (!read)
                {
                    active = ReadFile() ?? EditorUserSettings.GetConfigValue(Key) == "1";
                    read = true;
                }
                return active;
            }
        }

        private static string FilePath
        {
            get { return Path.Combine(RiryToolsPaths.ProjectRoot, "UserSettings", "RiryTools", "StopAllToolScripts.txt"); }
        }

        // What the file says: off when it holds 0, on for anything else, also when it is empty. Null without a file.
        private static bool? ReadFile()
        {
            try
            {
                return File.Exists(FilePath) ? File.ReadAllText(FilePath).Trim() != "0" : (bool?)null;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                RiryLog.Exception(RiryLog.StopAllToolScripts, "Couldn't read " + FilePath, exception);
                return null;
            }
        }

        private static void WriteFile(bool on)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, on ? "1" : "0");
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                RiryLog.Exception(RiryLog.StopAllToolScripts, "Couldn't write " + FilePath, exception);
            }
        }

        // Said once per Unity start, so a stop left on isn't forgotten.
        [InitializeOnLoadMethod]
        private static void LogAtStart()
        {
            if (SessionState.GetBool(StartLoggedKey, false)) return;
            SessionState.SetBool(StartLoggedKey, true);
            if (Active) RiryLog.Warn(RiryLog.StopAllToolScripts, StoppedMessage);
        }

        /// <summary>Turns the stop on or off, logs it and asks for a script reload.</summary>
        internal static void Set(bool on)
        {
            if (on == Active) return;
            EditorUserSettings.SetConfigValue(Key, on ? "1" : "0");
            // Unity writes EditorUserSettings later; the file is there at once, also when Unity crashes.
            WriteFile(on);
            active = on;
            RiryLog.Warn(RiryLog.StopAllToolScripts, on
                ? StoppedMessage
                : "RiryTools scripts run again.");
            EditorUtility.RequestScriptReload();
        }
    }
}

// ============================================================================
// GLOSSARY: Stop all tool scripts
// ============================================================================
//
// StopAllToolScripts (this file)
//   DisplayName              "Stop all tool scripts": menu entry and Main Menu toggle.
//   Active                   Read once per domain from UserSettings ("RiryTools.StopAllToolScripts.Enabled" = "1") or the file; Set changes it at once, before the reload.
//   FilePath / ReadFile()    UserSettings/RiryTools/StopAllToolScripts.txt: written by Set at once, or made by hand when Unity
//                            freezes before its menus. It decides when it is there: 0 is off, anything else, or nothing, on.
//   WriteFile(on)            Writes it; a failure is logged.
//   LogAtStart               The first load after Unity starts (SessionState StartLoggedKey): warns once that the stop is on.
//   Set(on)                  Sets it in the file and in UserSettings (which Unity writes later), logs it, and asks for the script reload with which every tool stops or starts.
