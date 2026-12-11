using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Gireisonworks.MenuEditor
{
    /// <summary>VRChat control types (values of VRCExpressionsMenu.Control.ControlType).</summary>
    public enum GWControlType { Button = 101, Toggle = 102, SubMenu = 103, TwoAxisPuppet = 201, FourAxisPuppet = 202, RadialPuppet = 203 }

    /// <summary>VRChat parameter value types (VRCExpressionParameters.ValueType).</summary>
    public enum GWValueType { Int = 0, Float = 1, Bool = 2 }

    public class GWLabel
    {
        public string name = "";
        public Texture2D icon;
    }

    /// <summary>
    /// Plain copy of a VRCExpressionsMenu.Control. Used for the clipboard, for moving entries between menus
    /// and for the analysis. Read/written through SerializedProperty, so the tool has no hard SDK dependency.
    /// </summary>
    public class GWControl
    {
        public string name = "";
        public Texture2D icon;
        public int type = (int)GWControlType.Toggle;
        public string parameter = "";
        public float value = 1f;
        public int style;
        public ScriptableObject subMenu;
        public List<string> subParameters = new List<string>();
        public List<GWLabel> labels = new List<GWLabel>();

        // Preview of menus added during the build (filled by GWMenuAnalysis, never written to an asset):
        /// <summary>The component this entry comes from, null for entries of the avatar's own menu.</summary>
        public GWBuildSource source;
        /// <summary>True if the build adds this entry to the menu, so the menu asset shown does not contain it.</summary>
        public bool preview;
        /// <summary>Name and icon after the build, null if the build does not change them.</summary>
        public string buildName;
        public Texture2D buildIcon;
        /// <summary>Where the build moves this entry of the avatar's own menu. Empty = removed, null = stays.</summary>
        public string movedTo;
        /// <summary>For a preview of a moved entry: the entry of the avatar's own menu, and the path it is stored at.</summary>
        public GWControl original;
        public string originalPath;
        /// <summary>Sort position VRCFury gives the entry (0 = avatar's own menu).</summary>
        public int buildOrder;

        public bool IsSubMenu => type == (int)GWControlType.SubMenu;
        public bool IsPuppet => type == (int)GWControlType.TwoAxisPuppet || type == (int)GWControlType.FourAxisPuppet || type == (int)GWControlType.RadialPuppet;
        public bool IsButtonOrToggle => type == (int)GWControlType.Button || type == (int)GWControlType.Toggle;

        /// <summary>All parameter names this control reads or writes (main parameter + puppet sub-parameters).</summary>
        public IEnumerable<string> ReferencedParameters()
        {
            if (!string.IsNullOrEmpty(parameter)) yield return parameter;
            foreach (var s in subParameters)
                if (!string.IsNullOrEmpty(s)) yield return s;
        }

        public static GWControl Read(SerializedProperty el)
        {
            var c = new GWControl
            {
                name = el.FindPropertyRelative("name")?.stringValue ?? "",
                icon = el.FindPropertyRelative("icon")?.objectReferenceValue as Texture2D,
                type = el.FindPropertyRelative("type")?.intValue ?? (int)GWControlType.Toggle,
                parameter = el.FindPropertyRelative("parameter")?.FindPropertyRelative("name")?.stringValue ?? "",
                value = el.FindPropertyRelative("value")?.floatValue ?? 0f,
                style = el.FindPropertyRelative("style")?.intValue ?? 0,
                subMenu = el.FindPropertyRelative("subMenu")?.objectReferenceValue as ScriptableObject,
            };
            var sp = el.FindPropertyRelative("subParameters");
            if (sp != null && sp.isArray)
                for (int i = 0; i < sp.arraySize; i++)
                    c.subParameters.Add(sp.GetArrayElementAtIndex(i).FindPropertyRelative("name")?.stringValue ?? "");
            var lp = el.FindPropertyRelative("labels");
            if (lp != null && lp.isArray)
                for (int i = 0; i < lp.arraySize; i++)
                {
                    var l = lp.GetArrayElementAtIndex(i);
                    c.labels.Add(new GWLabel
                    {
                        name = l.FindPropertyRelative("name")?.stringValue ?? "",
                        icon = l.FindPropertyRelative("icon")?.objectReferenceValue as Texture2D,
                    });
                }
            return c;
        }

        public void Write(SerializedProperty el)
        {
            Set(el, "name", p => p.stringValue = name ?? "");
            Set(el, "icon", p => p.objectReferenceValue = icon);
            Set(el, "type", p => p.intValue = type);
            var pp = el.FindPropertyRelative("parameter")?.FindPropertyRelative("name");
            if (pp != null) pp.stringValue = parameter ?? "";
            Set(el, "value", p => p.floatValue = value);
            Set(el, "style", p => p.intValue = style);
            Set(el, "subMenu", p => p.objectReferenceValue = subMenu);
            var sp = el.FindPropertyRelative("subParameters");
            if (sp != null && sp.isArray)
            {
                sp.arraySize = subParameters.Count;
                for (int i = 0; i < subParameters.Count; i++)
                {
                    var n = sp.GetArrayElementAtIndex(i).FindPropertyRelative("name");
                    if (n != null) n.stringValue = subParameters[i] ?? "";
                }
            }
            var lp = el.FindPropertyRelative("labels");
            if (lp != null && lp.isArray)
            {
                lp.arraySize = labels.Count;
                for (int i = 0; i < labels.Count; i++)
                {
                    var l = lp.GetArrayElementAtIndex(i);
                    Set(l, "name", p => p.stringValue = labels[i].name ?? "");
                    Set(l, "icon", p => p.objectReferenceValue = labels[i].icon);
                }
            }
        }

        public GWControl Clone()
        {
            var c = (GWControl)MemberwiseClone();
            c.source = null;
            c.preview = false;
            c.buildName = null;
            c.buildIcon = null;
            c.movedTo = null;
            c.original = null;
            c.originalPath = null;
            c.buildOrder = 0;
            c.subParameters = new List<string>(subParameters);
            c.labels = labels.Select(l => new GWLabel { name = l.name, icon = l.icon }).ToList();
            return c;
        }

        /// <summary>Number of sub-parameters / labels VRChat expects for a control type.</summary>
        public static (int subParams, int labels) SlotsFor(int type)
        {
            switch ((GWControlType)type)
            {
                case GWControlType.TwoAxisPuppet: return (2, 4);
                case GWControlType.FourAxisPuppet: return (4, 4);
                case GWControlType.RadialPuppet: return (1, 0);
                default: return (0, 0);
            }
        }

        public void ResizeForType()
        {
            var (s, l) = SlotsFor(type);
            while (subParameters.Count < s) subParameters.Add("");
            if (subParameters.Count > s) subParameters.RemoveRange(s, subParameters.Count - s);
            while (labels.Count < l) labels.Add(new GWLabel());
            if (labels.Count > l) labels.RemoveRange(l, labels.Count - l);
        }

        static void Set(SerializedProperty el, string name, Action<SerializedProperty> set)
        {
            var p = el.FindPropertyRelative(name);
            if (p != null) set(p);
        }
    }

    /// <summary>One entry of a VRCExpressionParameters asset.</summary>
    public class GWParam
    {
        public int index;
        public string name;
        public int valueType;
        public bool synced;
        public bool saved;
        public float defaultValue;

        /// <summary>Sync bits this parameter occupies (0 when not synced).</summary>
        public int Cost => synced ? GWMenu.TypeCost(valueType) : 0;
    }

    /// <summary>Access to VRChat menu / parameter assets via SerializedObject (no compile-time SDK dependency).</summary>
    public static class GWMenu
    {
        public const int MaxControls = 8;
        public const string MenuTypeName = "VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu";
        public const string ParamsTypeName = "VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionParameters";
        public const string DescriptorTypeName = "VRC.SDK3.Avatars.Components.VRCAvatarDescriptor";

        static Type menuType, paramsType, descriptorType;
        static bool typesSearched;

        public static Type MenuType { get { SearchTypes(); return menuType; } }
        public static Type ParamsType { get { SearchTypes(); return paramsType; } }
        public static Type DescriptorType { get { SearchTypes(); return descriptorType; } }

        static void SearchTypes()
        {
            if (typesSearched && menuType != null) return;
            typesSearched = true;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (menuType == null) menuType = asm.GetType(MenuTypeName, false);
                if (paramsType == null) paramsType = asm.GetType(ParamsTypeName, false);
                if (descriptorType == null) descriptorType = asm.GetType(DescriptorTypeName, false);
            }
        }

        /// <summary>Menu name without rich text tags.</summary>
        public static string PlainName(string name) => string.IsNullOrEmpty(name) ? "" : System.Text.RegularExpressions.Regex.Replace(name, "<[^<>]*>", "");

        public static bool IsMenu(Object o) => o != null && o.GetType().FullName == MenuTypeName;
        public static bool IsParams(Object o) => o != null && o.GetType().FullName == ParamsTypeName;

        public static Component FindDescriptor(GameObject go)
        {
            if (go == null) return null;
            return go.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().FullName == DescriptorTypeName);
        }

        /// <summary>Reads expressionsMenu / expressionParameters from an avatar descriptor.</summary>
        public static (ScriptableObject menu, ScriptableObject parameters) ReadDescriptor(Component descriptor)
        {
            if (descriptor == null) return (null, null);
            var so = new SerializedObject(descriptor);
            return (so.FindProperty("expressionsMenu")?.objectReferenceValue as ScriptableObject,
                    so.FindProperty("expressionParameters")?.objectReferenceValue as ScriptableObject);
        }

        // ------------------------------------------------------------------ menus

        public static SerializedProperty ControlsProp(SerializedObject so)
        {
            var p = so.FindProperty("controls");
            return p != null && p.isArray ? p : null;
        }

        public static List<GWControl> ReadControls(ScriptableObject menu)
        {
            var list = new List<GWControl>();
            if (menu == null) return list;
            var arr = ControlsProp(new SerializedObject(menu));
            if (arr == null) return list;
            for (int i = 0; i < arr.arraySize; i++) list.Add(GWControl.Read(arr.GetArrayElementAtIndex(i)));
            return list;
        }

        public static int ControlCount(ScriptableObject menu)
        {
            if (menu == null) return 0;
            return ControlsProp(new SerializedObject(menu))?.arraySize ?? 0;
        }

        /// <summary>True if <paramref name="target"/> is <paramref name="menu"/> or lies somewhere below it.</summary>
        public static bool ContainsMenu(ScriptableObject menu, ScriptableObject target, HashSet<ScriptableObject> seen = null)
        {
            if (menu == null || target == null) return false;
            if (menu == target) return true;
            seen = seen ?? new HashSet<ScriptableObject>();
            if (!seen.Add(menu)) return false;
            return ReadControls(menu).Any(c => c.IsSubMenu && ContainsMenu(c.subMenu, target, seen));
        }

        /// <summary>
        /// All parameter names used by a control and (recursively) by its sub-menu. The value is what a
        /// toggle / button sets the parameter to (first one found), or null if no such control uses it.
        /// </summary>
        public static Dictionary<string, float?> ParametersInSubtree(GWControl c)
        {
            var dict = new Dictionary<string, float?>();
            void Walk(GWControl ctl, HashSet<ScriptableObject> seen)
            {
                foreach (var p in ctl.ReferencedParameters())
                {
                    float? v = ctl.IsButtonOrToggle && p == ctl.parameter ? ctl.value : (float?)null;
                    if (!dict.TryGetValue(p, out var old) || (old == null && v != null)) dict[p] = v;
                }
                if (ctl.IsSubMenu && ctl.subMenu != null && seen.Add(ctl.subMenu))
                    foreach (var child in ReadControls(ctl.subMenu)) Walk(child, seen);
            }
            Walk(c, new HashSet<ScriptableObject>());
            return dict;
        }

        // ------------------------------------------------------------------ parameters

        public static int TypeCost(int valueType) => valueType == (int)GWValueType.Bool ? 1 : 8;

        public static List<GWParam> ReadParams(ScriptableObject asset)
        {
            var list = new List<GWParam>();
            if (asset == null) return list;
            var arr = new SerializedObject(asset).FindProperty("parameters");
            if (arr == null || !arr.isArray) return list;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var el = arr.GetArrayElementAtIndex(i);
                var name = el.FindPropertyRelative("name")?.stringValue;
                if (string.IsNullOrEmpty(name)) continue;
                list.Add(new GWParam
                {
                    index = i,
                    name = name,
                    valueType = el.FindPropertyRelative("valueType")?.intValue ?? 0,
                    synced = el.FindPropertyRelative("networkSynced")?.boolValue ?? true,
                    saved = el.FindPropertyRelative("saved")?.boolValue ?? false,
                    defaultValue = el.FindPropertyRelative("defaultValue")?.floatValue ?? 0f,
                });
            }
            return list;
        }

        /// <summary>Sets a bool field ("networkSynced" or "saved") for the given parameters. Returns the number of changed entries.</summary>
        public static int SetParamFlag(ScriptableObject asset, ICollection<string> names, string field, bool value, string undoName)
        {
            if (asset == null || names == null || names.Count == 0) return 0;
            var so = new SerializedObject(asset);
            var arr = so.FindProperty("parameters");
            if (arr == null) return 0;
            int changed = 0;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var el = arr.GetArrayElementAtIndex(i);
                if (!names.Contains(el.FindPropertyRelative("name")?.stringValue ?? "")) continue;
                var p = el.FindPropertyRelative(field);
                if (p == null || p.boolValue == value) continue;
                p.boolValue = value;
                changed++;
            }
            if (changed > 0) Commit(so, undoName);
            return changed;
        }

        /// <summary>A change to one parameter entry. Null fields stay as they are.</summary>
        public class ParamChange
        {
            public string name;
            public bool? synced;
            public bool? saved;
            public float? defaultValue;
        }

        /// <summary>Applies several parameter changes as one undo step. Returns the number of changed entries.</summary>
        public static int ApplyParamChanges(ScriptableObject asset, IEnumerable<ParamChange> changes, string undoName)
        {
            if (asset == null || changes == null) return 0;
            var byName = new Dictionary<string, ParamChange>();
            foreach (var c in changes) if (!string.IsNullOrEmpty(c.name)) byName[c.name] = c;
            if (byName.Count == 0) return 0;
            var so = new SerializedObject(asset);
            var arr = so.FindProperty("parameters");
            if (arr == null) return 0;
            int changed = 0;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var el = arr.GetArrayElementAtIndex(i);
                if (!byName.TryGetValue(el.FindPropertyRelative("name")?.stringValue ?? "", out var c)) continue;
                bool any = false;
                var ps = el.FindPropertyRelative("networkSynced");
                if (c.synced.HasValue && ps != null && ps.boolValue != c.synced.Value) { ps.boolValue = c.synced.Value; any = true; }
                var pv = el.FindPropertyRelative("saved");
                if (c.saved.HasValue && pv != null && pv.boolValue != c.saved.Value) { pv.boolValue = c.saved.Value; any = true; }
                var pd = el.FindPropertyRelative("defaultValue");
                if (c.defaultValue.HasValue && pd != null && !Mathf.Approximately(pd.floatValue, c.defaultValue.Value)) { pd.floatValue = c.defaultValue.Value; any = true; }
                if (any) changed++;
            }
            if (changed > 0) Commit(so, undoName);
            return changed;
        }

        public static int RemoveParams(ScriptableObject asset, ICollection<string> names, string undoName)
        {
            if (asset == null || names == null || names.Count == 0) return 0;
            var so = new SerializedObject(asset);
            var arr = so.FindProperty("parameters");
            if (arr == null) return 0;
            int removed = 0;
            for (int i = arr.arraySize - 1; i >= 0; i--)
                if (names.Contains(arr.GetArrayElementAtIndex(i).FindPropertyRelative("name")?.stringValue ?? ""))
                {
                    arr.DeleteArrayElementAtIndex(i);
                    removed++;
                }
            if (removed > 0)
            {
                var empty = so.FindProperty("isEmpty");
                if (empty != null) empty.boolValue = arr.arraySize == 0;
                Commit(so, undoName);
            }
            return removed;
        }

        public static void AddParam(ScriptableObject asset, string name, int valueType, string undoName,
            float defaultValue = 0f, bool saved = true, bool synced = true)
        {
            if (asset == null || string.IsNullOrEmpty(name)) return;
            if (ReadParams(asset).Any(p => p.name == name)) return;
            var so = new SerializedObject(asset);
            var arr = so.FindProperty("parameters");
            if (arr == null) return;
            arr.arraySize++;
            var el = arr.GetArrayElementAtIndex(arr.arraySize - 1); // copy of the previous last element → set every field
            void S(string f, Action<SerializedProperty> a) { var p = el.FindPropertyRelative(f); if (p != null) a(p); }
            S("name", p => p.stringValue = name);
            S("valueType", p => p.intValue = valueType);
            S("saved", p => p.boolValue = saved);
            S("defaultValue", p => p.floatValue = defaultValue);
            S("networkSynced", p => p.boolValue = synced);
            S("bitWidth", p => p.intValue = TypeCost(valueType));
            S("useCustomLerpDuration", p => p.boolValue = false);
            S("customLerpDuration", p => p.floatValue = 0f);
            S("flippedRepresentation", p => p.boolValue = false);
            var empty = so.FindProperty("isEmpty");
            if (empty != null) empty.boolValue = false;
            Commit(so, undoName);
        }

        /// <summary>VRChat's sync budget (VRCExpressionParameters.MAX_PARAMETER_COST), 256 if the SDK does not expose it.</summary>
        public static int MaxCost()
        {
            var t = ParamsType;
            var f = t?.GetField("MAX_PARAMETER_COST", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
            try
            {
                if (f != null) return Convert.ToInt32(f.IsLiteral ? f.GetRawConstantValue() : f.GetValue(null));
            }
            catch { /* fall through */ }
            return 256;
        }

        /// <summary>Total sync cost as calculated by the SDK itself (null if unavailable).</summary>
        public static int? SdkTotalCost(ScriptableObject asset)
        {
            if (asset == null) return null;
            var m = asset.GetType().GetMethod("CalcTotalCost", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            try
            {
                if (m != null) return Convert.ToInt32(m.Invoke(asset, null));
            }
            catch { /* fall through */ }
            return null;
        }

        // ------------------------------------------------------------------ saving

        /// <summary>Backs up the asset (once per session), records undo, applies and saves.</summary>
        public static void Commit(SerializedObject so, string undoName)
        {
            var target = so.targetObject;
            GWBackup.Ensure(target);
            Undo.RecordObject(target, undoName);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssetIfDirty(target);
        }

        /// <summary>Parameters VRChat provides itself. They never appear in the parameter list.</summary>
        public static readonly HashSet<string> BuiltIns = new HashSet<string>
        {
            "IsLocal", "PreviewMode", "Viseme", "Voice", "GestureLeft", "GestureRight", "GestureLeftWeight", "GestureRightWeight",
            "AngularY", "VelocityX", "VelocityY", "VelocityZ", "VelocityMagnitude", "Upright", "Grounded", "Seated", "AFK",
            "TrackingType", "VRMode", "MuteSelf", "InStation", "Earmuffs", "IsOnFriendsList", "AvatarVersion",
            "IsAnimatorEnabled", "ScaleModified", "ScaleFactor", "ScaleFactorInverse", "EyeHeightAsMeters", "EyeHeightAsPercent",
            "UserEyeTracking", "UserFaceTracking", "IsMirror",
        };
    }
}
