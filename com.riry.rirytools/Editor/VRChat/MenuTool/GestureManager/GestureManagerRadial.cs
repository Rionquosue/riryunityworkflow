using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BlackStartX.GestureManager.Editor.Modules.Vrc3;
using BlackStartX.GestureManager.Editor.Modules.Vrc3.Params;
using BlackStartX.GestureManager.Editor.Modules.Vrc3.RadialSlices.Dynamics;
using BlackStartX.GestureManager.Modules;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The Menu Tools' radial preview, drawn by Gesture Manager's own radial menu (RadialMenu) in Edit Mode. Gesture
    /// Manager normally runs it on a ModuleVrc3 set up for Play Mode (InitForAvatar rewrites the avatar's Animator); here
    /// the module is never set up: it belongs to a hidden, inactive stand-in avatar that only carries the preview's
    /// in-memory menu and parameters, and its parameters are filled directly. No animation plays and the real avatar is
    /// never touched. Parameter writes are reported (Written) and kept in memory. One module and one radial are kept for
    /// the window's life, so a new menu rebuilds the radial's pages in place instead of replacing the element. The
    /// thumbstick cursor is hidden (hover selection still uses its position) and the spinning "running" icons are
    /// replaced with still ones, so the radial does not animate. Gesture Manager's internals used here (RadialMenu._menuPath, OpenMenu,
    /// _cursor, GetOrCreateRadial(editor, official), RadialPage._menu) are found by reflection; when a Gesture Manager
    /// version renames the menu ones, the preview says so instead of drawing (a renamed _cursor only leaves the cursor
    /// shown). Built against Gesture Manager 3.9.9.
    /// </summary>
    [InitializeOnLoad]
    internal sealed class GestureManagerRadial : IMenuToolRadial
    {
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly FieldInfo TextHolder = typeof(RadialMenu).GetField("_textHolder", Members);
        private static readonly FieldInfo PageMenu = typeof(RadialPage).GetField("_menu", Members);
        private static readonly FieldInfo CursorField = typeof(RadialMenu).GetField("_cursor", Members);
        // The radial's root menu (its main page has Quick Actions after Back) and the slice under the cursor.
        private static readonly FieldInfo RootMenu = typeof(RadialMenu).GetField("_menu", Members);
        private static readonly FieldInfo CursorSelection = typeof(RadialCursor).GetField("Selection", Members);
        private static readonly MethodInfo OfficialRadial = typeof(ModuleVrc3).GetMethod("GetOrCreateRadial", Members, null,
            new[] { typeof(ScriptableObject), typeof(bool) }, null);

        static GestureManagerRadial()
        {
            MenuToolPreviewMenus.CreateRadial = () => new GestureManagerRadial();
        }

        /// <summary>Why this Gesture Manager cannot be driven, or null when it can.</summary>
        internal static string Unsupported
        {
            get
            {
                if (!GestureManagerMenuPath.Available || PageMenu == null)
                    return "This Gesture Manager version is not supported by the Menu Tools preview (built for 3.9.9).";
                return null;
            }
        }

        private GameObject avatar;
        private VRCAvatarDescriptor descriptor;
        private ModuleVrc3 module;
        private RadialMenu radial;
        // The key Gesture Manager files its radial under (any ScriptableObject).
        private ScriptableObject owner;
        private VRCExpressionParameters shownParameters;
        // Gesture Manager's "running" icons, taken out, and the still icon shown for each.
        private readonly List<KeyValuePair<VisualRunningElement, VisualElement>> marks = new List<KeyValuePair<VisualRunningElement, VisualElement>>();

        public event Action<string, float> Written;
        public event Action<VRCExpressionsMenu.Control> ContextClicked;

        public void Show(VRCExpressionsMenu root, VRCExpressionParameters parameters)
        {
            shownParameters = parameters;
            var values = new Dictionary<string, float>();
            if (module != null)
            {
                foreach (KeyValuePair<string, Vrc3Param> pair in module.Params) values[pair.Key] = pair.Value.FloatValue();
            }
            if (avatar == null)
            {
                avatar = EditorUtility.CreateGameObjectWithHideFlags("RiryTools Menu Tools preview", HideFlags.HideAndDontSave, typeof(Animator));
                avatar.SetActive(false);
                descriptor = avatar.AddComponent<VRCAvatarDescriptor>();
            }
            if (owner == null)
            {
                owner = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
                owner.hideFlags = HideFlags.HideAndDontSave;
            }
            // Set only when different, so an unchanged preview does not touch the stand-in.
            if (!descriptor.customExpressions) descriptor.customExpressions = true;
            if (descriptor.expressionsMenu != root) descriptor.expressionsMenu = root;
            if (descriptor.expressionParameters != parameters) descriptor.expressionParameters = parameters;

            // Kept across menus: a new module would make Gesture Manager build a new radial element.
            if (module == null) module = new ModuleVrc3(descriptor) { Settings = new ModuleSettings() };
            // The radial leaves its old pages before the parameters change: the menus they show are already destroyed.
            if (radial != null) radial.Set(root);
            module.Params.Clear();
            foreach (KeyValuePair<string, Vrc3DefaultParams.DefaultParameter> pair in Vrc3DefaultParams.Parameters)
                module.Params[pair.Key] = new Vrc3Param(pair.Value, pair.Value.SyncType);
            var own = new List<Vrc3Param>();
            foreach (VRCExpressionParameters.Parameter parameter in parameters.parameters)
            {
                if (string.IsNullOrEmpty(parameter.name) || module.Params.ContainsKey(parameter.name)) continue;
                var param = new Vrc3Param(parameter);
                module.Params[parameter.name] = param;
                own.Add(param);
            }
            // Names menus use without declaring them: kept as Floats so the controls still work.
            foreach (string name in Names(root, new HashSet<VRCExpressionsMenu>()))
            {
                if (module.Params.ContainsKey(name)) continue;
                var param = new Vrc3Param(name, AnimatorControllerParameterType.Float);
                module.Params[name] = param;
                own.Add(param);
            }
            foreach (Vrc3Param param in own)
            {
                VRCExpressionParameters.Parameter declared = parameters.parameters.FirstOrDefault(p => p.name == param.Name);
                param.Set(module, values.TryGetValue(param.Name, out float value) ? value : declared != null ? declared.defaultValue : 0f);
                param.SetOnChange((changed, written) => Written?.Invoke(changed.Name, written));
            }

            if (radial == null)
            {
                radial = OfficialRadial != null
                    ? (RadialMenu)OfficialRadial.Invoke(module, new object[] { owner, true })
                    : module.GetOrCreateRadial(owner);
                // The thumbstick cursor stays invisible; its position still picks the hovered slice.
                if (CursorField != null && CursorField.GetValue(radial) is VisualElement cursor) cursor.visible = false;
            }
            if (Unsupported == null) Navigate(new[] { root });
        }

        private static IEnumerable<string> Names(VRCExpressionsMenu menu, HashSet<VRCExpressionsMenu> seen)
        {
            if (menu == null || !seen.Add(menu)) yield break;
            foreach (VRCExpressionsMenu.Control control in menu.controls)
            {
                if (control.parameter != null && !string.IsNullOrEmpty(control.parameter.name)) yield return control.parameter.name;
                foreach (VRCExpressionsMenu.Control.Parameter sub in control.subParameters ?? new VRCExpressionsMenu.Control.Parameter[0])
                {
                    if (sub != null && !string.IsNullOrEmpty(sub.name)) yield return sub.name;
                }
                foreach (string name in Names(control.subMenu, seen)) yield return name;
            }
        }

        public void Navigate(IList<VRCExpressionsMenu> path)
        {
            if (radial == null || Unsupported != null || path == null || path.Count == 0) return;
            GestureManagerMenuPath.Open(radial, path);
            RemoveRunning();
        }

        // Gesture Manager gives every Button and Toggle a spinning "running" icon whose animation never ends; after each page
        // is built, a still icon takes its place, so it neither spins nor keeps the window repainting. Gesture Manager goes on
        // showing and hiding its own icon when the value changes, and the still one follows it.
        private void RemoveRunning()
        {
            // Gesture Manager uses a fixed wheel diameter. Keep slice hit areas intact.
            if (TextHolder?.GetValue(radial) is VisualElement labels && labels.childCount >= 9)
                foreach (VisualElement label in labels.Children())
                    label.style.scale = new Scale(new Vector3(.8f, .8f, 1f));

            foreach (VisualRunningElement running in radial.Query<VisualRunningElement>().ToList())
            {
                var still = new VisualElement { pickingMode = PickingMode.Ignore };
                still.style.width = running.style.width;
                still.style.height = running.style.height;
                still.style.position = running.style.position;
                still.style.backgroundImage = running.style.backgroundImage;
                VisualElement parent = running.parent;
                parent.Insert(parent.IndexOf(running), still);
                running.RemoveFromHierarchy();
                marks.Add(new KeyValuePair<VisualRunningElement, VisualElement>(running, still));
                still.visible = running.visible;
            }
            // Those of pages that were closed.
            marks.RemoveAll(mark => !radial.Contains(mark.Value));
            foreach (KeyValuePair<VisualRunningElement, VisualElement> mark in marks)
            {
                if (mark.Value.visible != mark.Key.visible) mark.Value.visible = mark.Key.visible;
            }
        }

        public List<VRCExpressionsMenu> Path
        {
            get
            {
                var path = new List<VRCExpressionsMenu>();
                if (radial == null || Unsupported != null) return path;
                foreach (object page in (IList)GestureManagerMenuPath.Pages.GetValue(radial))
                {
                    var menu = PageMenu.GetValue(page) as VRCExpressionsMenu;
                    if (menu != null) path.Add(menu);
                }
                return path;
            }
        }

        public void Draw(Rect rect, Rect local, VisualElement root)
        {
            if (radial == null || root == null) return;
            if (Unsupported != null)
            {
                Hide();
                EditorGUI.HelpBox(new Rect(rect.x, rect.y, rect.width, 40f), Unsupported, MessageType.Warning);
                return;
            }
            // Mouse handling works in the OnGUI's coordinates (Rect); the element is placed in the window's root element.
            // The window takes it off when it leaves view or another view is shown.
            radial.Rect = rect;
            // A right-click opens the Menu Tools' context menu (on MouseDown) and never reaches Gesture Manager, which would
            // press the slice; ContextClick and the button's MouseUp are swallowed too.
            Event current = Event.current;
            bool right = current.type == EventType.ContextClick ||
                current.button == 1 && (current.type == EventType.MouseDown || current.type == EventType.MouseUp);
            if (right && rect.Contains(current.mousePosition))
            {
                if (current.type == EventType.MouseDown && Hovered(out VRCExpressionsMenu.Control control)) ContextClicked?.Invoke(control);
                current.Use();
            }
            radial.Render(root, local);
            // A click in Render can open a page.
            RemoveRunning();
        }

        // Whether the cursor is on a slice, and the control that slice shows (null for Back, Quick Actions and Gesture Manager's
        // own pages). Gesture Manager's menu pages show Back first, and Quick Actions second on the root menu.
        private bool Hovered(out VRCExpressionsMenu.Control control)
        {
            control = null;
            if (CursorSelection == null || RootMenu == null || CursorField == null || !(CursorField.GetValue(radial) is RadialCursor cursor)) return false;
            int slice = (int)CursorSelection.GetValue(cursor);
            if (slice < 0) return false;
            var pages = (IList)GestureManagerMenuPath.Pages.GetValue(radial);
            if (pages.Count == 0) return true;
            var menu = PageMenu.GetValue(pages[pages.Count - 1]) as VRCExpressionsMenu;
            if (menu == null) return true;
            int builtIn = menu == (VRCExpressionsMenu)RootMenu.GetValue(radial) ? 2 : 1;
            if (slice >= builtIn && slice - builtIn < menu.controls.Count) control = menu.controls[slice - builtIn];
            return true;
        }

        public void Hide()
        {
            if (radial != null) radial.RemoveFromHierarchy();
        }

        public float Value(string parameter)
        {
            Vrc3Param param = module != null ? module.GetParam(parameter) : null;
            return param != null ? param.FloatValue() : 0f;
        }

        public void ResetValues()
        {
            if (module == null) return;
            foreach (KeyValuePair<string, Vrc3Param> pair in module.Params.ToList())
            {
                if (Vrc3DefaultParams.Parameters.ContainsKey(pair.Key)) continue;
                VRCExpressionParameters.Parameter declared = shownParameters != null
                    ? shownParameters.parameters.FirstOrDefault(p => p.name == pair.Key) : null;
                pair.Value.Set(module, declared != null ? declared.defaultValue : 0f);
            }
        }

        public void Dispose()
        {
            Hide();
            radial = null;
            marks.Clear();
            module = null;
            if (avatar != null) Object.DestroyImmediate(avatar);
            if (owner != null) Object.DestroyImmediate(owner);
        }
    }
}

// ============================================================================
// GLOSSARY: Gesture Manager bridge (compiled only with Gesture Manager 3.9+, RIRYTOOLS_GESTURE_MANAGER)
// ============================================================================
//
// GestureManagerRadial (this file): IMenuToolRadial (Editor/VRChat/MenuTool/IMenuToolRadial.cs)
//   static constructor       [InitializeOnLoad]: sets MenuToolPreviewMenus.CreateRadial.
//   Show(root, parameters)   A hidden, inactive stand-in avatar (Animator + VRCAvatarDescriptor, HideAndDontSave) carries the
//                            preview menu and parameters; one ModuleVrc3 on it (made on the first Show, never InitForAvatar'd);
//                            its Params refilled with Gesture Manager's defaults, the preview parameters and names menus use
//                            undeclared (Floats), keeping earlier values; each own parameter reports writes (Written). Gesture
//                            Manager's radial (GetOrCreateRadial(owner, official: true) by reflection, else the public one) is
//                            made once, its cursor (_cursor) made invisible; later Shows Set the new root on it. Opened on the
//                            root.
//   Navigate / Path          GestureManagerMenuPath.Open (RadialMenu._menuPath cleared, OpenMenu per menu), then RemoveRunning; Path reads each
//                            RadialPage._menu.
//   RemoveRunning            Puts a still icon in place of every VisualRunningElement (Gesture Manager's endlessly spinning icon
//                            on Buttons and Toggles), which stops its animation; the still one is shown while the control is on (marks).
//   Draw(rect, local, root)  Rect (mouse maths) in GUI coordinates; Render places the element at local in root (the window's
//                            rootVisualElement), then RemoveRunning (a click may have opened a page). The window hides it (Hide)
//                            when it is not in view or another view is shown.
//   ContextClicked / Hovered A right-click (MouseDown, button 1) inside the radial raises ContextClicked with the hovered slice's
//                            control (RadialCursor.Selection read as CursorSelection; the last page's menu, less Back and, on
//                            the root menu (_menu, RootMenu), Quick Actions), null for a built-in slice; none off the slices. MouseDown, MouseUp and ContextClick of the
//                            right button are used up before Render, so Gesture Manager never presses the slice.
//   Unsupported              A Gesture Manager without these members: Draw shows that message instead of the radial.
//   Dispose                  Removes the element, destroys the stand-in avatar and the key object.
