using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The Clean Animation Keys window: the animations to clean, the whitelist,
    /// the keep rules and Clean. Logic is in Editor/AnimatorTools/CleanAnimationKeys.cs.
    /// </summary>
    internal sealed class CleanAnimationKeysWindow : RiryToolUndoWindow
    {
        private const int MaxAnimations = 64;
        private const float AnimationListHeight = 150.0f;
        private const int MaxSuggestions = 8;

        [SerializeField] private List<AnimationClip> animations = new List<AnimationClip>();
        [SerializeField] private List<string> whitelist = new List<string>();
        [SerializeField] private CleanAnimationKeys.Options options = new CleanAnimationKeys.Options();
        [SerializeField] private string search = "";
        [SerializeField] private string summary;
        // The animations Clean went through, saved again after Undo and Redo.
        [SerializeField] private List<AnimationClip> cleaned = new List<AnimationClip>();
        // Preview: what Clean would remove, built only while the foldout is open and cleared by any change made in this window.
        [SerializeField] private bool showPreview;
        [NonSerialized] private List<string> preview;
        [NonSerialized] private int previewCurves;
        private Vector2 previewScroll;
        // Set when opened by Configure in Extract Animation: the options and whitelist are that window's settings.
        [SerializeField] private ImportPresetExtractAnimationWindow extract;
        private Vector2 animationScroll;
        // Where the Animations list was last drawn, for DropSeveral.
        private Rect animationsRect;
        // The open object picker and the row it last set, for Choose.
        private int pickerId;
        // How many animations of the last Add didn't fit.
        private int leftOut;
        private int pickerRow = -1;
        private const string SettingsUndo = "Clean Animation Keys settings";
        // What the options and whitelist belong to, for Undo: Extract Animation's settings in Configure, else this window.
        private UnityEngine.Object SettingsOwner
        {
            get { return extract != null ? (UnityEngine.Object)extract : this; }
        }
        // Scrolls everything above Clean.
        private Vector2 outerScroll;
        private Vector2 whitelistScroll;
        // Every shapekey and bone name keyed in the listed animations, for suggestions.
        private List<string> keyedNames;

        /// <summary>Opens the window and adds the clips that are not listed yet.</summary>
        internal static void Open(IEnumerable<AnimationClip> clips)
        {
            // A Configure window (Extract Animation) and the Main Menu's copy are never reused for this.
            CleanAnimationKeysWindow window = null;
            foreach (CleanAnimationKeysWindow open in Resources.FindObjectsOfTypeAll<CleanAnimationKeysWindow>())
            {
                if (open.extract == null && (open.hideFlags & HideFlags.HideAndDontSave) != HideFlags.HideAndDontSave) window = open;
            }
            if (window == null)
            {
                window = CreateInstance<CleanAnimationKeysWindow>();
                window.titleContent = new GUIContent(CleanAnimationKeys.DisplayName);
                window.minSize = new Vector2(480.0f, 520.0f);
                window.ShowUtility();
                HardLeft(window);
            }
            window.Add(clips);
            window.ShowUtility();
            window.Focus();
        }

        /// <summary>
        /// Opens a separate window for Extract Animation's Configure. Its options and
        /// whitelist are the Extract Animation settings, saved there on every change.
        /// </summary>
        internal static CleanAnimationKeysWindow OpenFor(ImportPresetExtractAnimationWindow owner, string targetName)
        {
            var window = CreateInstance<CleanAnimationKeysWindow>();
            window.titleContent = new GUIContent(CleanAnimationKeys.DisplayName + ": " + targetName);
            window.minSize = new Vector2(480.0f, 520.0f);
            window.extract = owner;
            window.ShowUtility();
            HardLeft(window);
            return window;
        }

        // Opened against the left edge of Unity's main window, clear of the Animation window and the Inspector.
        private static void HardLeft(CleanAnimationKeysWindow window)
        {
            Rect main = EditorGUIUtility.GetMainWindowPosition();
            Vector2 size = window.minSize;
            window.position = new Rect(main.x, main.y + Mathf.Max(0f, (main.height - size.y) / 2f), size.x, size.y);
        }

        internal void Add(IEnumerable<AnimationClip> clips)
        {
            leftOut = 0;
            foreach (AnimationClip clip in clips) Add(clip);
        }

        private void Add(AnimationClip clip)
        {
            if (clip == null || animations.Contains(clip)) return;
            if (animations.Count >= MaxAnimations)
            {
                leftOut++;
                return;
            }
            Undo.RecordObject(this, SettingsUndo);
            animations.Add(clip);
            keyedNames = null;
            preview = null;
        }

        internal void AddToWhitelist(IEnumerable<string> names)
        {
            Undo.RecordObject(SettingsOwner, SettingsUndo);
            foreach (string name in names)
            {
                if (!whitelist.Contains(name)) whitelist.Add(name);
            }
            Changed();
            Repaint();
        }

        internal CleanAnimationKeys.Options Options
        {
            get { return options; }
        }

        internal List<string> Whitelist
        {
            get { return whitelist; }
        }

        /// <summary>Goes up with every change of the whitelist or an option, so the whitelist popup lists again.</summary>
        internal int Revision { get; private set; }

        // The whitelist or an option changed.
        private void Changed()
        {
            Revision++;
            summary = null;
            preview = null;
            if (extract != null) extract.SettingsChanged();
        }

        // A list, whitelist or option put back by Undo or Redo: refresh, and in Configure save the settings again.
        protected override void OnUndoRedo()
        {
            foreach (AnimationClip clip in cleaned)
            {
                if (clip != null) AssetDatabase.SaveAssetIfDirty(clip);
            }
            Revision++;
            keyedNames = null;
            summary = null;
            preview = null;
            if (extract != null) extract.SettingsChanged();
            Repaint();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            AnimationUtility.onCurveWasModified -= OnCurveModified;
            AnimationUtility.onCurveWasModified += OnCurveModified;
        }

        protected override void OnDisable()
        {
            AnimationUtility.onCurveWasModified -= OnCurveModified;
            base.OnDisable();
        }

        // A listed animation was edited elsewhere: Preview and the suggestions are built again.
        private void OnCurveModified(AnimationClip clip, EditorCurveBinding binding, AnimationUtility.CurveModifiedType type)
        {
            if (animations.Contains(clip)) Refresh();
        }

        private void OnProjectChange()
        {
            Refresh();
        }

        private void Refresh()
        {
            Revision++;
            preview = null;
            keyedNames = null;
            Repaint();
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            if (Event.current.type == EventType.Layout && animations.RemoveAll(clip => clip == null) > 0) Refresh();
            if (extract != null)
            {
                options = extract.Settings.CleanOptions;
                whitelist = extract.Settings.Whitelist;
            }
            // Everything above Clean scrolls, so suggestions or a short window never push Clean out of view.
            outerScroll = EditorGUILayout.BeginScrollView(outerScroll);
            EditorGUILayout.Space(6.0f);
            EditorGUILayout.LabelField("Utility for removing blank shapekey curves and static bone curves from animations that " +
                "automatically key every bone and shapekey.", EditorStyles.wordWrappedLabel);

            EditorGUILayout.Space(6.0f);
            EditorGUILayout.LabelField("Animations", EditorStyles.boldLabel);
            DrawAnimations();
            if (leftOut > 0)
                EditorGUILayout.HelpBox(leftOut + " animation(s) were left out: the list holds " + MaxAnimations + ". Clean these first, then add the rest.",
                    MessageType.Warning);

            EditorGUILayout.Space(6.0f);
            EditorGUILayout.LabelField("Whitelist", EditorStyles.boldLabel);
            DrawWhitelist();

            EditorGUILayout.Space(6.0f);
            EditorGUI.BeginChangeCheck();
            options.KeepNonZeroShapekeys = RiryToolGUI.Set(SettingsOwner, SettingsUndo, options.KeepNonZeroShapekeys, EditorGUILayout.ToggleLeft(new GUIContent("Keep non-zero shapekeys",
                "Keep a shapekey curve that has any non-zero key."), options.KeepNonZeroShapekeys));
            options.KeepShapekeyTangentMotion = RiryToolGUI.Set(SettingsOwner, SettingsUndo, options.KeepShapekeyTangentMotion, EditorGUILayout.ToggleLeft(new GUIContent("Keep shapekey tangent motion",
                "Keep a shapekey whose keys are 0 but whose tangents move the value between keys."), options.KeepShapekeyTangentMotion));
            options.KeepMovingBones = RiryToolGUI.Set(SettingsOwner, SettingsUndo, options.KeepMovingBones, EditorGUILayout.ToggleLeft(new GUIContent("Keep moving bones",
                "Keep a bone's translation, rotation or scale when its start and finish differ (3 decimal places)."), options.KeepMovingBones));
            options.KeepBoneMidKeys = RiryToolGUI.Set(SettingsOwner, SettingsUndo, options.KeepBoneMidKeys, EditorGUILayout.ToggleLeft(new GUIContent("Keep bone mid-keys/tangents",
                "Keep a bone's translation, rotation or scale with more than a start and finish key, or whose tangents " +
                "move between matching endpoints."), options.KeepBoneMidKeys));
            if (EditorGUI.EndChangeCheck()) Changed();

            EditorGUILayout.Space(6.0f);
            DrawPreview();
            EditorGUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(summary)) EditorGUILayout.HelpBox(summary, MessageType.Info);
            using (new EditorGUI.DisabledScope(animations.Count == 0))
            {
                if (GUILayout.Button("Clean", GUILayout.Height(28.0f))) { Clean(); RiryToolGUI.ExitAfterModal(); }
            }
            EditorGUILayout.Space(6.0f);
        }

        // The Animations and Preview lists: a quarter of a large window.
        private float ListHeight
        {
            get { return Mathf.Max(AnimationListHeight, position.height * 0.25f); }
        }

        // Each animation's shapekeys and bones Clean would remove, with their curve counts. Nothing is changed.
        private void DrawPreview()
        {
            string title = preview == null ? "Preview" : "Preview (" + previewCurves + " curve(s))";
            showPreview = EditorGUILayout.Foldout(showPreview, title, true);
            if (!showPreview) return;
            if (preview == null) BuildPreview();
            previewScroll = EditorGUILayout.BeginScrollView(previewScroll, EditorStyles.helpBox, GUILayout.Height(ListHeight));
            if (preview.Count == 0) EditorGUILayout.LabelField("Nothing would be removed.", EditorStyles.miniLabel);
            foreach (string line in preview)
                EditorGUILayout.LabelField(new GUIContent(line, line.Trim()), line.StartsWith("    ") ? EditorStyles.miniLabel : EditorStyles.boldLabel, GUILayout.MinWidth(0.0f));
            EditorGUILayout.EndScrollView();
        }

        private void BuildPreview()
        {
            preview = new List<string>();
            previewCurves = 0;
            foreach (AnimationClip clip in animations)
            {
                if (clip == null) continue;
                if (!CleanAnimationKeys.TryValidateEditableClip(clip, out string error))
                {
                    preview.Add(clip.name + ": skipped. " + error);
                    continue;
                }
                List<CleanAnimationKeys.Group> groups = CleanAnimationKeys.Removable(clip, options, whitelist);
                if (groups.Count == 0) continue;
                int curves = 0;
                foreach (CleanAnimationKeys.Group group in groups) curves += group.Bindings.Count;
                previewCurves += curves;
                preview.Add(clip.name + ": " + curves + " curve(s)");
                foreach (CleanAnimationKeys.Group group in groups) preview.Add("    " + group.Label + " (" + group.Bindings.Count + ")");
            }
        }

        // One row per animation plus one empty row to add the next, up to 64; the list scrolls.
        private void DrawAnimations()
        {
            DropSeveral();
            animationScroll = EditorGUILayout.BeginScrollView(animationScroll, EditorStyles.helpBox,
                GUILayout.Height(ListHeight));
            // Each click in the object picker sends this; read before the field uses the event.
            bool picking = Event.current.commandName == "ObjectSelectorUpdated";
            int rows = Math.Min(animations.Count + 1, MaxAnimations);
            for (int i = 0; i < rows; i++)
            {
                AnimationClip current = i < animations.Count ? animations[i] : null;
                using (new EditorGUILayout.HorizontalScope())
                {
                    var chosen = (AnimationClip)EditorGUILayout.ObjectField(current, typeof(AnimationClip), false);
                    if (chosen != current)
                    {
                        Undo.RecordObject(this, SettingsUndo);
                        Choose(i, chosen, picking);
                        keyedNames = null;
                        summary = null;
            preview = null;
                        GUIUtility.ExitGUI();
                    }
                    using (new EditorGUI.DisabledScope(current == null))
                    {
                        if (GUILayout.Button("Whitelist", GUILayout.Width(80.0f)) && current != null)
                            CleanAnimationKeysWhitelistWindow.Open(this, current);
                    }
                }
            }
            EditorGUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint) animationsRect = GUILayoutUtility.GetLastRect();
        }

        // Sets, adds or (null) removes a row's animation. While one picker is open, each click replaces its last choice.
        private void Choose(int row, AnimationClip chosen, bool picking)
        {
            int picker = EditorGUIUtility.GetObjectPickerControlID();
            if (picking && picker == pickerId && pickerRow >= 0 && pickerRow < animations.Count) row = pickerRow;
            if (chosen == null)
            {
                if (row < animations.Count) animations.RemoveAt(row);
                pickerRow = -1;
            }
            else if (!animations.Contains(chosen))
            {
                if (row < animations.Count) animations[row] = chosen;
                else
                {
                    row = animations.Count;
                    animations.Add(chosen);
                }
                pickerRow = picking ? row : -1;
                pickerId = picker;
            }
        }

        // Several animations dropped anywhere on the list are all added; a single one is left to the row it is dropped on.
        private void DropSeveral()
        {
            Event current = Event.current;
            if (current.type != EventType.DragUpdated && current.type != EventType.DragPerform || !animationsRect.Contains(current.mousePosition)) return;
            List<AnimationClip> dragged = DragAndDrop.objectReferences.OfType<AnimationClip>().ToList();
            if (dragged.Count < 2) return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (current.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                Add(dragged);
                summary = null;
            }
            current.Use();
        }

        // A search field with fuzzy suggestions from the listed animations, then the entries.
        private void DrawWhitelist()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                search = EditorGUILayout.TextField(search);
                using (new EditorGUI.DisabledScope(search.Trim().Length == 0))
                {
                    if (GUILayout.Button("Add", GUILayout.Width(80.0f)))
                    {
                        AddToWhitelist(new[] { search.Trim() });
                        search = "";
                        GUI.FocusControl(null);
                    }
                }
            }

            if (search.Trim().Length > 0)
            {
                if (keyedNames == null) keyedNames = KeyedNames();
                foreach (string suggestion in Suggestions(search.Trim()))
                {
                    if (GUILayout.Button(suggestion, EditorStyles.miniButton))
                    {
                        AddToWhitelist(new[] { suggestion });
                        search = "";
                        GUI.FocusControl(null);
                    }
                }
            }

            whitelistScroll = EditorGUILayout.BeginScrollView(whitelistScroll, GUILayout.Height(Mathf.Clamp(whitelist.Count * 22.0f + 4.0f, 26.0f, Mathf.Max(110.0f, position.height * 0.2f))));
            for (int i = 0; i < whitelist.Count; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(new GUIContent(whitelist[i], whitelist[i]), GUILayout.MinWidth(0.0f));
                    if (GUILayout.Button("x", GUILayout.Width(22.0f)))
                    {
                        Undo.RecordObject(SettingsOwner, SettingsUndo);
                        whitelist.RemoveAt(i);
                        Changed();
                        GUIUtility.ExitGUI();
                    }
                }
            }
            EditorGUILayout.EndScrollView();
        }

        private List<string> KeyedNames()
        {
            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (AnimationClip clip in animations)
            {
                if (clip == null) continue;
                foreach (CleanAnimationKeys.Group group in CleanAnimationKeys.Groups(clip)) names.Add(group.Name);
            }
            return new List<string>(names);
        }

        // Names containing the typed letters in order, best first: whole-word start, then substring, then scattered.
        private IEnumerable<string> Suggestions(string typed)
        {
            return FuzzyMatch.Ranked(keyedNames, name => whitelist.Contains(name) ? 0 : FuzzyMatch.Score(name, typed), MaxSuggestions);
        }

        private void Clean()
        {
            int curves = 0, clips = 0, skipped = 0;
            foreach (AnimationClip clip in animations)
            {
                if (clip == null) continue;
                if (!CleanAnimationKeys.TryValidateEditableClip(clip, out _))
                {
                    skipped++;
                    continue;
                }
                int count = 0;
                foreach (CleanAnimationKeys.Group group in CleanAnimationKeys.Removable(clip, options, whitelist)) count += group.Bindings.Count;
                curves += count;
                if (count > 0) clips++;
            }
            if (curves == 0)
            {
                summary = "Nothing to remove." + (skipped > 0 ? " " + skipped + " read-only animation(s) skipped." : "");
                RiryLog.Info(RiryLog.CleanKeys, summary);
                return;
            }
            List<string> packaged = animations.Where(clip => clip != null && CleanAnimationKeys.TryValidateEditableClip(clip, out _))
                .Select(AssetDatabase.GetAssetPath).Where(path => path.StartsWith("Packages/", StringComparison.Ordinal)).ToList();
            // The clips are edited in place, and other controllers may share them.
            if (!EditorUtility.DisplayDialog(CleanAnimationKeys.DisplayName, "Remove " + curves + " curve(s) from " + clips +
                    " animation(s)?" + (skipped > 0 ? " " + skipped + " read-only animation(s) are skipped." : "") + "\n\nThe animations are changed in place, so every controller that uses them changes too. " +
                    "Ctrl+Z undoes it." + (packaged.Count > 0 ? "\n\nThese are in packages:\n" + string.Join("\n", packaged.Take(10)) +
                    (packaged.Count > 10 ? "\nand " + (packaged.Count - 10) + " more" : "") : ""), "Clean", "Cancel"))
            {
                RiryLog.Info(RiryLog.CleanKeys, "Clean was cancelled; nothing removed.");
                return;
            }
            try
            {
                cleaned = cleaned.Union(animations).ToList();
                summary = CleanAnimationKeys.Clean(animations, options, whitelist);
                preview = null;
            }
            catch (InvalidOperationException exception)
            {
                summary = null;
            preview = null;
                EditorUtility.DisplayDialog(CleanAnimationKeys.DisplayName, exception.Message, "OK");
            }
        }
    }
}

// ============================================================================
// GLOSSARY: Clean Animation Keys window
// Menu entries (Tools dropdown and Project right-click) are in Editor/UI/RiryToolsMenuBar.cs and RiryToolsRightClickMenu.cs; the logic is in Editor/AnimatorTools/CleanAnimationKeys.cs.
// ============================================================================
//
// CleanAnimationKeysWindow (this file)
//   animations               List<AnimationClip>  Animations to clean (up to MaxAnimations, 64).
//   whitelist                List<string>    Shapekey and bone names never removed; kept only while the window is open,
//                                            except in Configure, where it is saved with the Extract Animation settings.
//   options                  CleanAnimationKeys.Options  The four keep-rule checkboxes.
//   search                   string          Whitelist search text.
//   summary                  string          Result of the last Clean.
//   cleaned                  List<AnimationClip>  The animations Clean went through; OnUndoRedo saves them again.
//   keyedNames               List<string>    Names keyed in the listed animations, for suggestions.
//   AnimationListHeight      const float     Smallest height of the Animations and Preview lists (150); ListHeight
//                                            is a quarter of a large window.
//   MaxSuggestions           const int       Suggestions shown (8).
//   showPreview / preview / previewCurves  The Preview foldout, its lines and their curve count; null until built.
//   extract                  ImportPresetExtractAnimationWindow  Set for Configure: options and whitelist are its settings.
//   Open(clips)              Opens the window and adds clips (Project selection or Animation window clip).
//   OpenFor(owner, name)     Opens a separate window for Extract Animation's Configure.
//   HardLeft(window)         Places a new window against the left edge of Unity's main window.
//   Add(clips)               Adds clips not listed yet, up to MaxAnimations (recorded for Undo); the window says how many
//                            didn't fit (leftOut).
//   Revision                 Goes up with every change, for the whitelist popup.
//   Changed()                Clears the summary; in Configure, saves the Extract Animation settings.
//   DrawAnimations()         One row per animation with Whitelist, plus an empty row while under 64.
//   Choose(row, chosen, picking)  Sets, adds or removes a row's animation; one picker (pickerId, pickerRow) sets one row.
//   OnCurveModified / OnProjectChange / Refresh  Build Preview, the suggestions and the whitelist popup again.
//   DropSeveral()            Adds every animation of a drag of two or more on the list (animationsRect).
//   DrawPreview() / BuildPreview()  Per animation, what Clean would remove and which are skipped.
//   KeyedNames()             Every shapekey and bone name keyed in the listed animations.
//   DrawWhitelist()          Search field with Add, fuzzy suggestions, entries with x.
//   Suggestions(typed)       Ranks names with FuzzyMatch.Score (Editor/Components/FuzzyMatch.cs): starts with, contains, letters in order.
//   AddToWhitelist(names)    Adds names (from Add, a suggestion, or APPLY).
//   Clean()                  Says so when there is nothing to remove; else asks first (curve and animation counts, animations in packages; clips are edited in place, shared ones included),
//                            then CleanAnimationKeys.Clean, then shows the summary.
//   outerScroll              Everything above the summary and Clean scrolls, so Clean always stays in view.
//   SettingsUndo / SettingsOwner  "Clean Animation Keys settings": Undo of the animation list (this window) and the
//                            whitelist and options (Extract Animation in Configure, else this window); OnUndoRedo
//                            refreshes and, in Configure, saves the settings.
//
