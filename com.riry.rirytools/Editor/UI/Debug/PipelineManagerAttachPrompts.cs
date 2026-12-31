using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Debug Tools > Pipeline Manager Detach / Re-attach as the user runs them: the result dialogs, the progress bar while
    /// VRChat is asked about each avatar ID, and the list of IDs that have to be changed by hand (PipelineManagerAttach).
    /// </summary>
    internal static class PipelineManagerAttachPrompts
    {
        private const string SdkMissing = "The VRChat SDK's Pipeline Manager was not found in this project.";

        internal static void Detach()
        {
            if (!PipelineManagerAttach.SdkPresent)
            {
                RiryLog.Warn(RiryLog.PipelineManager, SdkMissing);
                EditorUtility.DisplayDialog(PipelineManagerAttach.DetachTitle, SdkMissing, "OK");
                return;
            }
            if (FieldMissing(PipelineManagerAttach.DetachTitle)) return;
            List<string> lines = PipelineManagerAttach.Detach();
            if (lines.Count == 0) lines.Add("No attached Pipeline Manager in the open scenes.");
            string message = string.Join("\n\n", lines.Concat(PipelineManagerAttach.LeftOut()));
            List<string> prefabs = PipelineManagerAttach.PrefabsWithIds();
            if (prefabs.Count > 0)
                message += "\n\nThese prefabs hold an ID of their own, which goes along when the scene or the prefab is exported:\n" +
                    PrefabReparentPrompt.Names(prefabs);
            RiryLog.Info(RiryLog.PipelineManager, message);
            EditorUtility.DisplayDialog(PipelineManagerAttach.DetachTitle, message + (!PipelineManagerAttach.Changed ? "" : "\n\nCtrl+Z undoes it.\n\n" +
                "The scene file still holds the IDs until you save the scene, so save before you share or export it.\n\nThe saved IDs stay in this project's UserSettings folder. " +
                "Leave it out when you share the project folder; Re-attach offers to forget them."), "OK");
        }

        // An SDK version that keeps the ID elsewhere: said, instead of finding nothing.
        private static bool FieldMissing(string title)
        {
            if (PipelineManagerAttach.HasIdField()) return false;
            const string missing = "This VRChat SDK's Pipeline Manager keeps its ID in a field RiryTools doesn't know. Nothing was changed.";
            RiryLog.Warn(RiryLog.PipelineManager, missing);
            EditorUtility.DisplayDialog(title, missing, "OK");
            return true;
        }

        internal static async void Reattach()
        {
            if (!PipelineManagerAttach.SdkPresent)
            {
                RiryLog.Warn(RiryLog.PipelineManager, SdkMissing);
                EditorUtility.DisplayDialog(PipelineManagerAttach.ReattachTitle, SdkMissing, "OK");
                return;
            }
            if (FieldMissing(PipelineManagerAttach.ReattachTitle)) return;
            List<PipelineManagerAttach.Check> checks;
            // A script reload would end the wait with its progress bar still up, and Unity would take no clicks.
            EditorApplication.LockReloadAssemblies();
            try
            {
                checks = await PipelineManagerAttach.CheckSaved((done, total) => !EditorUtility.DisplayCancelableProgressBar(
                    PipelineManagerAttach.ReattachTitle, "Checking saved avatar ID " + (done + 1) + " of " + total + " with VRChat", (float)done / total));
            }
            catch (System.OperationCanceledException)
            {
                RiryLog.Info(RiryLog.PipelineManager, "Re-attach cancelled; nothing was changed.");
                return;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                EditorApplication.UnlockReloadAssemblies();
            }
            if (checks == null)
            {
                RiryLog.Info(RiryLog.PipelineManager, "Nothing re-attached: nobody is logged in to the VRChat SDK.");
                EditorUtility.DisplayDialog(PipelineManagerAttach.ReattachTitle,
                    "Log in to the VRChat SDK (VRChat SDK > Show Control Panel), then run Re-attach again: each avatar ID is checked " +
                    "with your account first. Nothing was changed.", "OK");
                return;
            }
            if (checks.Count == 0)
            {
                List<string> others = PipelineManagerAttach.ScenesWithIds();
                string none = "No saved avatar IDs for the open scenes." + (others.Count == 0 ? "" :
                    " IDs are saved per scene file, so a copy of a scene (Save As, duplicate) has none.\n\nIDs are saved for:\n" +
                    PrefabReparentPrompt.Names(others));
                RiryLog.Info(RiryLog.PipelineManager, "Nothing re-attached: " + none);
                EditorUtility.DisplayDialog(PipelineManagerAttach.ReattachTitle, none, "OK");
                return;
            }
            int attached = PipelineManagerAttach.Reattach(checks);
            List<PipelineManagerAttach.Check> invalid = checks.Where(check => check.Problem != null).ToList();
            int already = checks.Count(check => check.AlreadyAttached);
            string message = "Re-attached " + attached + " Pipeline Manager(s)." + (already > 0 ? " " + already + " already had their ID." : "") +
                string.Concat(PipelineManagerAttach.LeftOut().Select(line => "\n\n" + line));
            string logged = message;
            if (invalid.Count > 0)
            {
                logged += " Not re-attached: " + string.Join("; ", invalid.Select(check => check.Entry.Path + " (" + check.Problem + ")")) + ".";
                message += "\n\nThese IDs were not re-attached. " +
                    (invalid.Exists(check => check.Unreachable) ? "Run Re-attach again for those that couldn't be checked. " : "") +
                    (invalid.Exists(check => !check.Unreachable) ? "Change the others by hand in each Pipeline Manager." : "") + "\n\n" +
                    PrefabReparentPrompt.Names(invalid.Select(check => check.Entry.Path + ": " + check.Entry.BlueprintId + " (" + check.Problem +
                        (string.IsNullOrEmpty(check.Detail) ? "" : ": " + check.Detail) + ")")) +
                    "\n\nEvery ID stays saved, so Re-attach can try again." + (invalid.Count > PrefabReparentPrompt.DialogNames ? " The log lists all of them." : "") +
                    (attached > 0 ? " Ctrl+Z undoes it." : "");
            }
            RiryLog.Info(RiryLog.PipelineManager, logged);
            if (invalid.Count > 0)
            {
                EditorUtility.DisplayDialog(PipelineManagerAttach.ReattachTitle, message, "OK");
                return;
            }
            // Escape and closing the dialog count as its second button, so forgetting is asked once more.
            if (EditorUtility.DisplayDialog(PipelineManagerAttach.ReattachTitle, message +
                    "\n\nThe IDs also stay saved in this project's UserSettings folder.", "OK", "Forget Saved IDs") ||
                !EditorUtility.DisplayDialog("Forget the saved avatar IDs?", "This deletes the saved IDs of the open scenes from this project's " +
                    "UserSettings folder. The Pipeline Managers keep their IDs.\n\nCtrl+Z doesn't undo it.", "Forget", "Keep"))
                return;
            RiryLog.Info(RiryLog.PipelineManager, "Deleted " + PipelineManagerAttach.Forget() + " saved avatar ID(s) of the open scenes from UserSettings. " +
                "Ctrl+Z doesn't undo this.");
        }
    }
}

// ============================================================================
// GLOSSARY: PipelineManagerAttachPrompts
//   Detach()                 PipelineManagerAttach.Detach, then a dialog and a log line with what was detached. Without the
//                            SDK, a dialog and a warning.
//   FieldMissing(title)      Says so when the SDK's Pipeline Manager has no blueprintId field.
//   Reattach()               A progress bar with the count and Cancel while PipelineManagerAttach.CheckSaved asks VRChat (script
//                            reloads wait), the log-in message when
//                            nobody is logged in, Reattach, then the IDs to change by hand (path, ID, reason).
//                            The log has the paths and reasons, not the IDs. With nothing left to fix, it offers to forget the saved
//                            IDs (asked twice, PipelineManagerAttach.Forget).
// ============================================================================
