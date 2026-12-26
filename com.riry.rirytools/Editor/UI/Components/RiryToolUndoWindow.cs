using UnityEditor;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// A tool window that hears Undo and Redo: OnUndoRedo is called after each, from when the window is enabled until
    /// it is disabled. A window with its own OnEnable or OnDisable overrides it and calls the base one.
    /// </summary>
    internal abstract class RiryToolUndoWindow : EditorWindow
    {
        protected virtual void OnEnable()
        {
            Undo.undoRedoPerformed -= UndoRedo;
            Undo.undoRedoPerformed += UndoRedo;
        }

        protected virtual void OnDisable()
        {
            Undo.undoRedoPerformed -= UndoRedo;
        }

        // Nothing while every tool script is stopped: a handler can write files.
        private void UndoRedo()
        {
            if (!StopAllToolScripts.Active) OnUndoRedo();
        }

        /// <summary>After an Undo or Redo.</summary>
        protected abstract void OnUndoRedo();
    }
}

// ============================================================================
// GLOSSARY: Undo-aware tool window
// ============================================================================
//
// RiryToolUndoWindow (this file)
//   OnEnable / OnDisable     Subscribe and unsubscribe UndoRedo to Undo.undoRedoPerformed.
//   UndoRedo()               Calls OnUndoRedo, unless Stop all tool scripts is on.
//   OnUndoRedo()             Implemented by each window: what to refresh after an Undo or Redo.
