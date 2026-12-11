using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Gireisonworks.MenuEditor
{
    /// <summary>One component on the avatar that adds menu entries during the build (VRCFury, Modular Avatar).</summary>
    public class GWBuildSource
    {
        public string tool;
        public Component component;
        /// <summary>Menu asset the component adds. Null when the entries are defined by the component itself.</summary>
        public ScriptableObject menu;
        /// <summary>Entries defined by the component itself (VRCFury Toggle, Modular Avatar Menu Item).</summary>
        public List<GWControl> items;
        public string[] prefix = new string[0];
        /// <summary>Menu the entries are added to. Null = root menu.</summary>
        public ScriptableObject target;
        public bool mergesByName;
        public readonly Dictionary<string, GWParam> parameters = new Dictionary<string, GWParam>();

        public string Title => component != null ? component.gameObject.name : tool;
    }

    /// <summary>A VRCFury component that rearranges the finished menu.</summary>
    public class GWMenuChange
    {
        public enum Kind { Move, Reorder, Icon }
        public Kind kind;
        public Component component;
        public string path, to;
        public int position;
        public Texture2D icon;
    }

    /// <summary>
    /// Finds the menus that VRCFury and Modular Avatar add to the avatar during the build. Reads the components through
    /// SerializedObject, so neither tool is a dependency. The result is an estimate for display, not the real build.
    /// </summary>
    public class GWBuildMenus
    {
        public const string VRCFury = "VRCFury", ModularAvatar = "Modular Avatar";

        public readonly List<GWBuildSource> sources = new List<GWBuildSource>();
        /// <summary>Entries moved, renamed, removed or reordered during the build, in build order.</summary>
        public readonly List<GWMenuChange> changes = new List<GWMenuChange>();
        /// <summary>Contents of sub-menus that only exist during the build. The key is an empty in-memory menu.</summary>
        public readonly Dictionary<ScriptableObject, List<GWControl>> virtualMenus = new Dictionary<ScriptableObject, List<GWControl>>();
        /// <summary>Parameters the build adds and that keep their name, so the avatar's own menus can use them.</summary>
        public readonly Dictionary<string, GWParam> globalParameters = new Dictionary<string, GWParam>();
        /// <summary>The avatar has VRCFury SPS sockets. Their menu is not part of the preview.</summary>
        public bool hasSps;
        string nextText;
        Texture2D nextIcon;
        readonly Dictionary<string, int> addedBits = new Dictionary<string, int>();

        // Kept between runs, so the navigation path of the window stays valid.
        static readonly Dictionary<string, ScriptableObject> virtualCache = new Dictionary<string, ScriptableObject>();
        // Modular Avatar parameters belong to everything the tool adds.
        readonly Dictionary<string, GWParam> maParameters = new Dictionary<string, GWParam>();

        // ------------------------------------------------------------------ pages
        // VRChat shows 8 entries at most. Longer menus are split: 7 entries and a button that leads to the next page.

        const int PerPage = GWMenu.MaxControls - 1;

        public static int PageCount(int entries) => entries <= GWMenu.MaxControls ? 1 : 1 + Mathf.CeilToInt((entries - GWMenu.MaxControls) / (float)PerPage);
        public static int PageStart(int page) => page * PerPage;
        public static int PageOf(int index, int entries) => Mathf.Clamp(index / PerPage, 0, PageCount(entries) - 1);

        /// <summary>The entry that leads to the next page ("Next" in VRCFury, "More" in Modular Avatar).</summary>
        public GWControl NextControl()
        {
            var s = sources.FirstOrDefault(x => x.tool == VRCFury) ?? sources.FirstOrDefault();
            return new GWControl
            {
                name = s == null || s.tool == VRCFury ? (string.IsNullOrEmpty(nextText) ? "Next" : nextText) : "More",
                icon = nextIcon, type = (int)GWControlType.SubMenu, preview = true, source = s,
            };
        }

        public int ExtraBits(IDictionary<string, GWParam> own) => addedBits.Where(kv => !own.ContainsKey(kv.Key)).Sum(kv => kv.Value);

        public static GWBuildMenus Run(GameObject root)
        {
            var b = new GWBuildMenus();
            if (root == null) return b;
            try { b.Collect(root); }
            catch (Exception e) { Debug.LogWarning("[Gireisonworks Menu Editor] Build menu preview incomplete: " + e); }
            return b;
        }

        public static ScriptableObject VirtualMenu(string key, string name)
        {
            if (!virtualCache.TryGetValue(key, out var m) || m == null)
            {
                m = ScriptableObject.CreateInstance(GWMenu.MenuType);
                m.hideFlags = HideFlags.HideAndDontSave;
                virtualCache[key] = m;
            }
            m.name = string.IsNullOrEmpty(name) ? "Menu" : name;
            return m;
        }

        void Collect(GameObject root)
        {
            var comps = root.GetComponentsInChildren<MonoBehaviour>(true).Where(c => c != null && !IsEditorOnly(c.transform, root.transform)).ToList();

            // installers pulled in by an "MA Menu Install Target" are not installed on their own
            var targeted = new HashSet<Object>();
            foreach (var c in comps)
                if (TypeName(c) == MaPrefix + "ModularAvatarMenuInstallTarget")
                {
                    var inst = new SerializedObject(c).FindProperty("installer")?.objectReferenceValue;
                    if (inst != null) targeted.Add(inst);
                }

            foreach (var c in comps)
            {
                var tn = TypeName(c);
                if (tn == "VF.Model.VRCFury") ReadVrcFury(c);
                else if (tn == "VF.Component.VRCFuryHapticSocket") hasSps = true;
                else if (tn == MaPrefix + "ModularAvatarParameters") ReadMaParameters(c);
                else if (tn == MaPrefix + "ModularAvatarMenuInstaller" && c.enabled && !targeted.Contains(c)) ReadMaInstaller(c);
            }
            foreach (var s in sources.Where(s => s.tool == ModularAvatar))
                foreach (var kv in maParameters) s.parameters[kv.Key] = kv.Value;
        }

        static string TypeName(Component c) => c.GetType().FullName ?? "";

        static bool IsEditorOnly(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent)
                if (t.CompareTag("EditorOnly")) return true;
            return false;
        }

        void AddBits(GWParam p)
        {
            if (p.synced) addedBits[p.name] = p.Cost;
        }

        // ------------------------------------------------------------------ VRCFury

        void ReadVrcFury(Component comp)
        {
            var so = new SerializedObject(comp);
            ReadFeature(comp, so.FindProperty("content"));
            var old = so.FindProperty("config.features"); // components saved by very old VRCFury versions
            if (old != null && old.isArray)
                for (int i = 0; i < old.arraySize; i++) ReadFeature(comp, old.GetArrayElementAtIndex(i));
        }

        void ReadFeature(Component comp, SerializedProperty p)
        {
            if (p == null || p.propertyType != SerializedPropertyType.ManagedReference) return;
            var type = p.managedReferenceFullTypename ?? "";
            if (type.EndsWith(".FullController", StringComparison.Ordinal)) ReadFullController(comp, p);
            else if (type.EndsWith(".Toggle", StringComparison.Ordinal)) ReadToggle(comp, p);
            else if (type.EndsWith(".OverrideMenuSettings", StringComparison.Ordinal))
            {
                nextText = p.FindPropertyRelative("nextText")?.stringValue;
                nextIcon = Wrapped(p.FindPropertyRelative("nextIcon")) as Texture2D;
            }
            else if (type.EndsWith(".MoveMenuItem", StringComparison.Ordinal))
                changes.Add(new GWMenuChange
                {
                    kind = GWMenuChange.Kind.Move, component = comp,
                    path = p.FindPropertyRelative("fromPath")?.stringValue, to = p.FindPropertyRelative("toPath")?.stringValue,
                });
            else if (type.EndsWith(".ReorderMenuItem", StringComparison.Ordinal))
                changes.Add(new GWMenuChange
                {
                    kind = GWMenuChange.Kind.Reorder, component = comp,
                    path = p.FindPropertyRelative("path")?.stringValue, position = p.FindPropertyRelative("position")?.intValue ?? 0,
                });
            else if (type.EndsWith(".SetIcon", StringComparison.Ordinal))
                changes.Add(new GWMenuChange
                {
                    kind = GWMenuChange.Kind.Icon, component = comp,
                    path = p.FindPropertyRelative("path")?.stringValue, icon = Wrapped(p.FindPropertyRelative("icon")) as Texture2D,
                });
        }

        void ReadFullController(Component comp, SerializedProperty p)
        {
            var parms = new List<GWParam>();
            foreach (var e in Elements(p.FindPropertyRelative("prms")))
                if (Wrapped(e.FindPropertyRelative("parameters")) is ScriptableObject asset && GWMenu.IsParams(asset))
                    parms.AddRange(GWMenu.ReadParams(asset));

            bool hasBase = Elements(p.FindPropertyRelative("controllers")).Any(e => e.FindPropertyRelative("type")?.intValue == 0);
            bool gogo = hasBase && parms.Any(x => x.name == "Go/Locomotion"); // same test as in VRCFury
            var globals = Elements(p.FindPropertyRelative("globalParams")).Select(e => e.stringValue).ToList();
            bool allGlobal = p.FindPropertyRelative("allNonsyncedAreGlobal")?.boolValue ?? false;

            foreach (var x in parms)
            {
                bool global = gogo ? x.name.StartsWith("Go/", StringComparison.Ordinal) : IsGlobal(x.name, globals, allGlobal && !x.synced);
                if (global) globalParameters[x.name] = x;
                if (x.synced) addedBits[global ? x.name : gogo ? "Go/" + x.name : comp.GetInstanceID() + "/" + x.name] = x.Cost;
            }

            foreach (var e in Elements(p.FindPropertyRelative("menus")))
            {
                var wrapper = e.FindPropertyRelative("menu");
                if (!(Wrapped(wrapper) is ScriptableObject menu) || !GWMenu.IsMenu(menu)) continue;
                var src = new GWBuildSource
                {
                    tool = VRCFury, component = comp, menu = menu, mergesByName = true,
                    prefix = SplitPath(e.FindPropertyRelative("prefix")?.stringValue),
                };
                foreach (var x in parms) src.parameters[x.name] = x;
                sources.Add(src);
            }
        }

        static bool IsGlobal(string name, List<string> globals, bool start)
        {
            bool result = start;
            foreach (var entry in globals)
            {
                var g = entry ?? "";
                bool negative = g.StartsWith("!", StringComparison.Ordinal);
                if (negative) g = g.Substring(1);
                bool wildcard = g.EndsWith("*", StringComparison.Ordinal);
                if (wildcard) g = g.Substring(0, g.Length - 1);
                if (name != g && !(wildcard && name.StartsWith(g, StringComparison.Ordinal))) continue;
                if (negative) return false;
                result = true;
            }
            return result;
        }

        void ReadToggle(Component comp, SerializedProperty p)
        {
            var path = SplitPath(p.FindPropertyRelative("name")?.stringValue);
            var icon = p.FindPropertyRelative("enableIcon")?.boolValue == true ? Wrapped(p.FindPropertyRelative("icon")) as Texture2D : null;
            if (path.Length == 0 && icon == null) return;
            bool slider = p.FindPropertyRelative("slider")?.boolValue ?? false;
            bool global = p.FindPropertyRelative("useGlobalParam")?.boolValue ?? false;
            var param = global ? p.FindPropertyRelative("globalParam")?.stringValue ?? "" : "";

            var c = new GWControl { name = path.Length > 0 ? path[path.Length - 1] : "", icon = icon, value = 1f };
            c.type = (int)(slider ? GWControlType.RadialPuppet : p.FindPropertyRelative("holdButton")?.boolValue == true ? GWControlType.Button : GWControlType.Toggle);
            if (slider) c.subParameters.Add(param); else c.parameter = param;

            sources.Add(new GWBuildSource
            {
                tool = VRCFury, component = comp, mergesByName = true, items = new List<GWControl> { c },
                prefix = path.Take(Math.Max(0, path.Length - 1)).ToArray(),
            });
            var gp = new GWParam { name = param.Length > 0 ? param : comp.GetInstanceID() + "/toggle", valueType = (int)(slider ? GWValueType.Float : GWValueType.Bool), synced = true };
            if (param.Length > 0) globalParameters[param] = gp;
            AddBits(gp);
        }

        static IEnumerable<SerializedProperty> Elements(SerializedProperty arr)
        {
            if (arr == null || !arr.isArray) yield break;
            for (int i = 0; i < arr.arraySize; i++) yield return arr.GetArrayElementAtIndex(i);
        }

        /// <summary>Asset behind a VRCFury reference. Falls back to the stored GUID like VRCFury does.</summary>
        static Object Wrapped(SerializedProperty wrapper)
        {
            var o = wrapper?.FindPropertyRelative("objRef")?.objectReferenceValue;
            if (o != null) return o;
            var id = wrapper?.FindPropertyRelative("id")?.stringValue;
            if (string.IsNullOrEmpty(id)) return null;
            var path = AssetDatabase.GUIDToAssetPath(id.Split('|')[0].Split(':')[0]);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadMainAssetAtPath(path);
        }

        public static string[] SplitPath(string path) => string.IsNullOrWhiteSpace(path)
            ? new string[0]
            : Regex.Split(path, @"(?<!\\)/").Select(s => s.Replace("\\/", "/")).ToArray();

        // ------------------------------------------------------------------ Modular Avatar

        const string MaPrefix = "nadena.dev.modular_avatar.core.";

        void ReadMaParameters(Component comp)
        {
            foreach (var e in Elements(new SerializedObject(comp).FindProperty("parameters")))
            {
                int sync = e.FindPropertyRelative("syncType")?.intValue ?? 0; // 0 not synced, 1 Int, 2 Float, 3 Bool
                if (e.FindPropertyRelative("isPrefix")?.boolValue == true) continue;
                var name = e.FindPropertyRelative("nameOrPrefix")?.stringValue;
                if (string.IsNullOrEmpty(name)) continue;
                var p = new GWParam
                {
                    name = name,
                    valueType = (int)(sync == 1 ? GWValueType.Int : sync == 2 ? GWValueType.Float : GWValueType.Bool),
                    synced = sync != 0 && e.FindPropertyRelative("localOnly")?.boolValue != true,
                    saved = e.FindPropertyRelative("saved")?.boolValue ?? false,
                    defaultValue = e.FindPropertyRelative("defaultValue")?.floatValue ?? 0f,
                };
                maParameters[name] = p;
                var remap = e.FindPropertyRelative("remapTo")?.stringValue;
                bool isInternal = e.FindPropertyRelative("internalParameter")?.boolValue ?? false;
                if (!isInternal) globalParameters[string.IsNullOrEmpty(remap) ? name : remap] = p;
                if (p.synced) addedBits[string.IsNullOrEmpty(remap) ? name : remap] = p.Cost;
            }
        }

        void ReadMaInstaller(Component comp)
        {
            var so = new SerializedObject(comp);
            var src = new GWBuildSource { tool = ModularAvatar, component = comp, target = so.FindProperty("installTargetMenu")?.objectReferenceValue as ScriptableObject };
            var controls = InstallerControls(comp, so, src, new HashSet<Object>());
            if (src.menu == null) src.items = controls;
            if (src.menu != null || controls.Count > 0) sources.Add(src);
        }

        List<GWControl> InstallerControls(Component comp, SerializedObject so, GWBuildSource src, HashSet<Object> seen)
        {
            if (!seen.Add(comp)) return new List<GWControl>();
            foreach (var c in comp.GetComponents<MonoBehaviour>())
            {
                if (c == null || !IsMenuSource(c)) continue;
                return SourceControls(c, seen);
            }
            var menu = so.FindProperty("menuToAppend")?.objectReferenceValue as ScriptableObject;
            if (menu == null) return new List<GWControl>();
            if (src != null) src.menu = menu;
            return GWMenu.ReadControls(menu);
        }

        static bool IsMenuSource(Component c)
        {
            var tn = TypeName(c);
            return tn == MaPrefix + "ModularAvatarMenuItem" || tn == MaPrefix + "ModularAvatarMenuGroup" || tn == MaPrefix + "ModularAvatarMenuInstallTarget";
        }

        List<GWControl> SourceControls(Component c, HashSet<Object> seen)
        {
            var so = new SerializedObject(c);
            var tn = TypeName(c);
            if (tn.EndsWith("InstallTarget", StringComparison.Ordinal))
            {
                var inst = so.FindProperty("installer")?.objectReferenceValue as Component;
                return inst == null ? new List<GWControl>() : InstallerControls(inst, new SerializedObject(inst), null, seen);
            }
            if (tn.EndsWith("MenuGroup", StringComparison.Ordinal))
                return ChildControls(so.FindProperty("targetObject")?.objectReferenceValue as GameObject ?? c.gameObject, seen);

            var el = so.FindProperty("Control");
            if (el == null || !seen.Add(c)) return new List<GWControl>();
            var ctl = GWControl.Read(el);
            var label = so.FindProperty("label")?.stringValue;
            ctl.name = string.IsNullOrEmpty(label) ? c.gameObject.name : label;
            if (ctl.IsSubMenu && (so.FindProperty("MenuSource")?.intValue ?? 0) == 1)
            {
                var holder = so.FindProperty("menuSource_otherObjectChildren")?.objectReferenceValue as GameObject ?? c.gameObject;
                var sub = VirtualMenu("ma:" + c.GetInstanceID(), ctl.name);
                virtualMenus[sub] = ChildControls(holder, seen);
                ctl.subMenu = sub;
            }
            return new List<GWControl> { ctl };
        }

        List<GWControl> ChildControls(GameObject parent, HashSet<Object> seen)
        {
            var list = new List<GWControl>();
            foreach (Transform t in parent.transform)
            {
                if (!t.gameObject.activeSelf) continue;
                foreach (var c in t.GetComponents<MonoBehaviour>())
                    if (c != null && c.enabled && IsMenuSource(c)) { list.AddRange(SourceControls(c, seen)); break; }
            }
            return list;
        }

    }
}
