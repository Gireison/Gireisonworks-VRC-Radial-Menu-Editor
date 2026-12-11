// Batchmode self-test for Gireisonworks Menu Editor. Not part of the distributed package.
// Run: Unity -batchmode -nographics -projectPath <project> -executeMethod Gireisonworks.MenuEditor.Tests.GWMenuEditorTests.Run -logFile <log>
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using static VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control;
using Object = UnityEngine.Object;

namespace Gireisonworks.MenuEditor.Tests
{
    public static class GWMenuEditorTests
    {
        const string Dir = "Assets/GWTest";
        static int pass, fail;

        static void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Debug.Log($"[GWTEST] {(ok ? "PASS" : "FAIL")} {name}{(string.IsNullOrEmpty(detail) ? "" : " :: " + detail)}");
        }

        static void Section(string name, Action body)
        {
            try { body(); }
            catch (Exception e) { fail++; Debug.Log($"[GWTEST] FAIL {name} threw :: {e}"); }
        }

        public static void Run()
        {
            Debug.Log("[GWTEST] start");
            try
            {
                GWLoc.Language = GWLanguage.English;
                if (AssetDatabase.IsValidFolder(Dir)) AssetDatabase.DeleteAsset(Dir);
                AssetDatabase.CreateFolder("Assets", "GWTest");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Fixture f = null;
                Section("fixture", () => f = BuildFixture());
                if (f != null)
                {
                    Section("model", () => TestModel(f));
                    Section("analysis", () => TestAnalysis(f));
                    Section("window", () => TestWindow(f));
                    Section("backup", TestBackup);
                }
            }
            catch (Exception e) { fail++; Debug.Log("[GWTEST] FAIL runner :: " + e); }
            Debug.Log($"[GWTEST] done: {pass} passed, {fail} failed");
            EditorApplication.Exit(fail > 0 ? 1 : 0);
        }

        // ------------------------------------------------------------------ fixture

        class Fixture
        {
            public GameObject avatar;
            public VRCExpressionsMenu root, clothes;
            public VRCExpressionParameters prms;
        }

        static VRCExpressionParameters.Parameter P(string n, VRCExpressionParameters.ValueType t, float def = 0f, bool saved = true, bool synced = true) =>
            new VRCExpressionParameters.Parameter { name = n, valueType = t, defaultValue = def, saved = saved, networkSynced = synced };

        static VRCExpressionsMenu.Control Toggle(string name, string param, float value = 1f) => new VRCExpressionsMenu.Control
        {
            name = name, type = ControlType.Toggle, parameter = new Parameter { name = param }, value = value,
            subParameters = new Parameter[0], labels = new Label[0],
        };

        static Fixture BuildFixture()
        {
            var f = new Fixture();
            f.prms = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            f.prms.parameters = new[]
            {
                P("Abs", VRCExpressionParameters.ValueType.Bool, 1f),
                P("Hat", VRCExpressionParameters.ValueType.Bool),
                P("Shirt", VRCExpressionParameters.ValueType.Bool),
                P("Hue", VRCExpressionParameters.ValueType.Float),
                P("Outfit", VRCExpressionParameters.ValueType.Int),
                P("LocalOnly", VRCExpressionParameters.ValueType.Bool, 0f, false, false),
            };
            AssetDatabase.CreateAsset(f.prms, Dir + "/Params.asset");

            f.clothes = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            f.clothes.controls = new List<VRCExpressionsMenu.Control>
            {
                Toggle("Shirt", "Shirt"),
                new VRCExpressionsMenu.Control
                {
                    name = "Hue", type = ControlType.RadialPuppet, parameter = new Parameter { name = "" },
                    subParameters = new[] { new Parameter { name = "Hue" } }, labels = new Label[0],
                },
            };
            AssetDatabase.CreateAsset(f.clothes, Dir + "/Clothes.asset");

            f.root = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            f.root.controls = new List<VRCExpressionsMenu.Control>
            {
                Toggle("Abs", "Abs"),
                Toggle("Hat", "Hat"),
                new VRCExpressionsMenu.Control
                {
                    name = "Clothes", type = ControlType.SubMenu, parameter = new Parameter { name = "" }, subMenu = f.clothes,
                    subParameters = new Parameter[0], labels = new Label[0],
                },
                Toggle("Outfit 2", "Outfit", 2f),
                Toggle("Missing", "DoesNotExist"),
            };
            AssetDatabase.CreateAsset(f.root, Dir + "/Root.asset");

            // avatar: Abs mesh exists, the shirt was removed
            f.avatar = new GameObject("TestAvatar");
            new GameObject("AbsMesh").transform.SetParent(f.avatar.transform);
            var anim = f.avatar.AddComponent<Animator>();

            var absClip = new AnimationClip();
            AnimationUtility.SetEditorCurve(absClip, EditorCurveBinding.FloatCurve("AbsMesh", typeof(GameObject), "m_IsActive"), AnimationCurve.Constant(0f, 1f, 1f));
            AssetDatabase.CreateAsset(absClip, Dir + "/Abs.anim");
            var shirtClip = new AnimationClip();
            AnimationUtility.SetEditorCurve(shirtClip, EditorCurveBinding.FloatCurve("ShirtMesh", typeof(GameObject), "m_IsActive"), AnimationCurve.Constant(0f, 1f, 1f));
            AssetDatabase.CreateAsset(shirtClip, Dir + "/Shirt.anim");

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(Dir + "/FX.controller");
            foreach (var n in new[] { "Abs", "Shirt", "Outfit" })
                ctrl.AddParameter(n, n == "Outfit" ? AnimatorControllerParameterType.Int : AnimatorControllerParameterType.Bool);
            AddToggleLayer(ctrl, 0, "Abs", absClip);
            ctrl.AddLayer("Shirt");
            AddToggleLayer(ctrl, 1, "Shirt", shirtClip);
            ctrl.AddLayer("Outfit");
            var osm = ctrl.layers[2].stateMachine;
            var ost = osm.AddState("Outfit2");
            ost.motion = absClip;
            osm.AddAnyStateTransition(ost).AddCondition(AnimatorConditionMode.Equals, 2, "Outfit");
            AssetDatabase.SaveAssets();

            var desc = f.avatar.AddComponent<VRCAvatarDescriptor>();
            desc.customExpressions = true;
            desc.expressionsMenu = f.root;
            desc.expressionParameters = f.prms;
            desc.customizeAnimationLayers = true;
            desc.baseAnimationLayers = new[]
            {
                new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Base, isDefault = true },
                new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Additive, isDefault = true },
                new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Gesture, isDefault = true },
                new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Action, isDefault = true },
                new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, isDefault = false, animatorController = ctrl },
            };
            Check("fixture built", anim != null && desc != null);
            return f;
        }

        static void AddToggleLayer(AnimatorController ctrl, int layer, string param, AnimationClip clip)
        {
            var sm = ctrl.layers[layer].stateMachine;
            var off = sm.AddState("Off");
            var on = sm.AddState("On");
            on.motion = clip;
            off.AddTransition(on).AddCondition(AnimatorConditionMode.If, 0, param);
            on.AddTransition(off).AddCondition(AnimatorConditionMode.IfNot, 0, param);
        }

        static VRCExpressionParameters.Parameter SdkParam(VRCExpressionParameters p, string name) => p.parameters.FirstOrDefault(x => x.name == name);

        // ------------------------------------------------------------------ model

        static void TestModel(Fixture f)
        {
            Check("SDK types found", GWMenu.MenuType == typeof(VRCExpressionsMenu) && GWMenu.ParamsType == typeof(VRCExpressionParameters) && GWMenu.DescriptorType == typeof(VRCAvatarDescriptor));

            var desc = GWMenu.FindDescriptor(f.avatar);
            var (menu, parms) = GWMenu.ReadDescriptor(desc);
            Check("ReadDescriptor", menu == f.root && parms == f.prms);

            var cs = GWMenu.ReadControls(f.root);
            Check("ReadControls count", cs.Count == 5, "got " + cs.Count);
            Check("ReadControls toggle", cs[0].name == "Abs" && cs[0].type == 102 && cs[0].parameter == "Abs" && Mathf.Approximately(cs[0].value, 1f));
            Check("ReadControls submenu", cs[2].IsSubMenu && cs[2].subMenu == f.clothes);
            var radial = GWMenu.ReadControls(f.clothes)[1];
            Check("ReadControls radial sub-parameter", radial.IsPuppet && radial.subParameters.Count == 1 && radial.subParameters[0] == "Hue");

            var sub = GWMenu.ParametersInSubtree(cs[2]);
            Check("ParametersInSubtree", sub.Count == 2 && sub.ContainsKey("Shirt") && sub["Shirt"] == 1f && sub.ContainsKey("Hue") && sub["Hue"] == null,
                string.Join(",", sub.Select(kv => kv.Key + "=" + kv.Value)));
            Check("ContainsMenu", GWMenu.ContainsMenu(f.root, f.clothes) && !GWMenu.ContainsMenu(f.clothes, f.root));

            var ps = GWMenu.ReadParams(f.prms);
            Check("ReadParams", ps.Count == 6 && ps.First(p => p.name == "Abs").defaultValue == 1f && !ps.First(p => p.name == "LocalOnly").synced);
            Check("MaxCost = SDK constant", GWMenu.MaxCost() == VRCExpressionParameters.MAX_PARAMETER_COST, GWMenu.MaxCost() + " vs " + VRCExpressionParameters.MAX_PARAMETER_COST);
            int expected = ps.Sum(p => p.Cost);
            Check("SdkTotalCost matches own sum", GWMenu.SdkTotalCost(f.prms) == expected && f.prms.CalcTotalCost() == expected, $"{GWMenu.SdkTotalCost(f.prms)} / {f.prms.CalcTotalCost()} / {expected}");

            // control write round trip on a scratch menu
            var scratch = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            scratch.controls = new List<VRCExpressionsMenu.Control>();
            AssetDatabase.CreateAsset(scratch, Dir + "/Scratch.asset");
            var c = new GWControl { name = "Four", type = (int)GWControlType.FourAxisPuppet, parameter = "Hue", value = 1f };
            c.ResizeForType();
            c.subParameters[2] = "Shirt";
            c.labels[1].name = "Left";
            var so = new SerializedObject(scratch);
            var arr = GWMenu.ControlsProp(so);
            arr.arraySize++;
            c.Write(arr.GetArrayElementAtIndex(0));
            GWMenu.Commit(so, "test");
            var sc = scratch.controls[0];
            Check("GWControl.Write → SDK", sc.name == "Four" && sc.type == ControlType.FourAxisPuppet && sc.subParameters.Length == 4 && sc.subParameters[2].name == "Shirt" && sc.labels.Length == 4 && sc.labels[1].name == "Left");

            // parameter file edits (on a copy)
            var copy = Object.Instantiate(f.prms);
            AssetDatabase.CreateAsset(copy, Dir + "/ParamsCopy.asset");
            GWMenu.AddParam(copy, "NewOne", (int)GWValueType.Int, "test", 3f, false, false);
            var np = SdkParam(copy, "NewOne");
            Check("AddParam with default/saved/synced", np != null && np.valueType == VRCExpressionParameters.ValueType.Int && np.defaultValue == 3f && !np.saved && !np.networkSynced);
            GWMenu.ApplyParamChanges(copy, new[]
            {
                new GWMenu.ParamChange { name = "Abs", defaultValue = 0f },
                new GWMenu.ParamChange { name = "Hat", synced = false, saved = false },
            }, "test");
            Check("ApplyParamChanges", SdkParam(copy, "Abs").defaultValue == 0f && SdkParam(copy, "Abs").networkSynced && !SdkParam(copy, "Hat").networkSynced && !SdkParam(copy, "Hat").saved);
            GWMenu.SetParamFlag(copy, new[] { "Shirt" }, "networkSynced", false, "test");
            Check("SetParamFlag", !SdkParam(copy, "Shirt").networkSynced);
            int removed = GWMenu.RemoveParams(copy, new[] { "Shirt", "NewOne" }, "test");
            Check("RemoveParams", removed == 2 && SdkParam(copy, "Shirt") == null && copy.parameters.Length == 5);
            Check("saved to disk", File.ReadAllText(Dir + "/ParamsCopy.asset").Contains("name: Abs"));
        }

        // ------------------------------------------------------------------ analysis

        static void TestAnalysis(Fixture f)
        {
            var scan = GWAvatarScan.Run(f.avatar);
            Check("scan finds FX controller", scan.controllers.Count >= 1, string.Join(", ", scan.controllers));
            Check("scan animatorUse", scan.animatorUse.ContainsKey("Abs") && scan.animatorUse.ContainsKey("Shirt") && scan.animatorUse.ContainsKey("Outfit") && !scan.animatorUse.ContainsKey("Hat"),
                string.Join(", ", scan.animatorUse.Keys));
            Check("scan deadAnimations has Shirt only", scan.deadAnimations.Contains("Shirt") && !scan.deadAnimations.Contains("Abs"), string.Join(", ", scan.deadAnimations));

            var a = GWMenuAnalysis.Run(f.root, f.prms, scan);
            var cs = a.Controls(f.root);
            var sub = a.Controls(f.clothes);
            string Dump(GWControl c) => string.Join(" | ", a.Issues(c).Select(i => i.severity + ": " + i.text));
            Check("Abs is fine", a.Worst(cs[0]) < GWSeverity.Warning, Dump(cs[0]));
            Check("Hat (not in animator) warns", a.Worst(cs[1]) == GWSeverity.Warning, Dump(cs[1]));
            Check("Shirt (dead animation) warns", a.Worst(sub[0]) == GWSeverity.Warning, Dump(sub[0]));
            Check("Missing parameter is an error", a.Worst(cs[4]) == GWSeverity.Error, Dump(cs[4]));
            Check("Clothes sub-menu inherits warning", a.WorstWithSubtree(cs[2]) >= GWSeverity.Warning);
            Check("menuUse", a.InMenu("Abs") && a.InMenu("Hue") && !a.InMenu("LocalOnly"));
            Check("usedBits", a.usedBits == f.prms.CalcTotalCost(), a.usedBits + "");
        }

        // ------------------------------------------------------------------ window (via reflection)

        class W
        {
            readonly EditorWindow w;
            static readonly BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            public W(EditorWindow w) { this.w = w; }
            public object Get(string f) => w.GetType().GetField(f, BF).GetValue(w);
            public void Set(string f, object v) => w.GetType().GetField(f, BF).SetValue(w, v);
            public object Call(string m, params object[] args)
            {
                var mi = w.GetType().GetMethods(BF).First(x => x.Name == m && x.GetParameters().Length == args.Length);
                return mi.Invoke(w, args);
            }
            public static object GetF(object o, string f) => o.GetType().GetField(f, BF).GetValue(o);
            public static void SetF(object o, string f, object v) => o.GetType().GetField(f, BF).SetValue(o, v);
        }

        static void TestWindow(Fixture f)
        {
            var win = ScriptableObject.CreateInstance<GWMenuEditorWindow>();
            var w = new W(win);
            w.Set("avatar", f.avatar);
            w.Set("rootMenu", f.root);
            w.Set("paramsAsset", f.prms);
            w.Set("scan", GWAvatarScan.Run(f.avatar));
            w.Call("ResetNav");
            w.Call("Recompute");

            // delete "Hat" → pending row with unsync preselected
            w.Call("Delete", f.root, 1);
            Check("Delete removed entry", f.root.controls.Count == 4 && f.root.controls.All(c => c.name != "Hat"));
            w.Call("Recompute");
            var pending = (IList)w.Get("pending");
            object hat = pending.Cast<object>().FirstOrDefault(p => (string)W.GetF(p, "name") == "Hat");
            Check("Delete offers unsync for Hat", hat != null && (bool)W.GetF(hat, "unsync"), "pending: " + pending.Count);
            if (hat != null)
            {
                W.SetF(hat, "defaultValue", 1f);
                W.SetF(hat, "saved", false);
                w.Call("ApplyPending");
                var hp = SdkParam(f.prms, "Hat");
                Check("ApplyPending sets synced/default/saved", !hp.networkSynced && hp.defaultValue == 1f && !hp.saved);
            }

            // undo of the delete brings the entry back
            Undo.PerformUndo(); // param change
            Undo.PerformUndo(); // delete
            Check("Undo restores deleted entry", f.root.controls.Any(c => c.name == "Hat"), string.Join(",", f.root.controls.Select(c => c.name)));
            w.Call("Recompute");

            // new entry: toggle with new parameter
            int before = f.root.controls.Count;
            w.Call("OpenNewEntry", (int)GWControlType.Toggle);
            var draft = w.Get("draft");
            w.Call("SetDraftName", draft, "Tail Wag");
            Check("draft suggests parameter name", (string)W.GetF(draft, "paramName") == "TailWag", (string)W.GetF(draft, "paramName"));
            W.SetF(draft, "defaultValue", 1f);
            W.SetF(draft, "saved", false);
            w.Call("CreateFromDraft", draft);
            var nc = f.root.controls.LastOrDefault();
            var tp = SdkParam(f.prms, "TailWag");
            Check("new toggle entry", f.root.controls.Count == before + 1 && nc.name == "Tail Wag" && nc.type == ControlType.Toggle && nc.parameter.name == "TailWag" && nc.value == 1f);
            Check("new toggle parameter", tp != null && tp.valueType == VRCExpressionParameters.ValueType.Bool && tp.defaultValue == 1f && !tp.saved && tp.networkSynced);
            Check("draft closed, entry selected", w.Get("draft") == null && (int)w.Get("selected") == before);

            Undo.PerformUndo();
            Check("one undo removes entry and parameter", f.root.controls.Count == before && SdkParam(f.prms, "TailWag") == null,
                $"controls {f.root.controls.Count}/{before}, param {(SdkParam(f.prms, "TailWag") != null)}");
            Undo.PerformRedo();
            Check("redo brings both back", f.root.controls.Count == before + 1 && SdkParam(f.prms, "TailWag") != null);
            w.Call("Recompute");

            // duplicate parameter name is refused
            w.Call("OpenNewEntry", (int)GWControlType.Toggle);
            draft = w.Get("draft");
            W.SetF(draft, "paramName", "Abs");
            W.SetF(draft, "paramNameEdited", true);
            var err = (string)w.Call("DraftError", draft, f.root);
            Check("existing parameter name is refused", err == GWLoc.T("errParamExists"), err);
            W.SetF(draft, "paramName", "IsLocal");
            err = (string)w.Call("DraftError", draft, f.root);
            Check("built-in name is refused", err == GWLoc.T("errParamBuiltIn"), err);

            // radial with new float parameter into the sub-menu
            w.Set("draft", null);
            w.Get("navPath").GetType().GetMethod("Add").Invoke(w.Get("navPath"), new object[] { f.clothes });
            ((List<string>)w.Get("navNames")).Add("Clothes");
            w.Call("OpenNewEntry", (int)GWControlType.RadialPuppet);
            draft = w.Get("draft");
            w.Call("SetDraftName", draft, "Glow");
            w.Call("CreateFromDraft", draft);
            var rc = f.clothes.controls.Last();
            var gp = SdkParam(f.prms, "Glow");
            Check("new radial in sub-menu", rc.name == "Glow" && rc.type == ControlType.RadialPuppet && rc.subParameters.Length == 1 && rc.subParameters[0].name == "Glow");
            Check("new radial parameter is Float", gp != null && gp.valueType == VRCExpressionParameters.ValueType.Float);
            w.Call("ResetNav");
            w.Call("Recompute");

            // existing Int parameter with value
            w.Call("OpenNewEntry", (int)GWControlType.Toggle);
            draft = w.Get("draft");
            W.SetF(draft, "newParam", false);
            W.SetF(draft, "existingParam", "Outfit");
            W.SetF(draft, "value", 3f);
            w.Call("SetDraftName", draft, "Outfit 3");
            w.Call("CreateFromDraft", draft);
            var oc = f.root.controls.Last();
            Check("new toggle with existing Int parameter", oc.parameter.name == "Outfit" && oc.value == 3f && f.prms.parameters.Count(p => p.name == "Outfit") == 1);
            w.Call("Recompute");

            // sub-menu with new file
            w.Call("OpenNewEntry", (int)GWControlType.SubMenu);
            draft = w.Get("draft");
            w.Call("SetDraftName", draft, "Extras");
            w.Call("CreateFromDraft", draft);
            var smc = f.root.controls.Last();
            Check("new sub-menu entry with new file", smc.type == ControlType.SubMenu && smc.subMenu != null && AssetDatabase.GetAssetPath(smc.subMenu).EndsWith("Root - Extras.asset"),
                smc.subMenu != null ? AssetDatabase.GetAssetPath(smc.subMenu) : "null");
            w.Call("Recompute");

            // the menu is full now (8)
            Check("menu has 8 entries", f.root.controls.Count == 8, f.root.controls.Count + "");
            w.Call("OpenNewEntry", (int)GWControlType.Toggle);
            Check("full menu does not open the form", w.Get("draft") == null);

            // move, duplicate, cycle
            var extras = (VRCExpressionsMenu)smc.subMenu;
            w.Call("MoveToMenu", f.root, 0, extras);
            Check("MoveToMenu", f.root.controls.Count == 7 && extras.controls.Count == 1 && extras.controls[0].name == "Abs");
            w.Call("Recompute");
            w.Call("Duplicate", extras, 0);
            Check("Duplicate", extras.controls.Count == 2 && extras.controls[1].name.StartsWith("Abs"));
            int clothesIdx = f.root.controls.FindIndex(c => c.subMenu == f.clothes);
            w.Call("MoveWithin", f.root, clothesIdx, 0);
            Check("MoveWithin", f.root.controls[0].subMenu == f.clothes);
            int rootIdxOfExtras = f.root.controls.FindIndex(c => c.subMenu == extras);
            w.Call("MoveToMenu", f.root, rootIdxOfExtras, extras); // into itself
            Check("moving a sub-menu into itself is refused", f.root.controls.Any(c => c.subMenu == extras) && extras.controls.All(c => c.subMenu != extras));

            Object.DestroyImmediate(win);
        }

        // ------------------------------------------------------------------ backup

        static void TestBackup()
        {
            var sets = GWBackup.List();
            Check("backups created outside Assets", sets.Count > 0 && Directory.Exists(GWBackup.Root) && !GWBackup.Root.Replace('\\', '/').Contains("/Assets/"),
                GWBackup.Root + " sets=" + sets.Count);
        }
    }
}
