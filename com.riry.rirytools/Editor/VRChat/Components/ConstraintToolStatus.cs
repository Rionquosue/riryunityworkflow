using System;

namespace Riry.RiryTools.Editor
{
    /// <summary>The status line of Constraint Tools' Train, Bezier and Insertable prop tabs, put in the Console too.</summary>
    internal static class ConstraintToolStatus
    {
        /// <summary>
        /// Runs an action button and puts the status it sets in the Console too: the window's status line is gone once it
        /// closes, so this traces what the tool did. A status set again, even to the same text, is logged again.
        /// status reads the tab's status and setStatus writes it; tab is the tab's name, which starts the log line.
        /// </summary>
        internal static void Act(Action action, Func<string> status, Action<string> setStatus, string tab)
        {
            // Cleared first, so a message the action sets is logged even when it is the same text as the last one (a
            // refusal clicked twice; literals are one string, so comparing references missed it).
            string before = status();
            setStatus(null);
            string after = null;
            try
            {
                action();
                after = status();
            }
            finally
            {
                // The action set no message (or threw): the last one stays shown, and there is nothing new to log.
                if (status() == null) setStatus(before);
            }
            if (!string.IsNullOrEmpty(after)) RiryLog.Info(RiryLog.ConstraintTool, tab + ": " + after);
        }
    }
}

// ============================================================================
// GLOSSARY: Constraint Tools status
// ============================================================================
//
// ConstraintToolStatus (this file)
//   Act(action, status, tab) Runs the action; when it set a new status, logs "<tab>: <status>".
