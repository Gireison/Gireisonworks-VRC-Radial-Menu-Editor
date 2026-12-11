using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static Gireisonworks.MenuEditor.GWLoc;

namespace Gireisonworks.MenuEditor
{
    public enum GWSeverity { None = 0, Info = 1, Warning = 2, Error = 3 }

    public struct GWIssue
    {
        public GWSeverity severity;
        public string text;
        public GWIssue(GWSeverity s, string t) { severity = s; text = t; }
    }

    /// <summary>
    /// Scan of the avatar itself (expensive, only on demand):
    ///  • every animator of the descriptor's playable layers and every animator referenced by a component
    ///    on the avatar (VRCFury Full Controller, Modular Avatar Merge Animator, …)
    ///  • parameter reads in conditions, blend trees, state parameters and parameter drivers (Copy)
    ///  • parameter writes by VRC Avatar Parameter Drivers
    ///  • plain string references in components (contacts, PhysBones incl. suffixes, third-party tools)
    ///  • layers whose animations only point to objects that no longer exist on the avatar
    /// </summary>
    public class GWAvatarScan
    {
        public GameObject root;
        public readonly Dictionary<string, List<string>> animatorUse = new Dictionary<string, List<string>>();
        public readonly Dictionary<string, List<string>> driverWrites = new Dictionary<string, List<string>>();
        public readonly HashSet<string> localOnlyDriverWrites = new HashSet<string>();
        public readonly Dictionary<string, List<string>> componentUse = new Dictionary<string, List<string>>();
        /// <summary>Parameters whose animator layers only animate objects that are missing on the avatar.</summary>
        public readonly HashSet<string> deadAnimations = new HashSet<string>();
        public readonly List<string> controllers = new List<string>();
        public readonly SortedSet<string> buildTools = new SortedSet<string>();

        static readonly string[] PhysBoneSuffixes = { "_IsGrabbed", "_IsPosed", "_Angle", "_Stretch", "_Squish" };

        readonly Dictionary<AnimationClip, (int present, int missing)> clipCache = new Dictionary<AnimationClip, (int, int)>();
        readonly Dictionary<string, bool> paramHasLiveLayer = new Dictionary<string, bool>();

        public static GWAvatarScan Run(GameObject root)
        {
            var scan = new GWAvatarScan { root = root };
            if (root == null) return scan;
            try { scan.DoRun(); }
            catch (Exception e) { Debug.LogWarning("[Gireisonworks Menu Editor] Avatar scan incomplete: " + e); }
            return scan;
        }

        void DoRun()
        {
            var desc = GWMenu.FindDescriptor(root);
            var toScan = new List<(RuntimeAnimatorController ctrl, string label)>();

            if (desc != null)
            {
                var so = new SerializedObject(desc);
                foreach (var listName in new[] { "baseAnimationLayers", "specialAnimationLayers" })
                {
                    var arr = so.FindProperty(listName);
                    if (arr == null || !arr.isArray) continue;
                    for (int i = 0; i < arr.arraySize; i++)
                    {
                        var el = arr.GetArrayElementAtIndex(i);
                        var ctrl = el.FindPropertyRelative("animatorController")?.objectReferenceValue as RuntimeAnimatorController;
                        if (ctrl == null) continue;
                        var tp = el.FindPropertyRelative("type");
                        string layerName = ctrl.name;
                        if (tp != null && tp.propertyType == SerializedPropertyType.Enum && tp.enumValueIndex >= 0 && tp.enumValueIndex < tp.enumNames.Length)
                            layerName = tp.enumNames[tp.enumValueIndex];
                        toScan.Add((ctrl, layerName));
                    }
                }
            }

            foreach (var comp in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (comp == null || comp == desc) continue;
                var type = comp.GetType();
                var tn = type.FullName ?? type.Name;
                if (tn.StartsWith("VF.", StringComparison.Ordinal) || tn.IndexOf("VRCFury", StringComparison.OrdinalIgnoreCase) >= 0) buildTools.Add("VRCFury");
                else if (tn.StartsWith("nadena.dev.modular_avatar", StringComparison.Ordinal)) buildTools.Add("Modular Avatar");
                if (tn.StartsWith("VRC.Core.PipelineManager", StringComparison.Ordinal)) continue;

                var label = $"{comp.gameObject.name} ({type.Name})";
                bool physBone = tn.IndexOf("PhysBone", StringComparison.Ordinal) >= 0;
                var it = new SerializedObject(comp).GetIterator();
                bool enter = true;
                int guard = 0;
                while (it.Next(enter) && guard++ < 20000)
                {
                    // Do not walk into huge arrays (vertex data, curves, …).
                    enter = !(it.isArray && it.propertyType != SerializedPropertyType.String && it.arraySize > 256);
                    if (it.propertyType == SerializedPropertyType.String)
                    {
                        var s = it.stringValue;
                        if (string.IsNullOrEmpty(s) || s.Length > 128) continue;
                        Add(componentUse, s, label);
                        if (physBone)
                            foreach (var suffix in PhysBoneSuffixes) Add(componentUse, s + suffix, label);
                    }
                    else if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is RuntimeAnimatorController rac)
                    {
                        toScan.Add((rac, label));
                    }
                }
            }

            var seen = new HashSet<AnimatorController>();
            foreach (var (ctrl, label) in toScan)
            {
                var ac = BaseController(ctrl);
                if (ac == null || !seen.Add(ac)) continue;
                controllers.Add($"{label}: {ac.name}");
                ScanController(ac, label);
            }

            foreach (var kv in paramHasLiveLayer)
                if (!kv.Value) deadAnimations.Add(kv.Key);
        }

        static AnimatorController BaseController(RuntimeAnimatorController ctrl)
        {
            for (int depth = 0; depth < 8 && ctrl != null; depth++)
            {
                if (ctrl is AnimatorController ac) return ac;
                if (ctrl is AnimatorOverrideController aoc) ctrl = aoc.runtimeAnimatorController;
                else return null;
            }
            return null;
        }

        class LayerCtx
        {
            public string where;
            public readonly HashSet<string> reads = new HashSet<string>();
            public readonly HashSet<AnimationClip> clips = new HashSet<AnimationClip>();
            public readonly HashSet<Motion> seenMotions = new HashSet<Motion>();
            public readonly HashSet<AnimatorStateMachine> seenMachines = new HashSet<AnimatorStateMachine>();
            public void Read(string p) { if (!string.IsNullOrEmpty(p)) reads.Add(p); }
        }

        void ScanController(AnimatorController ac, string label)
        {
            var layers = ac.layers;
            foreach (var layer in layers)
            {
                var sm = layer.stateMachine;
                if (layer.syncedLayerIndex >= 0 && layer.syncedLayerIndex < layers.Length)
                    sm = layers[layer.syncedLayerIndex].stateMachine;
                var ctx = new LayerCtx { where = $"{label} › {layer.name}" };
                ScanMachine(sm, ctx);

                int present = 0, missing = 0;
                foreach (var clip in ctx.clips)
                {
                    var (p, m) = EvaluateClip(clip);
                    present += p;
                    missing += m;
                }
                bool dead = present == 0 && missing > 0;

                foreach (var p in ctx.reads)
                {
                    Add(animatorUse, p, ctx.where);
                    paramHasLiveLayer.TryGetValue(p, out var live);
                    paramHasLiveLayer[p] = live || !dead;
                }
            }
        }

        void ScanMachine(AnimatorStateMachine sm, LayerCtx ctx)
        {
            if (sm == null || !ctx.seenMachines.Add(sm)) return;
            foreach (var cs in sm.states)
            {
                var s = cs.state;
                if (s == null) continue;
                if (s.speedParameterActive) ctx.Read(s.speedParameter);
                if (s.timeParameterActive) ctx.Read(s.timeParameter);
                if (s.mirrorParameterActive) ctx.Read(s.mirrorParameter);
                if (s.cycleOffsetParameterActive) ctx.Read(s.cycleOffsetParameter);
                ScanMotion(s.motion, ctx);
                foreach (var t in s.transitions) ScanConditions(t, ctx);
                ScanBehaviours(s.behaviours, ctx);
            }
            foreach (var t in sm.anyStateTransitions) ScanConditions(t, ctx);
            foreach (var t in sm.entryTransitions) ScanConditions(t, ctx);
            ScanBehaviours(sm.behaviours, ctx);
            foreach (var child in sm.stateMachines)
            {
                foreach (var t in sm.GetStateMachineTransitions(child.stateMachine)) ScanConditions(t, ctx);
                ScanMachine(child.stateMachine, ctx);
            }
        }

        static void ScanConditions(AnimatorTransitionBase t, LayerCtx ctx)
        {
            if (t == null) return;
            foreach (var c in t.conditions) ctx.Read(c.parameter);
        }

        static void ScanMotion(Motion m, LayerCtx ctx)
        {
            if (m == null || !ctx.seenMotions.Add(m)) return;
            if (m is AnimationClip clip) { ctx.clips.Add(clip); return; }
            if (!(m is BlendTree bt)) return;
            if (bt.blendType == BlendTreeType.Direct)
            {
                foreach (var child in bt.children) ctx.Read(child.directBlendParameter);
            }
            else
            {
                ctx.Read(bt.blendParameter);
                if (bt.blendType != BlendTreeType.Simple1D) ctx.Read(bt.blendParameterY);
            }
            foreach (var child in bt.children) ScanMotion(child.motion, ctx);
        }

        void ScanBehaviours(StateMachineBehaviour[] behaviours, LayerCtx ctx)
        {
            if (behaviours == null) return;
            foreach (var b in behaviours)
            {
                if (b == null) continue;
                var tn = b.GetType().FullName ?? "";
                if (!tn.EndsWith("VRCAvatarParameterDriver", StringComparison.Ordinal)) continue;
                var so = new SerializedObject(b);
                bool localOnly = so.FindProperty("localOnly")?.boolValue ?? false;
                var arr = so.FindProperty("parameters");
                if (arr == null || !arr.isArray) continue;
                for (int i = 0; i < arr.arraySize; i++)
                {
                    var el = arr.GetArrayElementAtIndex(i);
                    var name = el.FindPropertyRelative("name")?.stringValue;
                    if (!string.IsNullOrEmpty(name))
                    {
                        Add(driverWrites, name, ctx.where + (localOnly ? " (local only)" : ""));
                        if (localOnly) localOnlyDriverWrites.Add(name);
                    }
                    if ((el.FindPropertyRelative("type")?.intValue ?? -1) == 3) // ChangeType.Copy
                        ctx.Read(el.FindPropertyRelative("source")?.stringValue);
                }
            }
        }

        (int present, int missing) EvaluateClip(AnimationClip clip)
        {
            if (clip == null) return (0, 0);
            if (clipCache.TryGetValue(clip, out var r)) return r;
            int present = 0, missing = 0;
            foreach (var b in AnimationUtility.GetCurveBindings(clip).Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip)))
            {
                if (b.type == typeof(Animator)) continue; // animated animator parameters, not an object
                if (AnimationUtility.GetAnimatedObject(root, b) != null) present++;
                else missing++;
            }
            r = (present, missing);
            clipCache[clip] = r;
            return r;
        }

        static void Add(Dictionary<string, List<string>> dict, string key, string value)
        {
            if (!dict.TryGetValue(key, out var list)) dict[key] = list = new List<string>();
            if (!list.Contains(value)) list.Add(value);
        }

    }

    /// <summary>
    /// Cheap analysis of the menu tree and the parameter list. Recomputed after every edit.
    /// </summary>
    public class GWMenuAnalysis
    {
        public ScriptableObject root;
        public ScriptableObject parametersAsset;
        public GWAvatarScan scan;
        public List<GWParam> parameters = new List<GWParam>();
        public readonly Dictionary<string, GWParam> paramByName = new Dictionary<string, GWParam>();
        /// <summary>Parameter → menu paths of the controls that use it (only menus reachable from the root).</summary>
        public readonly Dictionary<string, List<string>> menuUse = new Dictionary<string, List<string>>();
        public readonly HashSet<ScriptableObject> reachable = new HashSet<ScriptableObject>();
        readonly Dictionary<ScriptableObject, GWSeverity> subtreeWorst = new Dictionary<ScriptableObject, GWSeverity>();
        readonly Dictionary<ScriptableObject, List<GWControl>> controlsCache = new Dictionary<ScriptableObject, List<GWControl>>();
        public int usedBits, maxBits;
        /// <summary>Menus added during the build, null if the preview is off.</summary>
        public GWBuildMenus build;
        readonly Dictionary<ScriptableObject, GWBuildSource> foreign = new Dictionary<ScriptableObject, GWBuildSource>();

        public static GWMenuAnalysis Run(ScriptableObject root, ScriptableObject parametersAsset, GWAvatarScan scan, GWBuildMenus build = null)
        {
            var a = new GWMenuAnalysis { root = root, parametersAsset = parametersAsset, scan = scan };
            a.parameters = GWMenu.ReadParams(parametersAsset);
            foreach (var p in a.parameters)
                if (!a.paramByName.ContainsKey(p.name)) a.paramByName[p.name] = p;
            a.usedBits = GWMenu.SdkTotalCost(parametersAsset) ?? a.parameters.Sum(p => p.Cost);
            a.maxBits = GWMenu.MaxCost();
            if (root != null) a.Walk(root, "", new List<ScriptableObject>());
            if (root != null && build != null) a.AddBuildMenus(build);
            return a;
        }

        // ------------------------------------------------------------------ menus added during the build

        /// <summary>The component a menu comes from, null for the avatar's own menus.</summary>
        public GWBuildSource SourceOf(ScriptableObject menu) => menu != null && foreign.TryGetValue(menu, out var s) ? s : null;

        /// <summary>Number of entries stored in the menu asset itself, without previews.</summary>
        public int OwnCount(ScriptableObject menu) => Controls(menu).Count(c => !c.preview);

        void AddBuildMenus(GWBuildMenus b)
        {
            build = b;
            foreach (var kv in b.virtualMenus)
            {
                foreach (var c in kv.Value) c.preview = true;
                controlsCache[kv.Key] = new List<GWControl>(kv.Value);
            }
            // Modular Avatar runs before VRCFury, so its entries count as part of the avatar's menu there.
            int order = FirstSourceOrder;
            foreach (var s in b.sources.OrderBy(x => x.tool == GWBuildMenus.ModularAvatar ? 0 : 1))
            {
                int pos = s.tool == GWBuildMenus.ModularAvatar ? 0 : order++;
                var items = s.menu != null ? GWMenu.ReadControls(s.menu) : s.items;
                foreach (var c in items) { c.preview = true; c.source = s; c.buildOrder = pos; }
                var dest = s.target != null ? s.target : root;
                var key = "path:";
                foreach (var part in s.prefix)
                {
                    key += "/" + part;
                    var folder = FindSubMenu(dest, part);
                    if (folder == null)
                    {
                        var v = GWBuildMenus.VirtualMenu(key, part);
                        if (!controlsCache.ContainsKey(v)) controlsCache[v] = new List<GWControl>();
                        folder = new GWControl { name = part, type = (int)GWControlType.SubMenu, subMenu = v, preview = true, source = s, buildOrder = pos };
                        Controls(dest).Add(folder);
                    }
                    dest = folder.subMenu;
                }
                Merge(dest, items, s, new HashSet<ScriptableObject>());
            }
            if (b.changes.Count > 0) ApplyChanges(b);
            MarkForeign(root, "", null, new HashSet<ScriptableObject>());
        }

        // ------------------------------------------------------------------ entries moved during the build
        // Same steps as VRCFury: icons, then moves (icons again after each), sort, reorder.
        // Entries of the avatar's own menu stay in Controls, because they can only be edited there. Built holds
        // the menu as it looks after the build.

        const int NewFolderOrder = 1, FirstSourceOrder = 2;
        Dictionary<ScriptableObject, List<GWControl>> builtCache;

        List<GWControl> Built(ScriptableObject menu)
        {
            if (!builtCache.TryGetValue(menu, out var list)) builtCache[menu] = list = new List<GWControl>(Controls(menu));
            return list;
        }

        /// <summary>Indices into Controls(menu) in the order the entries have after the build. Without entries the build moves away.</summary>
        public List<int> View(ScriptableObject menu)
        {
            var controls = Controls(menu);
            if (builtCache == null || menu == null || !builtCache.TryGetValue(menu, out var built)) return Enumerable.Range(0, controls.Count).ToList();
            return built.Select(c => controls.IndexOf(c)).Where(i => i >= 0).ToList();
        }

        static string BuiltName(GWControl c) => c.buildName ?? c.name ?? "";

        static string Normalize(string name) =>
            System.Text.RegularExpressions.Regex.Replace(GWMenu.PlainName(name).ToLowerInvariant().Replace("\n", " ").Replace("\n", " "), @"\s\s+", " ").Trim();

        /// <summary>Entries with a name, found like VRCFury does: exact, ignoring case and rich text, then any part between rich text tags.</summary>
        List<GWControl> FindByName(ScriptableObject menu, string name, bool foldersOnly)
        {
            var all = Built(menu).Where(c => !foldersOnly || c.IsSubMenu).ToList();
            var found = all.Where(c => BuiltName(c) == name).ToList();
            var wanted = Normalize(name);
            if (found.Count > 0 || wanted.Length == 0) return found;
            found = all.Where(c => Normalize(BuiltName(c)) == wanted).ToList();
            if (found.Count > 0) return found;
            return all.Where(c => BuiltName(c).IndexOfAny(new[] { '<', '`' }) >= 0
                && System.Text.RegularExpressions.Regex.Replace(BuiltName(c), "<.*?>", "`").Split('`').Any(part => Normalize(part) == wanted)).ToList();
        }

        /// <summary>The menu at a path, null if it does not exist. With <paramref name="creator"/>, missing folders are added.</summary>
        ScriptableObject MenuAt(IEnumerable<string> path, GWBuildSource creator)
        {
            var current = root;
            var key = "move:";
            foreach (var part in path)
            {
                key += "/" + part;
                var name = part;
                int nth = 0, dup = name.IndexOf(".dup.", StringComparison.Ordinal);
                if (dup >= 0 && int.TryParse(name.Substring(dup + 5), out nth)) name = name.Substring(0, dup);
                var folder = FindByName(current, name, true).ElementAtOrDefault(nth);
                if (folder == null || folder.subMenu == null)
                {
                    if (creator == null || folder != null && !folder.preview) return null;
                    var v = GWBuildMenus.VirtualMenu(key, name);
                    controlsCache[v] = new List<GWControl>();
                    if (folder == null)
                    {
                        folder = new GWControl { name = name, type = (int)GWControlType.SubMenu, preview = true, source = creator, buildOrder = NewFolderOrder };
                        Built(current).Add(folder);
                        Controls(current).Add(folder);
                    }
                    folder.subMenu = v;
                }
                current = folder.subMenu;
            }
            return current;
        }

        (ScriptableObject menu, string name) ItemAt(string path, GWBuildSource creator)
        {
            var parts = GWBuildMenus.SplitPath(path);
            return (MenuAt(parts.Take(Math.Max(0, parts.Length - 1)), creator), parts.LastOrDefault() ?? "");
        }

        static string ShownPath(string path) => string.Join(" › ", new[] { T("root") }.Concat(GWBuildMenus.SplitPath(path).Select(GWMenu.PlainName)));

        void ApplyChanges(GWBuildMenus b)
        {
            builtCache = new Dictionary<ScriptableObject, List<GWControl>>();
            MarkForeign(root, "", null, new HashSet<ScriptableObject>(), false); // entries must know their source before they are moved
            var icons = b.changes.Where(x => x.kind == GWMenuChange.Kind.Icon).ToList();

            void ApplyIcons()
            {
                foreach (var ch in icons.ToList())
                {
                    var (menu, name) = ItemAt(ch.path, null);
                    if (menu == null) continue;
                    var found = FindByName(menu, name, false);
                    foreach (var c in found) c.buildIcon = ch.icon;
                    if (found.Count > 0) icons.Remove(ch);
                }
            }

            ApplyIcons();
            foreach (var ch in b.changes.Where(x => x.kind == GWMenuChange.Kind.Move))
                if (ApplyMove(ch)) ApplyIcons();

            var seen = new HashSet<ScriptableObject>();
            void Sort(ScriptableObject menu)
            {
                if (!seen.Add(menu)) return;
                var list = Built(menu);
                var sorted = list.OrderBy(c => c.buildOrder).ToList(); // stable
                list.Clear();
                list.AddRange(sorted);
                foreach (var c in sorted)
                    if (c.IsSubMenu && c.subMenu != null) Sort(c.subMenu);
            }
            Sort(root);

            foreach (var ch in b.changes.Where(x => x.kind == GWMenuChange.Kind.Reorder))
            {
                var (menu, name) = ItemAt(ch.path, null);
                if (menu == null) continue;
                var found = FindByName(menu, name, false);
                if (found.Count == 0) continue;
                var list = Built(menu);
                list.RemoveAll(found.Contains);
                int at = ch.position < 0 ? list.Count + ch.position : ch.position;
                list.InsertRange(Mathf.Clamp(at, 0, list.Count), found);
            }
        }

        /// <summary>An entry stored in the avatar's own menu asset, as opposed to one the build adds.</summary>
        bool IsOwn(ScriptableObject menu, GWControl c) => !c.preview && reachable.Contains(menu);

        bool ApplyMove(GWMenuChange ch)
        {
            var (from, fromName) = ItemAt(ch.path, null);
            if (from == null) return false;
            var found = FindByName(from, fromName, false);
            if (found.Count == 0) return false;
            if (ch.path == ch.to)
            {
                foreach (var c in found) c.buildName = fromName;
                return true;
            }

            Built(from).RemoveAll(found.Contains);
            bool delete = string.IsNullOrWhiteSpace(ch.to);
            var source = new GWBuildSource { tool = GWBuildMenus.VRCFury, component = ch.component };
            var (dest, toName) = delete ? (null, "") : ItemAt(ch.to, source);
            if (!delete && dest == null) dest = from; // cannot happen in VRCFury; keep the entry visible
            foreach (var c in found)
            {
                // a rename inside the own menu keeps the entry where it can be edited
                bool renameOnly = !delete && dest == from && IsOwn(from, c);
                if (IsOwn(from, c)) { if (!renameOnly) c.movedTo = delete ? "" : ShownPath(ch.to); }
                else
                {
                    Controls(from).Remove(c);
                    if (c.original != null) c.original.movedTo = delete ? "" : ShownPath(ch.to);
                }
                if (delete) continue;
                c.buildName = toName;
                var placed = renameOnly ? c : IsOwn(from, c) ? PreviewOf(c, source, ch.path) : c;
                AddMoved(dest, placed, new HashSet<(ScriptableObject, ScriptableObject)>());
                if (renameOnly && !Built(dest).Contains(c)) c.movedTo = ShownPath(ch.to); // merged into another folder
            }
            return true;
        }

        static GWControl PreviewOf(GWControl c, GWBuildSource source, string path)
        {
            var p = c.Clone();
            p.name = BuiltName(c);
            p.icon = c.buildIcon != null ? c.buildIcon : c.icon;
            p.preview = true;
            p.source = source;
            p.original = c;
            p.originalPath = ShownPath(path);
            p.buildOrder = c.buildOrder;
            return p;
        }

        /// <summary>Adds a moved entry to a menu. A sub-menu is combined with one of the same name.</summary>
        void AddMoved(ScriptableObject dest, GWControl c, HashSet<(ScriptableObject, ScriptableObject)> combined)
        {
            if (c.IsSubMenu && c.subMenu != null)
            {
                var folder = FindByName(dest, BuiltName(c), true).FirstOrDefault();
                if (folder != null && folder.subMenu != null)
                {
                    if (folder.subMenu == c.subMenu || !combined.Add((c.subMenu, folder.subMenu))) return;
                    foreach (var child in Built(c.subMenu).ToList())
                    {
                        var s = c.source ?? child.source ?? folder.source;
                        var copy = PreviewOf(child, child.source ?? s, "");
                        copy.original = child.original;
                        copy.originalPath = child.originalPath;
                        AddMoved(folder.subMenu, copy, combined);
                    }
                    return;
                }
            }
            if (!Built(dest).Contains(c)) Built(dest).Add(c);
            if (Controls(dest).Contains(c)) return;
            c.preview = true;
            Controls(dest).Add(c);
        }

        GWControl FindSubMenu(ScriptableObject menu, string name)
        {
            var wanted = GWMenu.PlainName(name).Trim();
            return Controls(menu).FirstOrDefault(c => c.IsSubMenu && c.subMenu != null && wanted.Length > 0
                && string.Equals(GWMenu.PlainName(c.name).Trim(), wanted, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Adds preview entries to a menu. Like VRCFury, sub-menus of the same name are combined.</summary>
        void Merge(ScriptableObject dest, List<GWControl> items, GWBuildSource s, HashSet<ScriptableObject> seen)
        {
            var existing = s.mergesByName ? Controls(dest).Where(c => c.IsSubMenu).ToList() : null;
            foreach (var c in items)
            {
                if (s.mergesByName && c.IsSubMenu && c.subMenu != null)
                {
                    var same = FindSubMenu(dest, c.name);
                    if (same != null && existing.Contains(same) && same.subMenu != c.subMenu && seen.Add(c.subMenu))
                    {
                        var children = GWMenu.ReadControls(c.subMenu);
                        foreach (var child in children) { child.preview = true; child.source = s; }
                        Merge(same.subMenu, children, s, seen);
                        continue;
                    }
                }
                Controls(dest).Add(c);
            }
        }

        void MarkForeign(ScriptableObject menu, string path, GWBuildSource s, HashSet<ScriptableObject> seen, bool countUse = true)
        {
            if (!seen.Add(menu)) return;
            bool own = reachable.Contains(menu);
            if (!own && s != null) foreign[menu] = s;
            foreach (var c in Controls(menu))
            {
                if (!own && c.source == null) c.source = s;
                var here = string.IsNullOrEmpty(path) ? GWMenu.PlainName(c.name) : path + " › " + GWMenu.PlainName(c.name);
                if (countUse && c.source != null && c.original == null)
                    foreach (var p in c.ReferencedParameters())
                    {
                        if (!menuUse.TryGetValue(p, out var list)) menuUse[p] = list = new List<string>();
                        var text = here + " (" + T("pvBadge") + ")";
                        if (!list.Contains(text)) list.Add(text);
                    }
                if (c.IsSubMenu && c.subMenu != null) MarkForeign(c.subMenu, here, c.source, seen, countUse);
            }
        }

        /// <summary>A parameter of the avatar or, for entries added during the build, of the tool that adds them.</summary>
        public GWParam FindParam(string name, GWBuildSource s)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (s != null && s.parameters.TryGetValue(name, out var p)) return p;
            if (paramByName.TryGetValue(name, out p)) return p;
            return build != null && build.globalParameters.TryGetValue(name, out p) ? p : null;
        }

        public List<GWControl> Controls(ScriptableObject menu)
        {
            if (menu == null) return new List<GWControl>();
            if (!controlsCache.TryGetValue(menu, out var list)) controlsCache[menu] = list = GWMenu.ReadControls(menu);
            return list;
        }

        void Walk(ScriptableObject menu, string path, List<ScriptableObject> stack)
        {
            reachable.Add(menu);
            stack.Add(menu);
            foreach (var c in Controls(menu))
            {
                var here = string.IsNullOrEmpty(path) ? c.name : path + " › " + c.name;
                foreach (var p in c.ReferencedParameters())
                {
                    if (!menuUse.TryGetValue(p, out var list)) menuUse[p] = list = new List<string>();
                    if (!list.Contains(here)) list.Add(here);
                }
                if (c.IsSubMenu && c.subMenu != null && !stack.Contains(c.subMenu)) Walk(c.subMenu, here, stack);
            }
            stack.RemoveAt(stack.Count - 1);
        }

        public bool InMenu(string param) => menuUse.ContainsKey(param);

        // ------------------------------------------------------------------ issues per control

        public List<GWIssue> Issues(GWControl c)
        {
            var list = new List<GWIssue>();
            if (c.source != null)
            {
                // Entries of other tools often look odd on purpose (buttons that are only labels, …).
                if (c.IsSubMenu && c.subMenu == null) list.Add(new GWIssue(GWSeverity.Warning, T("issNoSub")));
                // Parameters of entries a component defines get their names during the build.
                if (c.source.menu != null)
                    foreach (var p in c.ReferencedParameters().Distinct())
                        if (!GWMenu.BuiltIns.Contains(p) && FindParam(p, c.source) == null)
                            list.Add(new GWIssue(GWSeverity.Warning, T("pvParamMissing", p, c.source.Title)));
                return list;
            }
            switch ((GWControlType)c.type)
            {
                case GWControlType.SubMenu:
                    if (c.subMenu == null) list.Add(new GWIssue(GWSeverity.Error, T("issNoSub")));
                    else
                    {
                        int n = OwnCount(c.subMenu);
                        if (Controls(c.subMenu).Count == 0) list.Add(new GWIssue(GWSeverity.Warning, T("issEmptySub")));
                        else if (n > GWMenu.MaxControls) list.Add(new GWIssue(GWSeverity.Error, T("issTooMany", n)));
                    }
                    break;
                case GWControlType.Button:
                case GWControlType.Toggle:
                    if (string.IsNullOrEmpty(c.parameter)) list.Add(new GWIssue(GWSeverity.Error, T("issNoParam")));
                    break;
                case GWControlType.TwoAxisPuppet:
                case GWControlType.FourAxisPuppet:
                case GWControlType.RadialPuppet:
                    if (c.subParameters.All(string.IsNullOrEmpty)) list.Add(new GWIssue(GWSeverity.Error, T("issNoSubParams")));
                    break;
                default:
                    list.Add(new GWIssue(GWSeverity.Info, T("issUnknownType", c.type)));
                    break;
            }

            foreach (var p in c.ReferencedParameters().Distinct())
            {
                if (GWMenu.BuiltIns.Contains(p)) continue;
                if (!paramByName.TryGetValue(p, out var gp))
                {
                    if (build != null && build.globalParameters.ContainsKey(p)) continue;
                    list.Add(new GWIssue(GWSeverity.Error, T("issParamMissing", p)));
                    continue;
                }
                if (c.IsPuppet && c.subParameters.Contains(p) && gp.valueType != (int)GWValueType.Float)
                    list.Add(new GWIssue(GWSeverity.Warning, T("issNeedFloat", p)));
                if (scan == null) continue;
                bool anim = scan.animatorUse.ContainsKey(p);
                bool comp = scan.componentUse.ContainsKey(p);
                if (!anim && !comp)
                    list.Add(new GWIssue(GWSeverity.Warning, T("issParamUnused", p)));
                else if (anim && !comp && scan.deadAnimations.Contains(p))
                    list.Add(new GWIssue(GWSeverity.Warning, T("issDeadAnim", p)));
            }
            return list;
        }

        public GWSeverity Worst(GWControl c)
        {
            var w = GWSeverity.None;
            foreach (var i in Issues(c)) if (i.severity > w) w = i.severity;
            return w;
        }

        /// <summary>Worst severity of a control including everything below it (for the tree filter and badges).</summary>
        public GWSeverity WorstWithSubtree(GWControl c)
        {
            var w = Worst(c);
            if (c.IsSubMenu && c.subMenu != null)
            {
                var s = SubtreeWorst(c.subMenu, new HashSet<ScriptableObject>());
                if (s > w) w = s;
            }
            return w;
        }

        GWSeverity SubtreeWorst(ScriptableObject menu, HashSet<ScriptableObject> stack)
        {
            if (subtreeWorst.TryGetValue(menu, out var cached)) return cached;
            if (!stack.Add(menu)) return GWSeverity.None;
            var w = GWSeverity.None;
            foreach (var c in Controls(menu))
            {
                var s = Worst(c);
                if (c.IsSubMenu && c.subMenu != null)
                {
                    var sub = SubtreeWorst(c.subMenu, stack);
                    if (sub > s) s = sub;
                }
                if (s > w) w = s;
            }
            stack.Remove(menu);
            subtreeWorst[menu] = w;
            return w;
        }

        // ------------------------------------------------------------------ unsync candidates

        /// <summary>
        /// Notes about a parameter that is about to be unsynced. caution = true means unsyncing may break
        /// something for other players, so the parameter is not pre-selected.
        /// </summary>
        public List<(string text, bool caution)> UnsyncNotes(string p)
        {
            var notes = new List<(string, bool)>();
            if (scan != null)
            {
                if (scan.localOnlyDriverWrites.Contains(p))
                    notes.Add((T("noteDriverLocal", string.Join(", ", scan.driverWrites[p])), true));
                else if (scan.driverWrites.TryGetValue(p, out var dw))
                    notes.Add((T("noteDriver", string.Join(", ", dw)), false));
                if (scan.componentUse.TryGetValue(p, out var cu))
                    notes.Add((T("noteComponent", string.Join(", ", cu.Take(3)) + (cu.Count > 3 ? " …" : "")), true));
                if (scan.animatorUse.ContainsKey(p))
                    notes.Add((T("noteAnimStays"), false));
                else if (!scan.componentUse.ContainsKey(p) && !scan.driverWrites.ContainsKey(p))
                    notes.Add((T("noteUnusedEverywhere"), false));
            }
            if (LooksLikeOsc(p)) notes.Add((T("noteOsc"), true));
            return notes;
        }

        /// <summary>Names typically set from outside via OSC (face tracking, external tools). Those need sync without any menu.</summary>
        public static bool LooksLikeOsc(string p)
        {
            return p.StartsWith("FT/", StringComparison.Ordinal) || p.StartsWith("v2/", StringComparison.Ordinal)
                || p.StartsWith("OSC", StringComparison.OrdinalIgnoreCase) || p.IndexOf("/OSC", StringComparison.OrdinalIgnoreCase) >= 0
                || p.StartsWith("VRCOSC", StringComparison.Ordinal) || p.StartsWith("VRCFT", StringComparison.Ordinal);
        }
    }
}
