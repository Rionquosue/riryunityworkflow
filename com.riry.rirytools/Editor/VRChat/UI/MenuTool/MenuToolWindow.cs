using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Menu Tools: traces expression menu controls to their sources (descriptor, Modular Avatar, VRCFury), compares the
    /// parameter budget with and without VRCFury's Parameter Compressor (Parameter budget tab), previews the assembled
    /// radial menu in Edit Mode with Gesture Manager's radial, and plans moves that Apply makes through the system that
    /// owns each control (Menu manager tab). Planning only writes the plan JSON; Apply is one undo step.
    /// Opened from Tools > RiryTools > Menu Tools (its own window) or as the Main Menu's Menu Tools tab.
    /// </summary>
    internal sealed class MenuToolWindow : RiryToolUndoWindow, IRiryHostedTool
    {
        internal const string Title = "Menu Tools";
        private static readonly string[] Tabs = { "Parameter budget", "Menu manager", MenuToolUnusedParams.Title };
        internal const float MinWidth = 640f;
        private const float MinHeight = 760f;
        // Gesture Manager's radial is drawn at this size.
        private const float RadialSize = 300f;
        // The target field's object picker lists only Hierarchy objects with a VRC Avatar Descriptor (prefab assets have
        // GameObject as their type, so the Assets tab finds none).
        private const string AvatarFilter = "t:VRCAvatarDescriptor";
        // Width of Unity's picker button at the right end of an object field.
        private const float PickerButton = 19f;
        // The control ID the Assign Menu Icon picker reports to (menu callbacks run outside OnGUI, so no GetControlID).
        private const int IconPicker = 0x52694963;

        [SerializeField] private GameObject target;
        [SerializeField] private int tab;
        // The warning boxes under the radial, collapsed until opened.
        [SerializeField] private bool duplicatesOpen;
        [SerializeField] private bool largeIconsOpen;
        // The Main Menu's copy (CreateHosted): never shown on its own, and its Menu manager tab opens the Menu Tools window.
        [SerializeField] private bool hosted;
        [SerializeField] private Vector2 budgetScroll;
        [SerializeField] private Vector2 planScroll;
        [SerializeField] private Vector2 managerScroll;
        [SerializeField] private Vector2 unusedScroll;
        [SerializeField] private bool showShared = true;
        [SerializeField] private bool showBlocks;
        [SerializeField] private bool showNotes = true;
        [SerializeField] private bool showCompressed;
        [SerializeField] private TreeViewState budgetState = new TreeViewState();
        [SerializeField] private TreeViewState managerState = new TreeViewState();

        [NonSerialized] private MenuToolScan scan;
        // Find Unused Params' result for this scan, made when its tab is first drawn.
        [NonSerialized] private MenuToolUnusedParams.Result unused;
        // Serialized so Ctrl+Z puts a plan change back (ChangePlan records it); savedPlan is the file's content as last read
        // or written, so an undo only writes the file when it changed the plan.
        [SerializeField] private MenuToolPlan plan = new MenuToolPlan();
        [NonSerialized] private string savedPlan = "";
        [NonSerialized] private MenuToolEntry planned;
        [NonSerialized] private List<MenuToolMoveCheck> checks = new List<MenuToolMoveCheck>();
        [NonSerialized] private bool stale = true;
        // A plan change waiting for the next Layout pass (changes mid-event would unbalance the layout).
        [NonSerialized] private bool replan;
        // Rescan: the next Refresh also drops the preview menus and the radial.
        [NonSerialized] private bool rebuild;
        [NonSerialized] private readonly List<KeyValuePair<string, float>> pendingWrites = new List<KeyValuePair<string, float>>();
        [NonSerialized] private MenuToolBudgetTree budgetTree;
        // The target the budget tree was last built for: rescans of the same target keep its rows' collapsed state.
        [NonSerialized] private GameObject budgetTreeFor;
        [NonSerialized] private MenuToolManagerTree managerTree;
        [NonSerialized] private SearchField search;
        [NonSerialized] private IMenuToolRadial radial;
        [NonSerialized] private MenuToolPreviewMenus preview;
        [NonSerialized] private string shownPath = "";
        // The Menu manager's scroll view on screen, from the last Repaint: the radial is only drawn while wholly inside it.
        [NonSerialized] private Rect managerView;
        [NonSerialized] private MenuToolEntry lastClicked;
        // Every parameter write since the window opened or Reset menu state, in order.
        [NonSerialized] private readonly List<MenuToolEntryState.Write> writes = new List<MenuToolEntryState.Write>();
        // The avatar they were made on.
        [NonSerialized] private GameObject writesFor;
        [SerializeField] private bool showWrites;
        [SerializeField] private Vector2 writesScroll;
        // The window it is drawn in: the Main Menu when hosted there, else itself.
        [NonSerialized] private EditorWindow surface;
        // Where this OnGUI's (0, 0) is on screen.
        [NonSerialized] private Vector2 guiOrigin;
        // Whether the last Repaint found the radial fitting and wholly in view; it is only hidden when this turns false.
        [NonSerialized] private bool radialInView;
        // The control ID the open object picker reports to, or 0.
        [NonSerialized] private int pickerId;
        // Assign Menu Icon: the icon picker's control ID (0 when none is open) and the entry path it was opened for.
        [NonSerialized] private int iconPickerId;
        [NonSerialized] private string iconFor = "";
        // The picker once seen focused, and its last choice: its close is also caught from Update, for when its
        // ObjectSelectorClosed event goes to another view.
        [NonSerialized] private EditorWindow iconPickerSeen;
        // Unity's ObjectSelector: whether it was closed with Escape. Still readable on the closed window.
        private static readonly FieldInfo PickerCancelled = typeof(EditorWindow).Assembly.GetType("UnityEditor.ObjectSelector")
            ?.GetField("m_SelectionCancelled", BindingFlags.Instance | BindingFlags.NonPublic);
        [NonSerialized] private Texture2D iconPicked;

        public EditorWindow Surface
        {
            set
            {
                surface = value;
                if (value != null && value != this) hosted = true;
            }
        }

        private EditorWindow Shown
        {
            get { return surface != null ? surface : this; }
        }

        // The object the plan file belongs to: the avatar, or the standalone target.
        private GameObject PlanRoot
        {
            get { return scan != null && scan.Avatar != null ? scan.Avatar.gameObject : target; }
        }

        internal static void Open()
        {
            Open(null, -1);
        }

        // The Hierarchy entry: its own window with the selected object's avatar (or the object) as the target.
        internal static void OpenFromHierarchy(GameObject selected)
        {
            Transform root = selected != null ? AvatarRoot.Of(selected.transform) : null;
            Open(root != null ? root.gameObject : selected, -1);
        }

        /// <summary>The Main Menu's copy: drawn in its Menu Tools tab, never shown on its own.</summary>
        internal static EditorWindow CreateHosted()
        {
            var window = CreateInstance<MenuToolWindow>();
            window.hosted = true;
            return window;
        }

        // Its own window on target (when given) and tab (when not -1). Never the Main Menu's copy: GetWindow could find
        // that one and show it as a second window drawing the same tool.
        private static void Open(GameObject target, int tab)
        {
            MenuToolWindow window = Resources.FindObjectsOfTypeAll<MenuToolWindow>().FirstOrDefault(found => !found.hosted);
            if (window == null)
            {
                window = CreateInstance<MenuToolWindow>();
                window.titleContent = new GUIContent(Title);
            }
            window.minSize = new Vector2(MinWidth, MinHeight);
            window.wantsMouseMove = true;
            if (target != null && target != window.target)
            {
                window.target = target;
                window.MarkStale();
            }
            else if (window.target == null && !window.UseLastAvatar()) window.UseSelection();
            if (tab >= 0) window.tab = tab;
            window.Show();
            window.Focus();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            DisposePreview();
        }

        // An undone or redone plan change (or Apply) is written back to its avatar's plan file.
        protected override void OnUndoRedo()
        {
            if (plan != null && !string.IsNullOrEmpty(plan.Key) && plan.Json != savedPlan)
            {
                plan.Save();
                savedPlan = plan.Json;
            }
            MarkStale();
        }

        // Hosted in the Main Menu and another tab is shown: take the radial off the window.
        public void NotDrawn()
        {
            if (radial != null) radial.Hide();
        }

        private void OnHierarchyChange() { if (!StopAllToolScripts.Active) MarkStale(); }

        private void OnProjectChange() { if (!StopAllToolScripts.Active) MarkStale(); }

        private void MarkStale()
        {
            stale = true;
            Shown.Repaint();
        }

        // The avatar last scanned (by GlobalObjectId, in UserSettings), when it is in an open scene.
        private const string LastAvatarKey = "RiryTools.MenuTool.LastAvatar";

        private bool UseLastAvatar()
        {
            GlobalObjectId id;
            if (!GlobalObjectId.TryParse(EditorUserSettings.GetConfigValue(LastAvatarKey) ?? "", out id)) return false;
            var avatar = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as GameObject;
            if (avatar == null) return false;
            target = RiryToolGUI.Set(this, "Menu Tools target", target, avatar);
            MarkStale();
            return true;
        }

        private void UseSelection()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected == null) return;
            target = RiryToolGUI.Set(this, "Menu Tools target", target, selected);
            MarkStale();
        }

        private void DisposePreview()
        {
            if (radial != null) radial.Dispose();
            radial = null;
            if (preview != null) preview.Dispose();
            preview = null;
        }

        // ---- Scanning and planning ---------------------------------------------------------

        private void Refresh()
        {
            stale = false;
            replan = false;
            if (budgetTree == null) budgetTree = new MenuToolBudgetTree(budgetState);
            if (managerTree == null)
            {
                managerTree = new MenuToolManagerTree(managerState) { Move = AddMove, Clicked = Clicked, ContextMove = MoveToMenu, Rename = PlanRename, Delete = PlanDelete };
                search = new SearchField();
            }
            try
            {
                scan = MenuToolScanner.Scan(target);
                unused = null;
                string avatarId = scan != null && scan.Avatar != null ? MenuToolEntryState.IdOf(scan.Avatar.gameObject) : null;
                if (avatarId != null && EditorUserSettings.GetConfigValue(LastAvatarKey) != avatarId) EditorUserSettings.SetConfigValue(LastAvatarKey, avatarId);
            }
            catch (Exception exception)
            {
                RiryLog.Exception(RiryLog.MenuTool, "Scanning " + target.name, exception, target);
                scan = null;
                return;
            }
            plan = MenuToolPlan.Load(PlanRoot);
            savedPlan = plan.Json;
            // Every row starts open for a new target (or a first build with nothing saved); a rescan keeps what was collapsed.
            bool fresh = target != budgetTreeFor && !(budgetTreeFor == null && budgetState.expandedIDs.Count > 0);
            budgetTree.Set(scan, fresh);
            budgetTreeFor = target;
            Replan();
            // The writes and preview values belong to the avatar they were made on.
            GameObject avatar = PlanRoot;
            if (avatar == writesFor) return;
            writesFor = avatar;
            ResetMenuState();
        }

        private void Replan()
        {
            planned = MenuToolPlanner.Planned(scan, plan, out checks);
            managerTree.Set(planned);
            string path = shownPath;
            MenuToolPreviewMenus fresh = MenuToolPreviewMenus.Build(planned, scan, MenuToolPlanner.Pages(scan, checks));
            // A preview that shows the same is kept (with the new layout's entries), so the radial is not rebuilt.
            bool same = preview != null && preview.Adopt(fresh);
            if (same) fresh.Dispose();
            else
            {
                if (preview != null) preview.Dispose();
                preview = fresh;
            }
            // The Main Menu's copy shows only the Parameter budget, so it never makes a radial.
            bool made = false;
            if (radial == null && MenuToolPreviewMenus.CreateRadial != null && !hosted)
            {
                radial = MenuToolPreviewMenus.CreateRadial();
                radial.Written += OnWritten;
                radial.ContextClicked += OnRadialContext;
                made = true;
            }
            if (radial == null) return;
            if (same && !made)
            {
                if (lastClicked != null) lastClicked = planned.Find(lastClicked.Path);
                return;
            }
            radial.Show(preview.Root, preview.Parameters);
            // Stay in the submenu shown before, when it still exists.
            Navigate(planned.Find(path) ?? planned);
            if (lastClicked != null) lastClicked = planned.Find(lastClicked.Path);
        }

        private void AddDestructiveMove(string from, string to)
        {
            ChangePlan("Plan a destructive move", moves => moves.Add(new MenuToolPlannedMove { From = from, To = to ?? "", Index = -1, Destructive = true }));
        }

        private void AddMove(string from, string to, int index)
        {
            ChangePlan("Plan a move", moves => moves.Add(new MenuToolPlannedMove { From = from, To = to ?? "", Index = index }));
        }

        private void PlanRename(string from, string name)
        {
            ChangePlan("Plan a rename", moves => moves.Add(new MenuToolPlannedMove { From = from, Rename = name }));
        }

        private void PlanDelete(string from)
        {
            ChangePlan("Plan deleting a menu entry", moves => moves.Add(new MenuToolPlannedMove { From = from, Remove = true }));
        }

        /// <summary>
        /// Every plan change: the plan file is read again first (another Menu Tools view may have changed it), the window is
        /// recorded for Undo, the change made and the file written; the layout is rebuilt on the next Layout pass.
        /// </summary>
        private void ChangePlan(string undoName, Action<List<MenuToolPlannedMove>> change)
        {
            plan = MenuToolPlan.Load(PlanRoot);
            Undo.RecordObject(this, "Menu Tools: " + undoName);
            change(plan.Moves);
            plan.Save();
            savedPlan = plan.Json;
            replan = true;
            Shown.Repaint();
        }

        private static bool Same(MenuToolPlannedMove a, MenuToolPlannedMove b)
        {
            return a.From == b.From && a.To == b.To && a.Index == b.Index && a.NewMenu == b.NewMenu && a.NewControl == b.NewControl &&
                a.AssignIcon == b.AssignIcon && a.Remove == b.Remove && a.ToNull == b.ToNull && a.Rename == b.Rename && a.Icon == b.Icon && a.Destructive == b.Destructive;
        }

        // Every submenu of the planned layout, the root first: its path and how menus show it ("Root › A › B").
        private IEnumerable<KeyValuePair<string, string>> Submenus()
        {
            foreach (MenuToolEntry menu in new[] { planned }.Concat(planned.Descendants()).Where(e => e.IsSubMenu))
                yield return new KeyValuePair<string, string>(menu.Path, menu.Parent == null ? "Root" : "Root › " + string.Join(" › ", MenuToolVrcfuryMenu.Split(menu.Path)));
        }

        private void MoveToMenu(MenuToolEntry entry)
        {
            var menu = new GenericMenu();
            AddMoveItems(menu, entry);
            menu.ShowAsContext();
        }

        private void AddMoveItems(GenericMenu menu, MenuToolEntry entry)
        {
            int before = menu.GetItemCount();
            if (planned != entry.Parent)
            {
                menu.AddItem(new GUIContent("Move to…/Top level"), false, () => AddMove(entry.Path, "", -1));
                if (MoveDestinations(planned, entry).Any()) menu.AddSeparator("Move to…/");
            }
            AddMoveSegment(menu, entry, planned, "Move to…/", to => AddMove(entry.Path, to, -1));
            if (menu.GetItemCount() == before) menu.AddDisabledItem(new GUIContent("Move to…/No other submenu"));
            // Always last: VRCFury's Move Menu Item to a blank path.
            string nullPath = entry.Path;
            menu.AddSeparator("Move to…/");
            menu.AddItem(new GUIContent("Move to…/<NULL>"), false, () =>
                ChangePlan("Plan a move to <NULL>", moves => moves.Add(new MenuToolPlannedMove { From = nullPath, ToNull = true })));

            // Destructive Move…: only for items Modular Avatar or VRCFury add, inside their menu root (shown as Root).
            MenuToolEntry root = MenuToolPlanner.MenuRoot(entry, out _);
            if (root == null)
            {
                menu.AddDisabledItem(new GUIContent("Destructive Move…"));
                return;
            }
            before = menu.GetItemCount();
            if (root != entry.Parent)
            {
                string rootPath = root.Path;
                menu.AddItem(new GUIContent("Destructive Move…/Root"), false, () => AddDestructiveMove(entry.Path, rootPath));
                if (MoveDestinations(root, entry).Any()) menu.AddSeparator("Destructive Move…/");
            }
            AddMoveSegment(menu, entry, root, "Destructive Move…/", to => AddDestructiveMove(entry.Path, to));
            if (menu.GetItemCount() == before) menu.AddDisabledItem(new GUIContent("Destructive Move…/No other submenu"));
        }

        // The submenus under a parent that the entry can move into: not itself or anything under it.
        private static IEnumerable<MenuToolEntry> MoveDestinations(MenuToolEntry parent, MenuToolEntry entry)
        {
            return parent.Children.Where(e => e.IsSubMenu && e != entry && !MenuToolScanner.IsUnder(e, entry));
        }

        // One level of Move to…: a submenu with submenus of its own expands, its own name first, then a separator and its
        // submenus; one without is a single item.
        private void AddMoveSegment(GenericMenu menu, MenuToolEntry entry, MenuToolEntry parent, string prefix, Action<string> pick)
        {
            foreach (MenuToolEntry destination in MoveDestinations(parent, entry))
            {
                string name = MenuToolRichText.Plain(destination.Name).Replace("/", "∕");
                string to = destination.Path;
                bool target = destination != entry.Parent;
                if (!MoveDestinations(destination, entry).Any())
                {
                    if (target) menu.AddItem(new GUIContent(prefix + name), false, () => pick(to));
                    continue;
                }
                string segment = prefix + name + "/";
                if (target)
                {
                    menu.AddItem(new GUIContent(segment + name), false, () => pick(to));
                    menu.AddSeparator(segment);
                }
                AddMoveSegment(menu, entry, destination, segment, pick);
            }
        }

        // A right-click on the radial: the list's context menu for the control that slice shows; a greyed entry for a slice
        // that shows none (Back, Quick Actions, a "Next" page).
        private void OnRadialContext(VRCExpressionsMenu.Control control)
        {
            MenuToolEntry entry = null;
            if (control != null && preview != null) preview.EntryOfControl.TryGetValue(control, out entry);
            var menu = new GenericMenu();
            if (entry != null) AddMoveItems(menu, entry);
            else menu.AddDisabledItem(new GUIContent("Move to… (not a menu control)"));
            // New items go in the right-clicked submenu, or the page it is on.
            string into = entry != null && entry.IsSubMenu ? entry.Path : shownPath;
            // Change order: the submenu the right-clicked control is in, or the page shown.
            MenuToolEntry ordered = entry != null && entry.Parent != null ? entry.Parent : planned != null ? planned.Find(shownPath) : null;
            bool vrcfury = scan != null && MenuToolPlanner.Pages(scan, checks);
            menu.AddSeparator("");
            if (ordered != null && ordered.Children.Count > 1)
                menu.AddItem(new GUIContent(MenuToolChangeOrderWindow.Title + "…"), false, () => OpenChangeOrder(ordered, vrcfury, false));
            else menu.AddDisabledItem(new GUIContent(MenuToolChangeOrderWindow.Title + "…"));
            if (ordered != null && ordered.Children.Count(child => MenuToolChangeOrder.CanMove(child, true)) > 1)
                menu.AddItem(new GUIContent(MenuToolChangeOrderWindow.DestructiveTitle + "…"), false, () => OpenChangeOrder(ordered, vrcfury, true));
            else menu.AddDisabledItem(new GUIContent(MenuToolChangeOrderWindow.DestructiveTitle + "…"));
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Add New Control…"), false, () => AddControl(into));
            menu.AddItem(new GUIContent("Add Submenu…"), false, () => AddMenu(into));
            if (entry != null && !entry.Generated)
            {
                string path = entry.Path;
                menu.AddItem(new GUIContent("Assign Menu Icon"), false, () =>
                {
                    iconFor = path;
                    iconPickerId = IconPicker;
                    iconPickerSeen = null;
                    iconPicked = entry.Icon;
                    EditorGUIUtility.ShowObjectPicker<Texture2D>(entry.Icon, false, "", iconPickerId);
                });
            }
            else menu.AddDisabledItem(new GUIContent("Assign Menu Icon"));
            if (entry != null && !entry.Generated)
            {
                string path = entry.Path;
                MenuToolEntry renaming = entry;
                menu.AddItem(new GUIContent("Rename Menu Entry"), false, () =>
                {
                    if (managerTree != null) managerTree.BeginRename(renaming);
                });
                menu.AddItem(new GUIContent("Delete Menu Entry"), false, () => PlanDelete(path));
            }
            else
            {
                menu.AddDisabledItem(new GUIContent("Rename Menu Entry"));
                menu.AddDisabledItem(new GUIContent("Delete Menu Entry"));
            }
            menu.ShowAsContext();
        }

        // Change order: the popup's moves are planned as one plan change (one Ctrl+Z).
        private void OpenChangeOrder(MenuToolEntry ordered, bool vrcfury, bool destructive)
        {
            MenuToolChangeOrderWindow.Open(ordered, vrcfury, destructive, moves =>
                ChangePlan(destructive ? "Plan a destructive order" : "Plan an order", planMoves => planMoves.AddRange(moves)));
        }

        // Assign Menu Icon: the object picker's choice, when it closes, is planned for the entry it was opened on.
        private void PickedIcon()
        {
            Event current = Event.current;
            if (iconPickerId == 0 || current.type != EventType.ExecuteCommand || EditorGUIUtility.GetObjectPickerControlID() != iconPickerId) return;
            // Escape sends "canceled" before "closed".
            if (current.commandName == "ObjectSelectorCanceled") ForgetIconPicker();
            else if (current.commandName == "ObjectSelectorClosed") PlanIcon(EditorGUIUtility.GetObjectPickerObject() as Texture2D);
        }

        // The picker's close seen from Update: it was focused and no longer is.
        private void Update()
        {
            if (StopAllToolScripts.Active) return;
            if (iconPickerId == 0) return;
            bool open = focusedWindow != null && focusedWindow.GetType().Name == "ObjectSelector";
            if (open)
            {
                iconPickerSeen = focusedWindow;
                if (EditorGUIUtility.GetObjectPickerControlID() == iconPickerId) iconPicked = EditorGUIUtility.GetObjectPickerObject() as Texture2D;
                return;
            }
            if (ReferenceEquals(iconPickerSeen, null)) return;
            if (PickerCancelled != null && (bool)PickerCancelled.GetValue(iconPickerSeen)) ForgetIconPicker();
            else PlanIcon(iconPicked);
        }

        private void ForgetIconPicker()
        {
            iconPickerId = 0;
            iconPickerSeen = null;
        }

        private void PlanIcon(Texture2D texture)
        {
            ForgetIconPicker();
            MenuToolEntry entry = planned != null ? planned.Find(iconFor) : null;
            if (entry == null || entry.Icon == texture) return;
            // None: no icon.
            string guid = texture != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(texture)) : "";
            string path = iconFor;
            ChangePlan("Plan a menu icon", moves => moves.Add(new MenuToolPlannedMove { From = path, AssignIcon = true, Icon = guid }));
        }

        // Add New Control: the dialog asks for the control's fields and its parent (into chosen first).
        private void AddControl(string into)
        {
            string[] names = scan != null ? scan.Params.Keys.OrderBy(n => n, StringComparer.Ordinal).ToArray() : new string[0];
            MenuToolAddMenuDialog.OpenControl(Submenus().ToList(), into, names, made =>
                ChangePlan("Plan a new control", moves => moves.Add(new MenuToolPlannedMove
                {
                    To = made.Parent, NewControl = made.Name, ControlType = (int)made.Type, Parameter = made.Parameter, Value = made.Value,
                    Icon = made.Icon != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(made.Icon)) : ""
                })));
        }

        // Add menu: the dialog asks for the name and the parent submenu (the one shown in the radial at first).
        private void AddMenu(string into = null)
        {
            MenuToolAddMenuDialog.Open(Submenus().ToList(), into ?? shownPath, (name, parent) =>
                ChangePlan("Plan a new menu", moves => moves.Add(new MenuToolPlannedMove { To = parent, NewMenu = name })));
            RiryToolGUI.ExitAfterModal();
        }

        // ---- GUI ---------------------------------------------------------------------------------

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            guiOrigin = GUIUtility.GUIToScreenPoint(Vector2.zero);
            PickedIcon();
            DrawWindow();
        }

        private void DrawWindow()
        {
            if (Shown == this)
            {
                wantsMouseMove = true;
                GUILayout.Space(RiryToolsMainMenu.TopMargin);
            }
            DrawHeader();
            if (target == null)
            {
                if (radial != null) radial.Hide();
                EditorGUILayout.HelpBox("Choose an avatar, a prefab, or an object inside an avatar (Use selection takes the selected one).", MessageType.Info);
                return;
            }
            if (Event.current.type == EventType.Layout)
            {
                if (stale)
                {
                    if (rebuild) DisposePreview();
                    rebuild = false;
                    Refresh();
                }
                else if (replan && scan != null)
                {
                    replan = false;
                    Replan();
                }
                ApplyWrites();
            }
            if (scan == null)
            {
                if (radial != null) radial.Hide();
                EditorGUILayout.HelpBox("The scan failed; see the Console.", MessageType.Error);
                return;
            }
            EditorGUILayout.Space(4f);
            int chosen = RiryToolsMainMenu.TabStrip(Shown, hosted && tab == 1 ? 0 : tab, Tabs, 0f, RiryToolsMainMenu.SubTabs);
            if (hosted && chosen == 1)
            {
                // In the Main Menu, the Menu manager opens in the Menu Tools window, on the same target; Parameter budget and
                // Find Unused Params are drawn here.
                GameObject on = target;
                EditorApplication.delayCall += () => Open(on, 1);
            }
            else if (chosen != tab) tab = RiryToolGUI.Set(this, "Menu Tools tab", tab, chosen);
            if (hosted && tab == 1) tab = 0;
            EditorGUILayout.Space(4f);
            if (tab == 1) DrawManager();
            else
            {
                if (radial != null) radial.Hide();
                if (tab == 2) DrawUnused();
                else DrawBudget();
            }
        }

        private void DrawHeader()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                Rect field = EditorGUILayout.GetControlRect(true, EditorGUIUtility.singleLineHeight);
                int id = GUIUtility.GetControlID(FocusType.Passive);
                // The picker button opens a picker of Hierarchy objects with a VRC Avatar Descriptor instead of every GameObject.
                var button = new Rect(field.xMax - PickerButton, field.y, PickerButton, field.height);
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && button.Contains(Event.current.mousePosition))
                {
                    pickerId = id;
                    EditorGUIUtility.ShowObjectPicker<GameObject>(target, true, AvatarFilter, id);
                    Event.current.Use();
                }
                if (Event.current.type == EventType.ExecuteCommand && Event.current.commandName == "ObjectSelectorClosed" && pickerId != 0 &&
                    EditorGUIUtility.GetObjectPickerControlID() == pickerId)
                {
                    pickerId = 0;
                    var chosen = EditorGUIUtility.GetObjectPickerObject() as GameObject;
                    if (chosen != null && chosen != target)
                    {
                        target = RiryToolGUI.Set(this, "Menu Tools target", target, chosen);
                        MarkStale();
                    }
                }
                var picked = (GameObject)EditorGUI.ObjectField(field, new GUIContent("Avatar or prefab",
                    "A prefab asset, an object in Prefab Mode or in the Hierarchy. Inside an avatar, the avatar is assembled and the object filters the budget. " +
                    "The picker lists Hierarchy objects with a VRC Avatar Descriptor."),
                    target, typeof(GameObject), true);
                if (picked != target)
                {
                    target = RiryToolGUI.Set(this, "Menu Tools target", target, picked);
                    MarkStale();
                }
                if (GUILayout.Button("Use selection", GUILayout.Width(100f))) UseSelection();
                if (GUILayout.Button(new GUIContent("Rescan", "Read the avatar again and rebuild the preview and radial."), GUILayout.Width(70f)))
                {
                    // A full rebuild on the next Layout: the preview menus and the radial are made again, not kept when they look the same.
                    rebuild = true;
                    MarkStale();
                }
            }
        }

        // ---- Find Unused Params ------------------------------------------------------------------

        private void DrawUnused()
        {
            if (scan.Avatar == null)
            {
                EditorGUILayout.HelpBox(MenuToolUnusedParams.Title + " needs an avatar with a VRC Avatar Descriptor.", MessageType.Info);
                return;
            }
            if (unused == null) unused = MenuToolUnusedParamsScan.Find(scan);
            unusedScroll = EditorGUILayout.BeginScrollView(unusedScroll);
            EditorGUILayout.HelpBox("Unused: no menu control uses it, and no layer of a controller this avatar uses reads or drives it (conditions, " +
                "blend trees, state parameters, Parameter Drivers, Animator Play Audio) and no VRCFury Toggle has it as its global parameter. Parameters VRCFury and Modular Avatar declare on their components are not listed.",
                MessageType.None);
            foreach (string note in unused.Notes) EditorGUILayout.HelpBox(note, MessageType.Warning);
            EditorGUILayout.LabelField("Expression Parameters (" + unused.Expressions.Count + " unused)", EditorStyles.boldLabel);
            foreach (MenuToolUnusedParams.Expression expression in unused.Expressions)
            {
                VRCExpressionParameters.Parameter parameter = expression.Parameter;
                string text = parameter.name + "  —  " + parameter.valueType + (parameter.networkSynced ? ", synced" : ", local") + "  (" + expression.Asset.name + ")";
                if (UnusedRow(text, expression.Asset)) RemoveUnused(new[] { expression }, new MenuToolUnusedParams.AnimatorParameter[0]);
            }
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Animator parameters (" + unused.Animator.Count + " unused)", EditorStyles.boldLabel);
            foreach (MenuToolUnusedParams.AnimatorParameter parameter in unused.Animator)
            {
                string name = parameter.Final == parameter.Name ? parameter.Name : parameter.Final + " (" + parameter.Name + " in the controller)";
                if (UnusedRow(name + "  —  " + parameter.Type + "  (" + parameter.Label + ")", parameter.Controller))
                    RemoveUnused(new MenuToolUnusedParams.Expression[0], new[] { parameter });
            }
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Type mismatches (" + unused.Mismatches.Count + ")", EditorStyles.boldLabel);
            if (unused.Mismatches.Count > 0)
                EditorGUILayout.HelpBox("The animator's type differs from the Expression Parameter's; VRChat converts the value. Listed only.", MessageType.None);
            foreach (MenuToolUnusedParams.Mismatch mismatch in unused.Mismatches)
            {
                EditorGUILayout.LabelField(new GUIContent(mismatch.Name + "  —  " + mismatch.Declared + " declared, " + mismatch.Animator + " in the animator  (" + mismatch.Label + ")",
                    mismatch.Label), EditorStyles.wordWrappedLabel);
            }
            EditorGUILayout.EndScrollView();
            int count = unused.Expressions.Count + unused.Animator.Count;
            using (new EditorGUI.DisabledScope(count == 0))
            {
                if (GUILayout.Button("Remove all unused (" + count + ")", GUILayout.Height(28f))) RemoveAllUnused(count);
            }
        }

        // A row with Select (pings where it is) and Remove; true when Remove was clicked.
        private static bool UnusedRow(string text, UnityEngine.Object where)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(new GUIContent(text, text), GUILayout.MinWidth(0f));
                if (GUILayout.Button("Select", GUILayout.Width(60f))) EditorGUIUtility.PingObject(where);
                return GUILayout.Button("Remove", GUILayout.Width(70f));
            }
        }

        private void RemoveAllUnused(int count)
        {
            if (EditorUtility.DisplayDialog(MenuToolUnusedParams.Title, "Remove " + count + " unused parameter(s) from " + scan.Avatar.name +
                    "'s Expression Parameters and animator controllers?\n\nEverything else that uses these assets loses them too. One Ctrl+Z brings them back.", "Remove", "Cancel"))
                RemoveUnused(unused.Expressions, unused.Animator);
            RiryLog.Info(RiryLog.MenuTool, "Remove all unused: cancelled.");
            RiryToolGUI.ExitAfterModal();
        }

        // One Undo step; the scan is made again on the next Layout.
        private void RemoveUnused(IEnumerable<MenuToolUnusedParams.Expression> expressions, IEnumerable<MenuToolUnusedParams.AnimatorParameter> parameters)
        {
            List<string> removed = MenuToolUnusedParamsApply.Remove(expressions.ToList(), parameters.ToList());
            if (removed.Count > 0) RiryLog.Info(RiryLog.MenuTool, "Removed " + removed.Count + " unused parameter(s):\n" + string.Join("\n", removed));
            unused = null;
            MarkStale();
            GUIUtility.ExitGUI();
        }

        // ---- Parameter budget --------------------------------------------------------------------

        private void DrawBudget()
        {
            budgetScroll = EditorGUILayout.BeginScrollView(budgetScroll);
            if (scan.Standalone) EditorGUILayout.HelpBox("No avatar descriptor: these are this object's own contributions. Where they appear and what they cost depend on the avatar it is added to.", MessageType.Info);
            DrawSummary();
            EditorGUILayout.Space(6f);
            Rect rect = GUILayoutUtility.GetRect(0f, 100000f, budgetTree.totalHeight, budgetTree.totalHeight);
            budgetTree.OnGUI(rect);
            EditorGUILayout.LabelField("Double-click a row to select its source.", EditorStyles.centeredGreyMiniLabel);
            DrawShared();
            DrawBlocks();
            DrawNotes();
            EditorGUILayout.EndScrollView();
        }

        private void DrawSummary()
        {
            MenuToolBudget.Result shown = MenuToolBudget.Estimate(scan);
            EditorGUILayout.LabelField("Compression comparison: Estimated", EditorStyles.boldLabel);
            if (!scan.VrcfuryInstalled) EditorGUILayout.HelpBox("VRCFury is not installed, so the compressor column is an estimate of what VRCFury's Parameter Compressor would do.", MessageType.None);
            Row("", "Compression off", "Compression on", "Change", true);
            Row("Custom parameters", shown.Off.Total, shown.On.Total, "of " + MenuToolBudgetCount.MaxParameters);
            Row("Synced", shown.Off.Synced, shown.On.Synced, "");
            Row("Local", shown.Off.Local, shown.On.Local, "");
            Row("Synced bits", shown.Off.Bits, shown.On.Bits, "of " + MenuToolBudgetCount.MaxBits);
            Row("Bits left", shown.Off.BitsLeft, shown.On.BitsLeft, "");
            Row("Parameters left", shown.Off.ParametersLeft, shown.On.ParametersLeft, "");
            if (shown.Note.Length > 0) EditorGUILayout.HelpBox(shown.Note, MessageType.Warning);
            EditorGUILayout.LabelField("Target VRCFury test copy for exact numbers", EditorStyles.miniLabel);
            if (shown.Compressed.Count > 0)
            {
                showCompressed = EditorGUILayout.Foldout(showCompressed, "Would be compressed" + " (" + shown.Compressed.Count + ")", true);
                if (showCompressed) EditorGUILayout.LabelField(string.Join(", ", shown.Compressed), EditorStyles.wordWrappedMiniLabel);
            }
        }

        private static void Row(string name, int off, int on, string note)
        {
            int change = on - off;
            Row(name, off.ToString(CultureInfo.InvariantCulture), on.ToString(CultureInfo.InvariantCulture),
                (change > 0 ? "+" : "") + change + (note.Length > 0 ? "  (" + note + ")" : ""), false);
        }

        private static void Row(string name, string off, string on, string change, bool header)
        {
            GUIStyle style = header ? EditorStyles.miniBoldLabel : EditorStyles.label;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(name, style, GUILayout.Width(150f));
                EditorGUILayout.LabelField(off, style, GUILayout.Width(110f));
                EditorGUILayout.LabelField(on, style, GUILayout.Width(110f));
                EditorGUILayout.LabelField(change, style, GUILayout.MinWidth(0f));
            }
        }

        private void DrawShared()
        {
            List<MenuToolParamEntry> shared = scan.Params.Values.Where(p => p.Blocks.Count > 1 || p.TypeConflict).OrderBy(p => p.Name).ToList();
            showShared = EditorGUILayout.Foldout(showShared, "Shared parameters (" + shared.Count + ", each counted once)", true);
            if (!showShared) return;
            foreach (MenuToolParamEntry param in shared)
            {
                string types = param.TypeConflict ? string.Join(" / ", param.DeclaredTypes) + " (types differ)" : param.Type.ToString();
                var content = new GUIContent(param.Name + ": " + types + (param.Synced ? ", " + param.Bits + " bits" : ", local") + "  —  " + string.Join(", ", param.Blocks));
                using (new EditorGUILayout.HorizontalScope())
                {
                    Color before = GUI.color;
                    if (param.TypeConflict) GUI.color = new Color(1f, 0.55f, 0.55f);
                    EditorGUILayout.LabelField(content, EditorStyles.wordWrappedLabel, GUILayout.MinWidth(0f));
                    GUI.color = before;
                    if (param.Sources.Count > 0 && GUILayout.Button("Select", GUILayout.Width(60f))) Select(param.Sources[0]);
                }
            }
        }

        private void DrawBlocks()
        {
            showBlocks = EditorGUILayout.Foldout(showBlocks, "Content blocks (" + scan.Blocks.Count + ")", true);
            if (!showBlocks) return;
            List<MenuToolEntry> all = scan.Root.Descendants().ToList();
            foreach (string block in scan.Blocks)
            {
                EditorGUILayout.LabelField(block, EditorStyles.boldLabel);
                foreach (MenuToolEntry entry in all.Where(e => e.Block == block && !e.IsSubMenu && scan.InFilter(e.Source)))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        string bindings = entry.Parameters().Any() ? string.Join(", ", entry.Parameters()) : "no parameter";
                        EditorGUILayout.LabelField(new GUIContent(entry.Path + "  —  " + bindings + (entry.Estimated ? " (estimated)" : ""),
                            entry.Source != null ? entry.Source.name : ""), GUILayout.MinWidth(0f));
                        using (new EditorGUI.DisabledScope(entry.Source == null))
                        {
                            if (GUILayout.Button("Select", GUILayout.Width(60f))) Select(entry.Source);
                        }
                    }
                }
            }
        }

        // Controls sharing a name in one submenu, and icons over the SDK's 256 px, with the menu_icon preset to fix them.
        private void DrawMenuChecks()
        {
            if (scan.Duplicates.Count > 0)
            {
                // A collapsible box: each submenu and name, with a link per menu or prefab asset it comes from.
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    var title = new GUIContent(" Controls with the same name in one submenu (" + scan.Duplicates.Count + ")",
                        EditorGUIUtility.IconContent("console.warnicon.sml").image);
                    duplicatesOpen = EditorGUILayout.Foldout(duplicatesOpen, title, true);
                    if (duplicatesOpen)
                    {
                        foreach (MenuToolDuplicate duplicate in scan.Duplicates)
                        {
                            EditorGUILayout.LabelField(duplicate.Label, EditorStyles.wordWrappedLabel);
                            using (new EditorGUI.IndentLevelScope())
                            {
                                foreach (UnityEngine.Object asset in duplicate.Assets)
                                {
                                    using (new EditorGUILayout.HorizontalScope())
                                    {
                                        GUILayout.Space(EditorGUI.indentLevel * 15f);
                                        if (EditorGUILayout.LinkButton(new GUIContent(asset.name, "Select " + AssetDatabase.GetAssetPath(asset) +
                                                " in the Project window."))) SelectInProject(asset);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            if (scan.LargeIcons.Count == 0) return;
            // The same kind of collapsible box: the icons, and the button that fixes them.
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                var title = new GUIContent(" Icons over " + MenuToolIconPreset.MaxSize + " px, which the VRChat SDK won't upload (" + scan.LargeIcons.Count + ")",
                    EditorGUIUtility.IconContent("console.warnicon.sml").image);
                largeIconsOpen = EditorGUILayout.Foldout(largeIconsOpen, title, true);
                if (largeIconsOpen)
                {
                    EditorGUILayout.LabelField(string.Join("\n", scan.LargeIcons.Select(t => t.name + " (" + t.width + "x" + t.height + ")")),
                        EditorStyles.wordWrappedLabel);
                    if (GUILayout.Button(new GUIContent("Apply " + MenuToolIconPreset.PresetName, "Sets these icons' max size to " + MenuToolIconPreset.MaxSize +
                            " with the " + MenuToolIconPreset.PresetName + " import preset in the Import Presets folder (made the first time)."),
                            GUILayout.Width(130f)))
                        ApplyIconPreset();
                }
            }
        }

        private void ApplyIconPreset()
        {
            if (!EditorUtility.DisplayDialog(Title, "Set the max size of " + scan.LargeIcons.Count + " icon(s) to " + MenuToolIconPreset.MaxSize + " with the " +
                    MenuToolIconPreset.PresetName + " import preset and reimport them?\n\nThis changes their import settings; Ctrl+Z can't undo it.", "Apply", "Cancel"))
            {
                RiryLog.Info(RiryLog.MenuTool, "Apply " + MenuToolIconPreset.PresetName + ": cancelled.");
                RiryToolGUI.ExitAfterModal();
                return;
            }
            try
            {
                List<string> changed = MenuToolIconPreset.Apply(scan.LargeIcons);
                RiryLog.Info(RiryLog.MenuTool, "Set the max size of " + changed.Count + " icon(s) to " + MenuToolIconPreset.MaxSize + " with " +
                    MenuToolIconPreset.PresetPath + ":\n" + string.Join("\n", changed));
            }
            catch (Exception exception)
            {
                RiryLog.Exception(RiryLog.MenuTool, "Applying " + MenuToolIconPreset.PresetName + " failed", exception);
            }
            rebuild = true;
            MarkStale();
            RiryToolGUI.ExitAfterModal();
        }

        private void DrawNotes()
        {
            showNotes = EditorGUILayout.Foldout(showNotes, "Notes (" + scan.Notes.Count + ")", true);
            if (!showNotes) return;
            foreach (string note in scan.Notes) EditorGUILayout.HelpBox(note, MessageType.None);
        }

        private static void SelectInProject(UnityEngine.Object asset)
        {
            if (asset == null) return;
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        private static void Select(UnityEngine.Object source)
        {
            if (source == null) return;
            Selection.activeObject = source;
            EditorGUIUtility.PingObject(source);
        }

        // ---- Menu manager -----------------------------------------------------------------------

        private void DrawManager()
        {
            if (Event.current.type == EventType.MouseMove || Event.current.type == EventType.MouseDrag) Shown.Repaint();
            if (Shown.position.width < MinWidth)
                EditorGUILayout.HelpBox("The Menu manager needs a window at least " + MinWidth + " px wide.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                // With the buttons' margins, so the row is as high as they are.
                managerTree.searchString = search.OnGUI(GUILayoutUtility.GetRect(100f, 10000f, 18f, 18f, GUI.skin.button), managerTree.searchString);
                using (new EditorGUI.DisabledScope(plan.Moves.Count == 0))
                {
                    if (GUILayout.Button("Discard plan", GUILayout.Width(90f))) Discard();
                }
                if (GUILayout.Button(new GUIContent("Add menu", "Plans a new, empty submenu: its name and the submenu it goes in."), GUILayout.Width(80f))) AddMenu();
                using (new EditorGUI.DisabledScope(plan.Moves.Count == 0 || checks.Any(c => !c.Ok) || EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button(new GUIContent("Apply", "Makes the planned moves in their sources, as one undo step. Not in Play Mode, where they would be lost."), GUILayout.Width(70f))) ApplyPlan();
                }
            }
            float treeHeight = Mathf.Clamp(Shown.position.height * 0.28f, 140f, 420f);
            managerTree.OnGUI(GUILayoutUtility.GetRect(0f, 100000f, treeHeight, treeHeight));
            EditorGUILayout.LabelField("Drag a row by its ≡ handle, or right-click it for Move to….", EditorStyles.centeredGreyMiniLabel);
            // The rest scrolls, so a short window (the Main Menu) still reaches the radial and the last clicked control.
            managerScroll = EditorGUILayout.BeginScrollView(managerScroll);
            DrawPlan();
            DrawBreadcrumbs();
            DrawRadial();
            DrawMenuChecks();
            DrawEntryState();
            DrawBits();
            EditorGUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint) managerView = GUIUtility.GUIToScreenRect(GUILayoutUtility.GetLastRect());
        }

        private void DrawPlan()
        {
            if (plan.Moves.Count == 0) return;
            EditorGUILayout.LabelField("Planned moves (" + plan.Moves.Count + ")", EditorStyles.boldLabel);
            float height = Mathf.Min(160f, 44f * checks.Count);
            planScroll = EditorGUILayout.BeginScrollView(planScroll, GUILayout.Height(height));
            MenuToolPlannedMove remove = null;
            float editWidth = EditWidth();
            for (int i = 0; i < checks.Count; i++)
            {
                MenuToolMoveCheck check = checks[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    string status = check.Ok ? "✓" : "✕";
                    // A new menu reads "New menu  →  its path".
                    EditorGUILayout.LabelField(new GUIContent(status + " " + (check.Before.Length == 0 ? "?" : MenuToolRichText.Plain(check.Before)) + "  →  " + ShownAfter(check),
                        string.Join("\n", check.Affected.Where(a => a != null).Select(a => a.name))), GUILayout.MinWidth(0f));
                    if (check.Candidates.Count > 1)
                    {
                        // Unchosen (ambiguous): a "Choose a source" entry first, so a choice is always explicit.
                        bool unchosen = check.Edit == MenuToolMoveEdit.Ambiguous;
                        List<string> options = check.Candidates.Select(MenuToolPlanner.Describe).ToList();
                        if (unchosen) options.Insert(0, MenuToolPlanner.Describe(MenuToolMoveEdit.Ambiguous));
                        int current = unchosen ? 0 : Mathf.Max(0, check.Candidates.IndexOf(check.Edit));
                        int picked = EditorGUILayout.Popup(current, options.ToArray(), GUILayout.Width(editWidth));
                        if (picked != current && !(unchosen && picked == 0))
                        {
                            string choice = check.Candidates[unchosen ? picked - 1 : picked].ToString();
                            MenuToolPlannedMove chosen = check.Move;
                            ChangePlan("Choose a source", moves =>
                            {
                                MenuToolPlannedMove move = moves.FirstOrDefault(m => Same(m, chosen));
                                if (move != null) move.Choice = choice;
                            });
                        }
                    }
                    else EditorGUILayout.LabelField(MenuToolPlanner.Describe(check.Edit), EditorStyles.miniLabel, GUILayout.Width(editWidth));
                    if (GUILayout.Button(new GUIContent("✕", "Remove this move from the plan."), GUILayout.Width(24f))) remove = check.Move;
                }
                foreach (string error in check.Errors) EditorGUILayout.LabelField("    " + MenuToolRichText.Plain(error), ErrorStyle);
                foreach (string warning in check.Warnings) EditorGUILayout.LabelField("    " + MenuToolRichText.Plain(warning), EditorStyles.wordWrappedMiniLabel);
            }
            EditorGUILayout.EndScrollView();
            if (remove != null)
            {
                MenuToolPlannedMove removed = remove;
                ChangePlan("Remove a planned move", moves =>
                {
                    int at = moves.FindIndex(m => Same(m, removed));
                    if (at >= 0) moves.RemoveAt(at);
                });
            }
        }

        private static string ShownAfter(MenuToolMoveCheck check)
        {
            if (check.Move.ToNull) return "removed";
            if (check.After.Length == 0) return "?";
            return check.After == check.Before ? "reordered" : MenuToolRichText.Plain(check.After);
        }

        // The edit column: wide enough for the longest edit or source choice shown.
        private float EditWidth()
        {
            float width = 0f;
            foreach (MenuToolMoveCheck check in checks)
            {
                if (check.Candidates.Count > 1)
                {
                    foreach (MenuToolMoveEdit edit in check.Candidates.Append(MenuToolMoveEdit.Ambiguous))
                        width = Mathf.Max(width, EditorStyles.popup.CalcSize(new GUIContent(MenuToolPlanner.Describe(edit))).x);
                }
                else width = Mathf.Max(width, EditorStyles.miniLabel.CalcSize(new GUIContent(MenuToolPlanner.Describe(check.Edit))).x);
            }
            return Mathf.Ceil(width);
        }

        private static GUIStyle errorStyle;

        private static GUIStyle ErrorStyle
        {
            get
            {
                if (errorStyle == null)
                {
                    errorStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel);
                    errorStyle.normal.textColor = new Color(0.95f, 0.35f, 0.35f);
                }
                return errorStyle;
            }
        }

        private void DrawBreadcrumbs()
        {
            MenuToolEntry at = planned.Find(shownPath) ?? planned;
            var chain = new List<MenuToolEntry>();
            for (MenuToolEntry entry = at; entry != null; entry = entry.Parent) chain.Insert(0, entry);
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int i = 0; i < chain.Count; i++)
                {
                    if (i > 0) GUILayout.Label("›", GUILayout.Width(10f));
                    string name = chain[i].Parent == null ? "Root" : MenuToolRichText.Plain(chain[i].Name);
                    if (GUILayout.Button(name, EditorStyles.miniButton, GUILayout.MinWidth(0f)))
                    {
                        Navigate(chain[i]);
                        managerTree.Select(chain[i]);
                    }
                }
                GUILayout.FlexibleSpace();
            }
        }

        private void DrawRadial()
        {
            Rect area = GUILayoutUtility.GetRect(RadialSize, RadialSize, GUILayout.ExpandWidth(true));
            // An event the list used up (dragging a row) gets placeholder rects from GetRect: the radial is not placed then.
            if (Event.current.type == EventType.Used) return;
            var square = new Rect(area.center.x - RadialSize / 2f, area.y, RadialSize, RadialSize);
            if (MenuToolPreviewMenus.CreateRadial == null)
            {
                EditorGUI.HelpBox(new Rect(area.x, area.y, area.width, 56f),
                    new GestureManagerNotFoundException("The radial menu preview").Message + " The list above still plans moves.", MessageType.Info);
                return;
            }
            if (radial == null) return;
            // The radial floats over the window and cannot be clipped: shown only when it fits and is wholly in view. Decided
            // on Repaint, where the layout is final, and hidden only when that turns false, so it does not blink off and on.
            bool fits = area.width >= RadialSize;
            if (Event.current.type == EventType.Repaint)
            {
                Rect onScreen = GUIUtility.GUIToScreenRect(square);
                bool inView = managerView.width > 0f && onScreen.xMin >= managerView.xMin - 0.5f && onScreen.xMax <= managerView.xMax + 0.5f &&
                    onScreen.yMin >= managerView.yMin - 0.5f && onScreen.yMax <= managerView.yMax + 0.5f;
                bool inViewNow = fits && inView;
                if (radialInView && !inViewNow) radial.Hide();
                radialInView = inViewNow;
            }
            if (Event.current.type != EventType.Layout && !radialInView)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(area, new Color(0f, 0f, 0f, 0.12f));
                    GUI.Label(area, fits ? "Scroll to show the whole radial menu." : "Widen the window to show the radial menu.", EditorStyles.centeredGreyMiniLabel);
                }
                return;
            }
            // Placed and fed mouse events in every event but Layout, whose rects are placeholders.
            if (Event.current.type != EventType.Layout)
            {
                // Placed in this window's root element at the spot this OnGUI draws at.
                var local = new Rect(GUIUtility.GUIToScreenPoint(square.position) - guiOrigin, square.size);
                radial.Draw(square, local, rootVisualElement);
            }
            // Follow the radial: a submenu opened there is selected in the list and the breadcrumbs.
            List<VRCExpressionsMenu> path = radial.Path;
            MenuToolEntry entry;
            string now = path.Count > 0 && preview != null && preview.EntryOf.TryGetValue(path[path.Count - 1], out entry) ? entry.Path : "";
            if (now != shownPath && Event.current.type == EventType.Repaint && path.Count > 0)
            {
                shownPath = now;
                MenuToolEntry opened = planned.Find(now);
                if (opened != null && opened.Parent != null) managerTree.Select(opened);
                Shown.Repaint();
            }
        }

        private void DrawBits()
        {
            MenuToolEntry entry = lastClicked;
            EditorGUILayout.LabelField("Last clicked: " + (entry == null ? "nothing yet" : MenuToolRichText.Plain(entry.Path) + " (" + MenuToolIcons.TypeName(entry.Type) + ")"), EditorStyles.boldLabel);
            if (entry != null)
            {
                foreach (string name in entry.Parameters())
                {
                    MenuToolParamEntry param = scan.Param(name);
                    string kind = param == null ? "built-in" : param.Type + (param.Synced ? ", synced, " + param.Bits + (param.Bits == 1 ? " bit" : " bits") : ", local, 0 bits") +
                        (param.Estimated ? ", estimated name" : "");
                    float value = radial != null ? radial.Value(name) : 0f;
                    EditorGUILayout.LabelField(name + "  =  " + value.ToString("0.###", CultureInfo.InvariantCulture) + "    (" + kind + ")");
                }
                if (!entry.Parameters().Any()) EditorGUILayout.LabelField("No parameter.", EditorStyles.miniLabel);
            }
            showWrites = EditorGUILayout.Foldout(showWrites, "Writes (" + writes.Count + ")", true);
            if (!showWrites) return;
            writesScroll = EditorGUILayout.BeginScrollView(writesScroll, EditorStyles.helpBox, GUILayout.Height(120f));
            foreach (MenuToolEntryState.Write write in writes)
                EditorGUILayout.LabelField(write.Name + " = " + write.Value.ToString("0.###", CultureInfo.InvariantCulture), EditorStyles.miniLabel);
            EditorGUILayout.EndScrollView();
        }

        // Set as entry state, Reset entry state, Reset menu state: under the radial.
        private void DrawEntryState()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(scan.Avatar == null || radial == null ||
                    (!HasVrcfury(scan.Avatar.gameObject) && MenuToolEntryState.IdOf(scan.Avatar.gameObject) == null)))
                {
                    if (GUILayout.Button(new GUIContent("Set as entry state",
                        "In Play Mode this session, once Gesture Manager has set up this avatar, makes these writes in order and opens this submenu. " +
                        "The avatar's scene must be saved.")))
                        SetEntryState();
                }
                using (new EditorGUI.DisabledScope(!MenuToolEntryState.Saved))
                {
                    if (GUILayout.Button("Reset entry state"))
                    {
                        MenuToolEntryState.Clear();
                        RiryLog.Info(RiryLog.MenuTool, "Reset the entry state.");
                    }
                }
                using (new EditorGUI.DisabledScope(radial == null))
                {
                    if (GUILayout.Button(new GUIContent("Reset menu state",
                        "Sets the preview's parameters back to their defaults and clears the writes. The plan is kept."))) ResetMenuState();
                }
            }
        }

        private void SetEntryState()
        {
            Transform root = scan.Avatar.transform;
            var state = new MenuToolEntryState
            {
                Avatar = MenuToolEntryState.IdOf(root.gameObject) ?? "", Vrcfury = HasVrcfury(root.gameObject), Path = HierarchyPath.Of(root), Menu = shownPath ?? "",
                Writes = new List<MenuToolEntryState.Write>(writes)
            };
            state.Save();
            RiryLog.Info(RiryLog.MenuTool, "Set the entry state of " + root.name + ": " + writes.Count + " write(s), submenu " +
                (state.Menu.Length == 0 ? "Root" : MenuToolRichText.Plain(state.Menu)) + ".", root);
        }

        private static bool HasVrcfury(GameObject avatar)
        {
            return avatar.GetComponentsInChildren<Component>(true).Any(c => c != null && c.GetType().FullName == "VF.Model.VRCFury");
        }

        private void ResetMenuState()
        {
            if (radial != null) radial.ResetValues();
            pendingWrites.Clear();
            writes.Clear();
            lastClicked = null;
        }

        // Writes arrive while the radial handles an event; they are shown from the next Layout pass.
        private void OnWritten(string name, float value)
        {
            pendingWrites.Add(new KeyValuePair<string, float>(name, value));
            Shown.Repaint();
        }

        private void ApplyWrites()
        {
            foreach (KeyValuePair<string, float> write in pendingWrites)
            {
                writes.Add(new MenuToolEntryState.Write { Name = write.Key, Value = write.Value });
                // The control that wrote it: in the submenu shown first, else anywhere.
                MenuToolEntry at = planned != null ? planned.Find(shownPath) ?? planned : null;
                if (at == null) continue;
                lastClicked = at.Children.FirstOrDefault(child => child.Parameters().Contains(write.Key))
                    ?? planned.Descendants().FirstOrDefault(child => !child.IsSubMenu && child.Parameters().Contains(write.Key)) ?? lastClicked;
            }
            pendingWrites.Clear();
        }

        private void Clicked(MenuToolEntry entry)
        {
            if (entry == null) return;
            lastClicked = entry;
            Navigate(entry.IsSubMenu ? entry : entry.Parent);
        }

        // Opens a submenu of the planned layout in the radial (the root and each submenu down to it).
        private void Navigate(MenuToolEntry submenu)
        {
            if (submenu == null) return;
            shownPath = submenu.Path;
            if (radial == null || preview == null) return;
            var chain = new List<VRCExpressionsMenu>();
            for (MenuToolEntry at = submenu; at != null; at = at.Parent)
            {
                VRCExpressionsMenu menu;
                if (preview.MenuOf.TryGetValue(at, out menu)) chain.Insert(0, menu);
            }
            radial.Navigate(chain);
        }

        private void Discard()
        {
            if (!EditorUtility.DisplayDialog(Title, "Discard the " + plan.Moves.Count + " planned moves? Nothing has been applied yet; Ctrl+Z brings them back.",
                "Discard", "Cancel"))
            {
                RiryLog.Info(RiryLog.MenuTool, "Discard plan: cancelled.");
                RiryToolGUI.ExitAfterModal();
                return;
            }
            int discarded = plan.Moves.Count;
            ChangePlan("Discard plan", moves => moves.Clear());
            RiryLog.Info(RiryLog.MenuTool, "Discarded the plan of " + PlanRoot.name + " (" + discarded + " moves).", PlanRoot);
            RiryToolGUI.ExitAfterModal();
        }

        private void ApplyPlan()
        {
            var sources = checks.SelectMany(c => c.Affected).Where(a => a != null).Distinct().Select(a => a.name).ToList();
            string message = "Apply " + plan.Moves.Count + " planned moves to " + PlanRoot.name + "?\n\nSources changed: " + string.Join(", ", sources) +
                "\n\nMenu assets are edited in place: anything else that uses them changes too. One Ctrl+Z undoes everything this does (new menu files stay)." +
                (plan.Moves.Any(m => m.Destructive) ? "\n\nDestructive moves edit their sources in place: " +
                    string.Join(", ", checks.Where(c => c.Move.Destructive).SelectMany(c => c.Affected).Where(a => a != null).Distinct().Select(a => a.name)) +
                    ". Every avatar and prefab that uses them changes." : "");
            if (!EditorUtility.DisplayDialog(Title, message, "Apply", "Cancel"))
            {
                RiryLog.Info(RiryLog.MenuTool, "Apply: cancelled.");
                RiryToolGUI.ExitAfterModal();
                return;
            }
            // The plan is cleared inside Apply's undo step, so undoing Apply brings the plan back too.
            MenuToolApply.Report report = MenuToolApply.Apply(target, plan, () =>
            {
                Undo.RecordObject(this, "Apply menu layout");
                plan.Moves.Clear();
            });
            if (report.Failed != null)
            {
                MarkStale();
                EditorUtility.DisplayDialog(Title, "Apply failed, and its changes were taken back:\n\n" + report.Failed + "\n\nThe plan is kept; see the Console.", "OK");
                RiryToolGUI.ExitAfterModal();
                return;
            }
            plan.Save();
            savedPlan = plan.Json;
            MarkStale();
            if (report.Problems.Count > 0)
                EditorUtility.DisplayDialog(Title, "Applied " + report.Applied + " moves. Check these:\n\n" + string.Join("\n", report.Problems.Take(12)), "OK");
            RiryToolGUI.ExitAfterModal();
        }
    }
}

// ============================================================================
// GLOSSARY: Menu Tools window
// The menu entry, Tools > RiryTools > Menu Tools, is in Editor/VRChat/UI/RiryToolsVRChatMenus.cs; the Main Menu hosts it as a tab.
// ============================================================================
//
// MenuToolWindow (this file)
//   Open() / Open(target, tab)  Its own window (minSize MinWidth 640 x MinHeight 760), on the avatar shown last, else the selection, when it has no target;
//                            found among existing windows that are not hosted (never GetWindow, which could show the Main
//                            Menu's copy as a second window).
//   CreateHosted / hosted    The Main Menu's copy ([SerializeField] hosted): it shows the Parameter budget and Find Unused Params;
//                            its Menu manager tab opens Open(target, 1) after the GUI pass instead.
//   Surface / Shown          IRiryHostedTool: the Main Menu sets itself as the surface when hosting, so tabs size to it; on
//                            its own, the window itself.
//   OnGUI / DrawWindow       guiOrigin (this OnGUI's (0, 0) on screen). The radial is hidden where a view stops drawing it
//                            (no target, failed scan, Parameter budget or Find Unused Params tab, NotDrawn) and by DrawRadial
//                            when it leaves view.
//   target                   Avatar, prefab asset, Prefab Mode or Hierarchy object ([SerializeField]; Undo via RiryToolGUI.Set).
//                            Its picker button (PickerButton wide) opens ShowObjectPicker with AvatarFilter
//                            ("t:VRCAvatarDescriptor": Hierarchy objects with a VRC Avatar Descriptor), applied when the
//                            picker closes (pickerId); dragging in and Use selection still take any object.
//   Refresh / MarkStale      Rescans (MenuToolScanner) on the next Layout after a change (hierarchy, project, Undo, Rescan),
//                            loads the plan (MenuToolPlan), rebuilds the trees and the preview (Replan). The budget tree opens
//                            every row only for a new target (budgetTreeFor); a rescan keeps collapsed rows collapsed.
//   Replan                   Planned layout (MenuToolPlanner), the list, the preview menus and the radial (never for the
//                            hosted copy), staying in the submenu shown before. Preview menus that show the same (Adopt) are
//                            kept and the radial is left as it is.
//   Find Unused Params tab   DrawUnused: MenuToolUnusedParamsScan.Find on the scan (unused, made once per scan); Expression
//                            Parameters and animator parameters with Select and Remove, type mismatches listed only, Remove all
//                            unused (RemoveAllUnused asks first). RemoveUnused: MenuToolUnusedParamsApply.Remove (one Undo step), logged, then a rescan.
//   Parameter budget tab     DrawSummary: compression off / on / change (custom parameters, synced, local, synced bits, bits
//                            and parameters left), estimated; the estimate's Note (VRCFury cannot fit the avatar, or is set
//                            to Fail); a line pointing to a VRCFury test copy for exact numbers. MenuToolBudgetTree; Shared
//                            parameters (types differ in red); Content blocks (each control's path, bindings, Select);
//                            Notes.
//   Menu manager tab         Search, Discard plan, Add menu, Apply (disabled until every move checks out, and in Play Mode); MenuToolManagerTree; then, in
//                            a scroll view (managerScroll; managerView its screen rect), DrawPlan
//                            (before -> after, "reordered" or "removed" (ShownAfter), edit (EditWidth), choice popup when several sources fit, errors, warnings, remove);
//                            DrawBreadcrumbs; DrawRadial (Gesture Manager, or how to get it; only when it fits and is wholly in
//                            view, decided on Repaint (radialInView) and hidden only when that turns false, else a grey box
//                            saying to scroll or widen; placed in rootVisualElement at its GUI spot less guiOrigin); DrawBits
//                            (last clicked control's parameters: type, sync, bits, live value; the writes of the clicks so far).
//   plan / savedPlan         The plan ([SerializeField], so Ctrl+Z restores it) and the file's content as last read or written;
//                            OnUndoRedo writes the plan back to its avatar's file when an undo or redo changed it.
//   ChangePlan(name, change) Every plan change (plan a move, choose a source, remove one, Discard): reloads the file (another
//                            view may have changed it), records the window for Undo, changes, saves.
//   NotDrawn()               IRiryHostedTool: the Main Menu shows another tab; the radial is taken off.
//   AddMove / MoveToMenu     A planned move from drag and drop or the Move to... context menu (ChangePlan); Submenus lists every
//                            submenu (path, "Root › A › B").
//   OnRadialContext          Right-click on the radial (IMenuToolRadial.ContextClicked): the list's Move to… items (AddMoveItems)
//                            for the slice's control's entry (preview.EntryOfControl), else one greyed "Move to… (not a menu
//                            control)" entry; then Add New Control… (AddControl), Add Submenu… (AddMenu) into the right-clicked
//                            submenu or the shown page, and Assign Menu Icon (greyed without an entry or on a pagination page).
//   PickedIcon               Assign Menu Icon: the Texture2D object picker (iconPickerId, iconFor) closing plans an AssignIcon move
//                            (None: no icon); closed with Escape (PickerCancelled) it plans nothing.
//   AddControl               MenuToolAddMenuDialog.OpenControl with the avatar's parameter names; plans a NewControl move.
//   DrawRadial (Used)        Not placed on an event the list used up (a row drag): GetRect gives placeholder rects then.
//   AddMenu                  The Add menu button (between Discard plan and Apply): MenuToolAddMenuDialog with every submenu, the
//                            radial's shown submenu chosen first; Add plans a MenuToolPlannedMove with NewMenu (ChangePlan).
//   Clicked / Navigate / OnWritten  List selection opens that submenu in the radial; the radial's submenu selects the list
//                            row; a write marks the control that made it as last clicked.
//   ApplyPlan / Discard      Confirmed. Apply runs MenuToolApply (one undo step, the plan cleared inside it, so undoing Apply
//                            restores the plan); problems are shown. Discard can be undone.
