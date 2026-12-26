using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Animation Path Repair's scan: the clips an avatar's controllers use (descriptor playable layers, VRCFury Full
    /// Controllers, Modular Avatar Merge Animators), or chosen clips against an avatar, and the binding paths in them that
    /// reach nothing, each with the closest existing objects. Read-only.
    /// </summary>
    internal static class AnimationPathRepairScan
    {
        private const string MergeAnimatorType = "nadena.dev.modular_avatar.core.ModularAvatarMergeAnimator";
        // Modular Avatar's AvatarObjectReference for the avatar itself.
        private const string MaAvatarRoot = "$$$AVATAR_ROOT$$$";
        private const int Suggestions = 5;
        // An exact name scores 100; FuzzyMatch.Score 2 (contains) or 3 (starts with) scores 20 or 30; animating the same
        // component types adds 5. Below Minimum (letters in order only) is not suggested.
        private const int Exact = 100;
        private const int Minimum = 20;

        /// <summary>The avatar root of a selected object (AvatarRoot.Of), or null.</summary>
        internal static Transform AvatarOf(GameObject selected)
        {
            return selected != null ? AvatarRoot.Of(selected.transform) : null;
        }

        /// <summary>The clips the avatar's controllers use, each with where its paths start.</summary>
        internal static AnimationPathRepair.Result FromAvatar(Transform avatar)
        {
            return Find(UsesOf(avatar));
        }

        /// <summary>
        /// A number that changes when a scan could give another result: the avatar's objects (names, parents, components),
        /// the settings of components that hold controllers, and the clips.
        /// </summary>
        internal static int State(Transform avatar, List<AnimationClip> clips)
        {
            int state = 17;
            void Add(int value) => state = unchecked(state * 31 + value);
            foreach (Component component in avatar.GetComponentsInChildren<Component>(true))
            {
                if (component == null) continue;
                Add(component.GetInstanceID());
                if (!(component is Transform transform)) continue;
                Add(transform.name.GetHashCode());
                Add(transform.parent != null ? transform.parent.GetInstanceID() : 0);
            }
            Dictionary<AnimationClip, List<AnimationPathRepair.Root>> uses = clips.Count > 0 ? UsesOf(clips, avatar) : UsesOf(avatar);
            foreach (KeyValuePair<AnimationClip, List<AnimationPathRepair.Root>> use in uses)
            {
                Add(use.Key.GetInstanceID());
                Add(EditorUtility.GetDirtyCount(use.Key));
                foreach (AnimationPathRepair.Root root in use.Value)
                {
                    Add(root.Owner.GetInstanceID());
                    Add(root.RootBindingsApplyToAvatar ? 1 : 0);
                    // Path Rewrite Rules are in the component.
                    if (root.Source != null) Add(EditorUtility.GetDirtyCount(root.Source));
                }
            }
            return state;
        }

        private static Dictionary<AnimationClip, List<AnimationPathRepair.Root>> UsesOf(Transform avatar)
        {
            var uses = new Dictionary<AnimationClip, List<AnimationPathRepair.Root>>();
            Type descriptor = RiryToolsTypes.Named(AvatarRoot.DescriptorType);
            Component component = descriptor != null ? avatar.GetComponent(descriptor) : null;
            if (component != null)
            {
                var serialized = new SerializedObject(component);
                foreach (string list in new[] { "baseAnimationLayers", "specialAnimationLayers" })
                {
                    SerializedProperty layers = serialized.FindProperty(list);
                    for (int i = 0; layers != null && layers.isArray && i < layers.arraySize; i++)
                    {
                        SerializedProperty layer = layers.GetArrayElementAtIndex(i);
                        SerializedProperty isDefault = layer.FindPropertyRelative("isDefault");
                        var controller = layer.FindPropertyRelative("animatorController")?.objectReferenceValue as RuntimeAnimatorController;
                        if (controller == null || (isDefault != null && isDefault.boolValue)) continue;
                        Add(uses, controller, new AnimationPathRepair.Root { Label = "Avatar: " + controller.name, Avatar = avatar, Owner = avatar });
                    }
                }
            }
            AddVrcfury(uses, avatar);
            AddMergeAnimators(uses, avatar);
            return uses;
        }

        /// <summary>Chosen clips (from the Project window), with paths from the avatar root.</summary>
        internal static AnimationPathRepair.Result FromClips(IEnumerable<AnimationClip> clips, Transform avatar)
        {
            return Find(UsesOf(clips, avatar));
        }

        private static Dictionary<AnimationClip, List<AnimationPathRepair.Root>> UsesOf(IEnumerable<AnimationClip> clips, Transform avatar)
        {
            var uses = new Dictionary<AnimationClip, List<AnimationPathRepair.Root>>();
            var root = new AnimationPathRepair.Root { Label = "Chosen clips", Avatar = avatar, Owner = avatar };
            foreach (AnimationClip clip in clips.Where(c => c != null).Distinct()) Use(uses, clip, root);
            return uses;
        }

        /// <summary>The clips in the selected Project items: clips, and the clips in selected folders.</summary>
        internal static List<AnimationClip> SelectedClips()
        {
            var clips = new List<AnimationClip>();
            foreach (UnityEngine.Object selected in Selection.objects)
            {
                string path = AssetDatabase.GetAssetPath(selected);
                if (string.IsNullOrEmpty(path)) continue;
                if (AssetDatabase.IsValidFolder(path))
                {
                    foreach (string guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { path }))
                    {
                        string found = AssetDatabase.GUIDToAssetPath(guid);
                        clips.AddRange(AssetDatabase.LoadAllAssetsAtPath(found).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)));
                    }
                }
                else if (selected is AnimationClip clip) clips.Add(clip);
            }
            return clips.Distinct().ToList();
        }

        // ---- Controllers in use -------------------------------------------------------------------

        private static void Add(Dictionary<AnimationClip, List<AnimationPathRepair.Root>> uses, RuntimeAnimatorController controller, AnimationPathRepair.Root root)
        {
            foreach (AnimationClip clip in controller.animationClips) Use(uses, clip, root);
        }

        private static void Use(Dictionary<AnimationClip, List<AnimationPathRepair.Root>> uses, AnimationClip clip, AnimationPathRepair.Root root)
        {
            if (clip == null) return;
            if (!uses.TryGetValue(clip, out List<AnimationPathRepair.Root> roots)) uses[clip] = roots = new List<AnimationPathRepair.Root>();
            if (!roots.Contains(root)) roots.Add(root);
        }

        // VRCFury Full Controllers: paths from the component's object (or Root object override), then each parent up to the
        // avatar, after the Path Rewrite Rules (VRCFury's AnimationBindingUtils).
        private static void AddVrcfury(Dictionary<AnimationClip, List<AnimationPathRepair.Root>> uses, Transform avatar)
        {
            Type type = RiryToolsTypes.Named(VrcfuryFeatures.ComponentType);
            if (type == null) return;
            foreach (Component component in avatar.GetComponentsInChildren(type, true))
            {
                foreach (SerializedProperty feature in VrcfuryFeatures.Of(new SerializedObject(component)))
                {
                    if (VrcfuryFeatures.Name(feature) != "FullController") continue;
                    var overrideRoot = feature.FindPropertyRelative("rootObjOverride")?.objectReferenceValue as GameObject;
                    SerializedProperty applies = feature.FindPropertyRelative("rootBindingsApplyToAvatar");
                    var root = new AnimationPathRepair.Root
                    {
                        Label = "VRCFury: " + component.gameObject.name, Avatar = avatar, Source = component,
                        Owner = overrideRoot != null ? overrideRoot.transform : component.transform, Vrcfury = true,
                        RootBindingsApplyToAvatar = applies != null && applies.boolValue, Rewrite = Rules(feature.FindPropertyRelative("rewriteBindings"))
                    };
                    SerializedProperty controllers = feature.FindPropertyRelative("controllers");
                    for (int i = 0; controllers != null && controllers.isArray && i < controllers.arraySize; i++)
                    {
                        var controller = controllers.GetArrayElementAtIndex(i).FindPropertyRelative("controller.objRef")?.objectReferenceValue as RuntimeAnimatorController;
                        if (controller != null) Add(uses, controller, root);
                    }
                }
            }
        }

        // VRCFury's Path Rewrite Rules in order (RewriteRelativePath): a rule with no "from" puts "to" in front of every
        // path; otherwise a path that is "from" or starts with "from/" has that part replaced. Delete drops the binding (null).
        private static Func<string, string> Rules(SerializedProperty list)
        {
            if (list == null || !list.isArray || list.arraySize == 0) return null;
            var rules = new List<(string From, string To, bool Delete)>();
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty rule = list.GetArrayElementAtIndex(i);
                rules.Add((Trim(rule.FindPropertyRelative("from")?.stringValue), Trim(rule.FindPropertyRelative("to")?.stringValue),
                    rule.FindPropertyRelative("delete")?.boolValue ?? false));
            }
            return path =>
            {
                foreach ((string from, string to, bool delete) in rules)
                {
                    if (from.Length == 0) path = Append(to, path);
                    else if (path.StartsWith(from + "/", StringComparison.Ordinal)) path = Append(to, path.Substring(from.Length + 1));
                    else if (path == from) path = to;
                    else continue;
                    if (delete) return null;
                }
                return path;
            };
        }

        private static string Trim(string value)
        {
            value = value ?? "";
            while (value.Length > 1 && value.EndsWith("/", StringComparison.Ordinal)) value = value.Substring(0, value.Length - 1);
            return value;
        }

        private static string Append(string to, string suffix)
        {
            if (to.Length == 0 || suffix.StartsWith("/", StringComparison.Ordinal)) return suffix;
            if (suffix.Length == 0) return to;
            return to == "/" ? "/" + suffix : to + "/" + suffix;
        }

        // Modular Avatar Merge Animators: Relative paths from the Relative Path Root (or the component's object), Absolute
        // paths from the avatar.
        private static void AddMergeAnimators(Dictionary<AnimationClip, List<AnimationPathRepair.Root>> uses, Transform avatar)
        {
            Type type = RiryToolsTypes.Named(MergeAnimatorType);
            if (type == null) return;
            foreach (Component component in avatar.GetComponentsInChildren(type, true))
            {
                var serialized = new SerializedObject(component);
                var controller = serialized.FindProperty("animator")?.objectReferenceValue as RuntimeAnimatorController;
                if (controller == null) continue;
                SerializedProperty mode = serialized.FindProperty("pathMode");
                bool absolute = mode != null && mode.enumValueIndex == 1;
                Transform owner = absolute ? avatar : MaRelativeRoot(serialized, component.transform, avatar);
                if (owner == null) continue;
                Add(uses, controller, new AnimationPathRepair.Root { Label = "Modular Avatar: " + component.gameObject.name, Avatar = avatar, Owner = owner });
            }
        }

        private static Transform MaRelativeRoot(SerializedObject serialized, Transform self, Transform avatar)
        {
            var target = serialized.FindProperty("relativePathRoot.targetObject")?.objectReferenceValue as GameObject;
            if (target != null) return target.transform;
            string path = serialized.FindProperty("relativePathRoot.referencePath")?.stringValue ?? "";
            if (path.Length == 0) return self;
            if (path == MaAvatarRoot) return avatar;
            return avatar.Find(path);
        }

        // ---- Broken paths -------------------------------------------------------------------------

        private static AnimationPathRepair.Result Find(Dictionary<AnimationClip, List<AnimationPathRepair.Root>> uses)
        {
            var result = new AnimationPathRepair.Result();
            var rows = new Dictionary<(AnimationPathRepair.Root, string), AnimationPathRepair.Broken>();
            foreach (KeyValuePair<AnimationClip, List<AnimationPathRepair.Root>> use in uses)
            {
                AnimationClip clip = use.Key;
                string readOnly = ReadOnlyAsset.Reason(clip);
                if (readOnly != null)
                {
                    result.ReadOnly[clip] = readOnly;
                    continue;
                }
                result.Clips++;
                foreach (EditorCurveBinding binding in AnimationBindingPaths.Bindings(clip))
                {
                    // A path any of the clip's roots reaches is not broken: moving it would break that use.
                    if (!IsBroken(use.Value, binding)) continue;
                    AnimationPathRepair.Root first = use.Value[0];
                    if (!rows.TryGetValue((first, binding.path), out AnimationPathRepair.Broken broken))
                    {
                        rows[(first, binding.path)] = broken = new AnimationPathRepair.Broken { Path = binding.path, Root = first };
                        result.Broken.Add(broken);
                    }
                    if (!broken.Clips.Contains(clip)) broken.Clips.Add(clip);
                    broken.Roots[clip] = use.Value;
                    if (binding.type != null) broken.Types.Add(binding.type);
                }
            }
            // The objects under each place paths can be moved within, by hierarchy path: listed once per scan.
            var candidates = new Dictionary<Transform, Dictionary<string, Transform>>();
            foreach (AnimationPathRepair.Broken broken in result.Broken) Suggest(broken, candidates);
            result.Broken.Sort((a, b) => string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        /// <summary>Whether none of the clip's roots reaches the binding's object.</summary>
        internal static bool IsBroken(List<AnimationPathRepair.Root> roots, EditorCurveBinding binding)
        {
            return !roots.Any(root => Resolves(root, binding.path, binding.type));
        }

        /// <summary>
        /// Whether the path reaches an object with the animated component, the way root's tool looks it up; also when a
        /// Path Rewrite Rule deletes it.
        /// </summary>
        internal static bool Resolves(AnimationPathRepair.Root root, string path, Type type)
        {
            return Reach(root, path, type, out bool deleted) != null || deleted;
        }

        /// <summary>The object the path reaches (with the animated component), or null; deleted: a Path Rewrite Rule drops it.</summary>
        internal static Transform Reach(AnimationPathRepair.Root root, string path, Type type, out bool deleted)
        {
            deleted = false;
            if (root.Avatar == null || root.Owner == null) return null;
            if (root.Vrcfury)
            {
                if (root.Rewrite != null)
                {
                    path = root.Rewrite(path);
                    // Deleted by a rule: VRCFury drops the binding, so it is not broken.
                    if (path == null)
                    {
                        deleted = true;
                        return null;
                    }
                }
                if (path.Length == 0 && root.RootBindingsApplyToAvatar) return Valid(root.Avatar, type, root.Avatar) ? root.Avatar : null;
                if (path.StartsWith("/", StringComparison.Ordinal)) return Checked(Find(root.Avatar, path.TrimStart('/')));
                for (Transform current = root.Owner; current != null; current = current.parent)
                {
                    Transform found = Checked(Find(current, path));
                    if (found != null) return found;
                    if (current == root.Avatar) break;
                }
                return null;
            }
            return Checked(Find(root.Owner, path));

            Transform Checked(Transform target) => Valid(target, type, root.Avatar) ? target : null;
        }

        private static Transform Find(Transform from, string path)
        {
            return path.Length == 0 ? from : from.Find(path);
        }

        // Found inside the avatar, with the animated component (a missing script type counts as found).
        private static bool Valid(Transform target, Type type, Transform avatar)
        {
            if (target == null || !(target == avatar || target.IsChildOf(avatar))) return false;
            return !Checked(type) || target.GetComponent(type) != null;
        }

        /// <summary>The animated components the object lacks, "Mesh Renderer, Light", or null when it has them all.</summary>
        internal static string MissingOn(Transform target, HashSet<Type> types)
        {
            List<string> missing = types.Where(type => Checked(type) && target.GetComponent(type) == null)
                .Select(type => ObjectNames.NicifyVariableName(type.Name)).OrderBy(name => name).ToList();
            return missing.Count > 0 ? string.Join(", ", missing) : null;
        }

        /// <summary>Whether moving bindings of these types to the object makes at least one of them work.</summary>
        internal static bool Useful(Transform target, HashSet<Type> types)
        {
            return types.Count == 0 || types.Any(type => !Checked(type) || target.GetComponent(type) != null);
        }

        // Whether the object needs this component: not for GameObject, Transform or a type that is not a component.
        private static bool Checked(Type type)
        {
            return type != null && typeof(Component).IsAssignableFrom(type) && !typeof(Transform).IsAssignableFrom(type);
        }

        // The objects Repair can move it to (inside the avatar; for Modular Avatar's relative paths, inside the root),
        // ranked by name against the path's last part.
        private static void Suggest(AnimationPathRepair.Broken broken, Dictionary<Transform, Dictionary<string, Transform>> listed)
        {
            AnimationPathRepair.Root root = broken.Root;
            Transform within = root.Vrcfury ? root.Avatar : root.Owner;
            if (within == null) return;
            Transform there = Reach(root, broken.Path, null, out _);
            if (there != null) broken.Missing = MissingOn(there, broken.Types);
            string name = broken.Path.Substring(broken.Path.LastIndexOf('/') + 1);
            if (!listed.TryGetValue(within, out Dictionary<string, Transform> candidates))
            {
                listed[within] = candidates = new Dictionary<string, Transform>();
                foreach (Transform each in within.GetComponentsInChildren<Transform>(true)) candidates[HierarchyPath.Of(each)] = each;
            }
            // Only objects Repair can write a path to.
            foreach (string key in FuzzyMatch.Ranked(candidates.Keys, key => Score(root, candidates[key], name, broken.Types), Suggestions, Minimum))
                broken.Suggestions.Add(candidates[key]);
        }

        private static int Score(AnimationPathRepair.Root root, Transform candidate, string name, HashSet<Type> types)
        {
            int score = string.Equals(candidate.name, name, StringComparison.OrdinalIgnoreCase) ? Exact : FuzzyMatch.Score(candidate.name, name) * 10;
            if (score < Minimum) return score;
            if (!Useful(candidate, types)) return 0;
            if (AnimationPathRepairApply.PathTo(root, candidate) == null) return 0;
            bool hasTypes = MissingOn(candidate, types) == null;
            return hasTypes ? score + 5 : score;
        }
    }
}

// ============================================================================
// GLOSSARY: Animation Path Repair scan
// ============================================================================
//
// AnimationPathRepairScan (this file)
//   AvatarOf(selected)       AvatarRoot.Of the selected object.
//   State(avatar, clips)     A hash of what a scan reads: the avatar's objects and components, each clip in use and its dirty
//                            count, where its paths start, and the VRCFury component's dirty count.
//   UsesOf(avatar) / UsesOf(clips, avatar)  The clips to check with their roots, for the scans and State.
//   FromAvatar(avatar)       Descriptor playable layers not set to default (from the avatar), VRCFury Full Controllers
//                            (AddVrcfury) and Modular Avatar Merge Animators (AddMergeAnimators); then Find.
//   FromClips(clips, avatar) Chosen clips, paths from the avatar root.
//   SelectedClips()          The selected clips, and every clip in selected folders.
//   AddVrcfury / Rules       Owner: Root object override or the component's object; Root bindings always apply to avatar;
//                            Path Rewrite Rules in order (no "from": "to" in front; "from" or "from/...": replaced; Delete: null).
//   AddMergeAnimators        Path Mode Absolute: the avatar; Relative: Relative Path Root (targetObject, else referencePath;
//                            empty: the component's object; $$$AVATAR_ROOT$$$: the avatar).
//   Find(uses)               Per clip (clips with a ReadOnlyAsset.Reason are ReadOnly, not checked), the bindings none of its roots resolve;
//                            one Broken per first root and path; Suggest; sorted by path.
//   IsBroken(roots, binding) None of the roots resolves it; Repair asks again before moving.
//   Resolves(root, path, type) / Reach  Whether it reaches an object / which one. VRCFury: rewritten (deleted counts as resolved), "" with Root bindings → avatar, "/..." from the
//                            avatar, else from Owner and each parent up to the avatar. Others: from Owner. The object must be
//                            in the avatar and have the animated component.
//   Suggest / Score          (The objects are listed once per scan.) Objects in the avatar (MA relative: in the root), FuzzyMatch.Ranked on the last path part:
//                            exact 100, starts with 30, contains 20, +5 with the animated components; ties by path in
//                            alphabetical order; siblings with one name count once; top 5; only Useful objects with a PathTo.
//   MissingOn / Useful       The animated components an object lacks / whether it has at least one of them.
// ============================================================================
