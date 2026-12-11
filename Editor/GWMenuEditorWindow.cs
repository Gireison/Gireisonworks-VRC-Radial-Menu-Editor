using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using static Gireisonworks.MenuEditor.GWLoc;

namespace Gireisonworks.MenuEditor
{
    /// <summary>
    /// Gireisonworks Menu Editor – view and edit the VRChat expression menu of an avatar as a radial menu,
    /// find entries that no longer do anything, and stop syncing parameters that no menu uses any more.
    ///
    /// All state changes triggered from inside OnGUI are deferred to the end of the pass (<see cref="Defer"/>),
    /// so the IMGUI layout of the Layout and Repaint passes always matches.
    /// </summary>
    public class GWMenuEditorWindow : EditorWindow
    {
        enum Tab { Menu, Parameters, Backups }

        const float InspectorLabelWidth = 125f;

        static readonly int[] TypeValues = { 102, 101, 103, 203, 201, 202 };
        static readonly string[] TypeKeys = { "tToggle", "tButton", "tSubMenu", "tRadial", "tTwoAxis", "tFourAxis" };

        [SerializeField] GameObject avatar;
        [SerializeField] ScriptableObject rootMenu;
        [SerializeField] ScriptableObject paramsAsset;
        [SerializeField] Tab tab;
        [SerializeField] List<ScriptableObject> navPath = new List<ScriptableObject>();
        [SerializeField] List<string> navNames = new List<string>();
        [SerializeField] int selected = -1;
        [SerializeField] bool onlyProblems;
        [SerializeField] bool showBuild = true;
        // Page of the radial menu, see GWBuildMenus.PageCount.
        [NonSerialized] int page, pageSelected = -1;
        [NonSerialized] ScriptableObject pageMenu;
        [SerializeField] List<string> expandedKeys = new List<string>();

        GWAvatarScan scan;
        GWMenuAnalysis analysis;
        GWBuildMenus build = new GWBuildMenus();
        bool dirty = true, needScan;
        GWControl clipboard;
        readonly List<Action> deferred = new List<Action>();

        class Pending
        {
            public string name;
            public int valueType;
            public bool wasSynced, unsync;
            public float origDefault, defaultValue;
            public bool origSaved, saved;
            public float? menuValue; // value the removed toggle / button set the parameter to
            public List<(string text, bool caution)> notes;

            public bool HasChanges => (wasSynced && unsync) || !Mathf.Approximately(origDefault, defaultValue) || origSaved != saved;
            public int FreedBits => wasSynced && unsync ? GWMenu.TypeCost(valueType) : 0;
        }
        readonly List<Pending> pending = new List<Pending>();

        /// <summary>The "new menu entry" form shown in the inspector. Always added to the current menu.</summary>
        class NewDraft
        {
            public int type = (int)GWControlType.Toggle;
            public string name = "";
            public Texture2D icon;
            public bool newParam = true;
            public string paramName = "", existingParam = "";
            public bool paramNameEdited;
            public int paramType = (int)GWValueType.Bool; // Toggle / Button: Bool or Int. Radial: always Float.
            public float value = 1f, defaultValue;
            public bool saved = true, synced = true;
            public bool createSubMenu = true;
            public ScriptableObject subMenu;
        }
        NewDraft draft;

        string paramSearch = "";
        bool paramOnlyCandidates;
        readonly HashSet<string> paramChecked = new HashSet<string>();
        List<GWBackup.BackupSet> backups;

        Vector2 treeScroll, inspScroll, paramScroll, backupScroll;
        int hover = GWRadialMenu.None, dragFrom = -1;
        bool dragging;
        Vector2 dragStart, mousePos;

        // NonSerialized: otherwise Unity keeps old styles across script reloads and InitStyles would skip new ones
        [NonSerialized] GUIStyle hintStyle, previewTitle, wrapMini, errorMini, warnMini, okMini, dragStyle;

        [MenuItem("Tools/Gireisonworks/Menu Editor")]
        static void Open()
        {
            var w = GetWindow<GWMenuEditorWindow>();
            w.titleContent = new GUIContent("Menu Editor");
            w.minSize = new Vector2(940f, 560f);
            w.Show();
        }

        void OnEnable()
        {
            wantsMouseMove = true;
            Undo.undoRedoPerformed += OnUndoRedo;
            EditorApplication.hierarchyChanged += OnHierarchyEdited;
            if (avatar == null && rootMenu == null) AutoPickAvatar();
            else needScan = avatar != null;
            dirty = true;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            EditorApplication.hierarchyChanged -= OnHierarchyEdited;
        }

        // shows prefabs like GoGoLoco as soon as they are dropped onto the avatar
        void OnHierarchyEdited()
        {
            if (avatar == null) return;
            dirty = true;
            Repaint();
        }

        void OnUndoRedo() { dirty = true; Repaint(); }
        void OnProjectChange() { dirty = true; backups = null; Repaint(); }

        void Defer(Action a) { deferred.Add(a); Repaint(); }
        void Notify(string text) => ShowNotification(new GUIContent(text));

        ScriptableObject CurrentMenu => navPath.Count > 0 && navPath[navPath.Count - 1] != null ? navPath[navPath.Count - 1] : rootMenu;

        // ================================================================== setup

        void AutoPickAvatar()
        {
            var go = Selection.activeGameObject;
            if (go != null && FindDescriptorUpwards(go) != null) { SetAvatar(go); return; }
            if (GWMenu.DescriptorType == null) return;
            var all = Object.FindObjectsByType(GWMenu.DescriptorType, FindObjectsSortMode.InstanceID);
            if (all.Length > 0 && all[0] is Component c) SetAvatar(c.gameObject);
        }

        static Component FindDescriptorUpwards(GameObject go)
        {
            for (var t = go != null ? go.transform : null; t != null; t = t.parent)
            {
                var d = GWMenu.FindDescriptor(t.gameObject);
                if (d != null) return d;
            }
            return null;
        }

        void SetAvatar(GameObject go)
        {
            if (go == null)
            {
                avatar = null;
                scan = null;
                dirty = true;
                return;
            }
            var desc = FindDescriptorUpwards(go);
            if (desc == null) { Notify(T("noDescriptor")); return; }
            avatar = desc.gameObject;
            var (menu, parms) = GWMenu.ReadDescriptor(desc);
            rootMenu = menu;
            paramsAsset = parms;
            scan = GWAvatarScan.Run(avatar);
            pending.Clear();
            paramChecked.Clear();
            expandedKeys.Clear();
            ResetNav();
            dirty = true;
        }

        void ResetNav()
        {
            navPath.Clear();
            navNames.Clear();
            if (rootMenu != null) { navPath.Add(rootMenu); navNames.Add(""); }
            selected = -1;
        }

        void Recompute()
        {
            build = GWBuildMenus.Run(avatar);
            analysis = GWMenuAnalysis.Run(rootMenu, paramsAsset, scan, showBuild ? build : null);
            ValidateNav();
            pending.RemoveAll(p => !analysis.paramByName.ContainsKey(p.name) || analysis.InMenu(p.name));
            dirty = false;
        }

        /// <summary>Cuts the navigation path where a sub-menu is no longer reachable (after undo, delete, …).</summary>
        void ValidateNav()
        {
            if (rootMenu == null) { navPath.Clear(); navNames.Clear(); selected = -1; return; }
            if (navPath.Count == 0 || navPath[0] != rootMenu || navNames.Count != navPath.Count) ResetNav();
            for (int k = 1; k < navPath.Count; k++)
            {
                var target = navPath[k];
                if (target == null || !analysis.Controls(navPath[k - 1]).Any(c => c.IsSubMenu && c.subMenu == target))
                {
                    TruncateNav(k);
                    selected = -1;
                    break;
                }
            }
            if (selected >= analysis.Controls(CurrentMenu).Count) selected = -1;
        }

        void TruncateNav(int count)
        {
            if (navPath.Count > count) navPath.RemoveRange(count, navPath.Count - count);
            if (navNames.Count > count) navNames.RemoveRange(count, navNames.Count - count);
        }

        void InitStyles()
        {
            if (wrapMini != null) return;
            wrapMini = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };
            previewTitle = new GUIStyle(EditorStyles.boldLabel) { wordWrap = true };
            hintStyle = new GUIStyle(wrapMini) { alignment = TextAnchor.MiddleCenter };
            errorMini = new GUIStyle(wrapMini) { normal = { textColor = new Color(0.95f, 0.35f, 0.32f) } };
            warnMini = new GUIStyle(wrapMini) { normal = { textColor = new Color(0.96f, 0.66f, 0.2f) } };
            okMini = new GUIStyle(wrapMini) { normal = { textColor = EditorGUIUtility.isProSkin ? new Color(0.45f, 0.85f, 0.55f) : new Color(0.1f, 0.5f, 0.2f) } };
            dragStyle = new GUIStyle(EditorStyles.helpBox) { fontStyle = FontStyle.Bold };
        }

        // ================================================================== OnGUI

        void OnGUI()
        {
            InitStyles();
            if (GWMenu.MenuType == null)
            {
                EditorGUILayout.HelpBox(T("noSdk"), MessageType.Error);
                return;
            }
            if (Event.current.type == EventType.Layout)
            {
                if (needScan)
                {
                    needScan = false;
                    scan = avatar != null ? GWAvatarScan.Run(avatar) : null;
                    dirty = true;
                }
                if (dirty || analysis == null) Recompute();
                if (draft != null && (selected >= 0 || tab != Tab.Menu || rootMenu == null)) draft = null;
            }
            if (analysis == null) Recompute();

            DrawHeader();
            EditorGUILayout.Space(2);
            var newTab = (Tab)GUILayout.Toolbar((int)tab, new[] { T("tabMenu"), T("tabParams"), T("tabBackups") }, GUILayout.Height(24));
            if (newTab != tab) Defer(() => { tab = newTab; backups = null; });
            EditorGUILayout.Space(2);

            switch (tab)
            {
                case Tab.Menu: DrawMenuTab(); break;
                case Tab.Parameters: DrawParamsTab(); break;
                case Tab.Backups: DrawBackupsTab(); break;
            }

            HandleCommands();

            if (deferred.Count > 0 && Event.current.type != EventType.Layout)
            {
                var actions = deferred.ToArray();
                deferred.Clear();
                foreach (var a in actions) a();
                dirty = true;
                Repaint();
            }
        }

        void DrawHeader()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(T("title"), EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                GUILayout.Label(T("language"), EditorStyles.miniLabel);
                var lang = (GWLanguage)EditorGUILayout.Popup((int)GWLoc.Language, GWLoc.LanguageNames, EditorStyles.toolbarPopup, GUILayout.Width(90));
                if (lang != GWLoc.Language) { GWLoc.Language = lang; dirty = true; }
            }

            EditorGUI.BeginChangeCheck();
            var av = (GameObject)EditorGUILayout.ObjectField(new GUIContent(T("avatar"), T("avatarTip")), avatar, typeof(GameObject), true);
            if (EditorGUI.EndChangeCheck()) Defer(() => SetAvatar(av));

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                var m = EditorGUILayout.ObjectField(T("menu"), rootMenu, GWMenu.MenuType, false) as ScriptableObject;
                if (EditorGUI.EndChangeCheck()) Defer(() => { rootMenu = m; ResetNav(); pending.Clear(); });
                EditorGUI.BeginChangeCheck();
                var p = EditorGUILayout.ObjectField(T("parameters"), paramsAsset, GWMenu.ParamsType, false) as ScriptableObject;
                if (EditorGUI.EndChangeCheck()) Defer(() => { paramsAsset = p; pending.Clear(); paramChecked.Clear(); });
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (avatar != null && scan != null)
                {
                    GUILayout.Label(new GUIContent(T("scanInfo", scan.controllers.Count), string.Join("\n", scan.controllers)), EditorStyles.miniLabel);
                    if (GUILayout.Button(new GUIContent(T("rescan"), T("rescanTip")), EditorStyles.miniButton, GUILayout.Width(150)))
                        Defer(() => { scan = GWAvatarScan.Run(avatar); });
                }
                else GUILayout.Label(T("noAvatarHint"), EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                int extra = analysis != null ? build.ExtraBits(analysis.paramByName) : 0;
                GUILayout.Label(analysis != null && paramsAsset != null
                    ? new GUIContent(T("bitsShort", analysis.usedBits, analysis.maxBits) + (extra > 0 ? T("pvBits", extra) : ""), extra > 0 ? T("pvBitsTip", extra) : "")
                    : GUIContent.none, EditorStyles.miniBoldLabel);
            }

            bool anyBuild = build.sources.Count + build.changes.Count > 0;
            if (anyBuild || build.hasSps)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    var r = GUILayoutUtility.GetRect(6f, 18f, GUILayout.Width(6f), GUILayout.ExpandHeight(true));
                    EditorGUI.DrawRect(r, GWRadialMenu.ColPreview);
                    // VRCFury's SPS menu can't be previewed
                    bool spsNote = build.hasSps || build.changes.Count > 0 || build.sources.Any(s => s.tool == GWBuildMenus.VRCFury);
                    var text = !anyBuild ? "" : T("pvBanner", string.Join(", ", build.sources.Select(s => s.Title + " [" + s.tool + "]").Distinct()
                        .Concat(build.changes.Count > 0 ? new[] { T("pvChanges", build.changes.Count) } : new string[0])));
                    if (spsNote) text += (anyBuild ? "\n" : "") + T("pvNoSps");
                    GUILayout.Label(text, wrapMini);
                    var sb = EditorGUILayout.ToggleLeft(new GUIContent(T("pvShow"), T("pvShowTip")), showBuild, GUILayout.Width(130));
                    if (sb != showBuild) Defer(() => showBuild = sb);
                }
            }
            else if (scan != null && scan.buildTools.Count > 0)
                EditorGUILayout.HelpBox(T("buildToolsInfo", string.Join(", ", scan.buildTools)), MessageType.Info);
        }

        // ================================================================== menu tab

        void DrawMenuTab()
        {
            if (rootMenu == null)
            {
                EditorGUILayout.HelpBox(T("noMenu"), MessageType.Info);
                return;
            }
            DrawPending();
            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(250), GUILayout.ExpandHeight(true)))
                    DrawTree();
                using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
                    DrawRadialPanel();
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(330), GUILayout.ExpandHeight(true)))
                    DrawInspector();
            }
        }

        // ------------------------------------------------------------------ pending unsync banner

        void DrawPending()
        {
            if (pending.Count == 0) return;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label(T("pendTitle"), EditorStyles.boldLabel);
                GUILayout.Label(T("pendText"), wrapMini);
                foreach (var p in pending)
                {
                    EditorGUILayout.Space(3);
                    GUILayout.Label($"{p.name}   ({TypeName(p.valueType)}, {GWMenu.TypeCost(p.valueType)} {T("bitUnit")})", EditorStyles.boldLabel);

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Space(18);
                        if (p.wasSynced)
                            p.unsync = EditorGUILayout.ToggleLeft(new GUIContent(T("pendUnsync"), T("pendUnsyncTip")), p.unsync, GUILayout.Width(250));
                        else
                            GUILayout.Label(T("pendAlreadyLocal"), EditorStyles.miniLabel, GUILayout.Width(250));
                        p.saved = EditorGUILayout.ToggleLeft(new GUIContent(T("pendSaved"), T("pendSavedTip")), p.saved, GUILayout.Width(170));
                    }

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Space(18);
                        GUILayout.Label(new GUIContent(T("pendDefault"), T("pendDefaultTip")), GUILayout.Width(110));
                        p.defaultValue = DefaultValueField(p.valueType, p.defaultValue);
                        if (p.menuValue.HasValue)
                        {
                            float mv = p.menuValue.Value;
                            using (new EditorGUI.DisabledScope(Mathf.Approximately(mv, p.defaultValue)))
                                if (GUILayout.Button(new GUIContent(T("pendUseMenuValue", FormatValue(p.valueType, mv)), T("pendUseMenuValueTip")), EditorStyles.miniButton, GUILayout.Width(190)))
                                    p.defaultValue = mv;
                        }
                        GUILayout.FlexibleSpace();
                    }

                    foreach (var (text, caution) in p.notes)
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            GUILayout.Space(18);
                            GUILayout.Label(caution ? "!" : "•", caution ? warnMini : wrapMini, GUILayout.Width(10));
                            GUILayout.Label(text, caution ? warnMini : wrapMini);
                        }
                    }
                }
                EditorGUILayout.Space(3);
                int bits = pending.Sum(x => x.FreedBits);
                bool anyChange = pending.Any(x => x.HasChanges);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!anyChange || paramsAsset == null))
                        if (GUILayout.Button(bits > 0 ? T("pendApply", bits) : T("pendApplyNoBits"), GUILayout.Height(22))) Defer(ApplyPending);
                    if (GUILayout.Button(T("pendIgnore"), GUILayout.Height(22), GUILayout.Width(120))) Defer(() => pending.Clear());
                }
            }
        }

        void ApplyPending()
        {
            var changes = pending.Where(p => p.HasChanges).Select(p => new GWMenu.ParamChange
            {
                name = p.name,
                synced = p.wasSynced && p.unsync ? false : (bool?)null,
                saved = p.saved != p.origSaved ? p.saved : (bool?)null,
                defaultValue = Mathf.Approximately(p.defaultValue, p.origDefault) ? (float?)null : p.defaultValue,
            }).ToList();
            int bits = pending.Sum(p => p.FreedBits);
            int n = GWMenu.ApplyParamChanges(paramsAsset, changes, T("undoParamCleanup"));
            pending.Clear();
            if (n > 0) Notify(bits > 0 ? T("pendDone", n, bits) : T("pendDoneNoBits", n));
        }

        void OfferUnsync(IDictionary<string, float?> names)
        {
            analysis = GWMenuAnalysis.Run(rootMenu, paramsAsset, scan, showBuild ? build : null);
            foreach (var kv in names)
            {
                var n = kv.Key;
                if (!analysis.paramByName.TryGetValue(n, out var gp) || analysis.InMenu(n)) continue;
                if (pending.Any(p => p.name == n)) continue;
                var notes = gp.synced ? analysis.UnsyncNotes(n) : new List<(string text, bool caution)>();
                pending.Add(new Pending
                {
                    name = n,
                    valueType = gp.valueType,
                    wasSynced = gp.synced,
                    unsync = gp.synced && !notes.Any(x => x.caution),
                    origDefault = gp.defaultValue,
                    defaultValue = gp.defaultValue,
                    origSaved = gp.saved,
                    saved = gp.saved,
                    menuValue = kv.Value,
                    notes = notes,
                });
            }
            dirty = true;
        }

        /// <param name="delayed">Int/Float only report a change on Enter or when leaving the field (for fields that save directly).</param>
        static float DefaultValueField(int valueType, float value, bool delayed = false)
        {
            switch ((GWValueType)valueType)
            {
                case GWValueType.Bool:
                    return EditorGUILayout.ToggleLeft(value > 0.5f ? T("on") : T("off"), value > 0.5f, GUILayout.Width(70)) ? 1f : 0f;
                case GWValueType.Int:
                    int iv = Mathf.RoundToInt(value);
                    int ni = delayed ? EditorGUILayout.DelayedIntField(iv, GUILayout.Width(70)) : EditorGUILayout.IntField(iv, GUILayout.Width(70));
                    return ni == iv ? value : Mathf.Clamp(ni, 0, 255);
                default:
                    return delayed
                        ? Mathf.Clamp(EditorGUILayout.DelayedFloatField(value, GUILayout.Width(70)), -1f, 1f)
                        : EditorGUILayout.Slider(value, -1f, 1f, GUILayout.Width(160));
            }
        }

        /// <summary>Settings of the selected entry's parameters in the parameter file, editable in place.</summary>
        void DrawParamFileSettings(GWControl snap)
        {
            if (paramsAsset == null) return;
            var names = snap.ReferencedParameters().Distinct().Where(n => analysis.paramByName.ContainsKey(n)).ToList();
            if (names.Count == 0) return;

            EditorGUILayout.Space(6);
            GUILayout.Label(new GUIContent(T("paramFile"), T("paramFileTip")), EditorStyles.boldLabel);
            foreach (var n in names)
            {
                var gp = analysis.paramByName[n];
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label($"{n}   ({TypeName(gp.valueType)}, {GWMenu.TypeCost(gp.valueType)} {T("bitUnit")})", EditorStyles.miniBoldLabel);

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(new GUIContent(T("pendDefault"), T("paramDefaultTip")), GUILayout.Width(110));
                        float nd = DefaultValueField(gp.valueType, gp.defaultValue, true);
                        if (!Mathf.Approximately(nd, gp.defaultValue))
                            Defer(() => GWMenu.ApplyParamChanges(paramsAsset, new[] { new GWMenu.ParamChange { name = n, defaultValue = nd } }, T("undoParamCleanup")));
                        GUILayout.FlexibleSpace();
                    }

                    // one per line: side by side they are wider than the panel
                    bool ns = EditorGUILayout.ToggleLeft(new GUIContent(T("paramSynced"), T("pendUnsyncTip")), gp.synced);
                    if (ns != gp.synced)
                        Defer(() => GWMenu.ApplyParamChanges(paramsAsset, new[] { new GWMenu.ParamChange { name = n, synced = ns } }, ns ? T("undoSync") : T("undoUnsync")));
                    bool nsv = EditorGUILayout.ToggleLeft(new GUIContent(T("pendSaved"), T("paramSavedTip")), gp.saved);
                    if (nsv != gp.saved)
                        Defer(() => GWMenu.ApplyParamChanges(paramsAsset, new[] { new GWMenu.ParamChange { name = n, saved = nsv } }, T("undoParamCleanup")));

                    if (gp.saved) GUILayout.Label(T("paramSavedHint"), wrapMini);
                }
            }
        }

        static string FormatValue(int valueType, float v)
        {
            switch ((GWValueType)valueType)
            {
                case GWValueType.Bool: return v > 0.5f ? T("on") : T("off");
                case GWValueType.Int: return Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture);
                default: return v.ToString("0.##", CultureInfo.InvariantCulture);
            }
        }

        // ------------------------------------------------------------------ tree

        void DrawTree()
        {
            GUILayout.Label(T("structure"), EditorStyles.boldLabel);
            var op = EditorGUILayout.ToggleLeft(new GUIContent(T("onlyProblems"), T("onlyProblemsTip")), onlyProblems);
            if (op != onlyProblems) Defer(() => onlyProblems = op);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(T("expandAll"), EditorStyles.miniButtonLeft)) Defer(ExpandAll);
                if (GUILayout.Button(T("collapseAll"), EditorStyles.miniButtonRight)) Defer(() => expandedKeys.Clear());
            }
            treeScroll = EditorGUILayout.BeginScrollView(treeScroll);

            var e = Event.current;
            var rootRow = GUILayoutUtility.GetRect(10f, 18f, GUILayout.ExpandWidth(true));
            bool rootSel = navPath.Count == 1 && selected < 0;
            if (e.type == EventType.Repaint && rootSel) EditorGUI.DrawRect(rootRow, SelColor);
            GUI.Label(rootRow, new GUIContent(" " + T("root") + "  (" + analysis.OwnCount(rootMenu) + "/" + GWMenu.MaxControls + ")",
                EditorGUIUtility.IconContent("Folder Icon").image), EditorStyles.boldLabel);
            if (e.type == EventType.MouseDown && rootRow.Contains(e.mousePosition))
            {
                Defer(() => { ResetNav(); });
                e.Use();
            }

            DrawTreeLevel(rootMenu, new List<ScriptableObject> { rootMenu }, new List<string> { "" }, 1, "r");
            EditorGUILayout.EndScrollView();
        }

        void DrawTreeLevel(ScriptableObject menu, List<ScriptableObject> chain, List<string> names, int depth, string keyPrefix)
        {
            var controls = analysis.Controls(menu);
            var view = analysis.View(menu);
            var e = Event.current;
            // entries the build moves away come last
            var order = view.Concat(Enumerable.Range(0, controls.Count).Where(k => !view.Contains(k))).ToList();
            for (int n = 0; n < order.Count; n++)
            {
                int i = order[n];
                var c = controls[i];
                var worst = analysis.WorstWithSubtree(c);
                if (onlyProblems && worst < GWSeverity.Warning) continue;

                if (!onlyProblems && n > 0 && n < view.Count && Paged(controls, view) && n == GWBuildMenus.PageStart(GWBuildMenus.PageOf(n, view.Count)))
                {
                    var sep = GUILayoutUtility.GetRect(10f, 14f, GUILayout.ExpandWidth(true));
                    sep.xMin += depth * 12f + 14f;
                    GUI.Label(sep, "▸ " + GWMenu.PlainName(build.NextControl().name), EditorStyles.centeredGreyMiniLabel);
                }

                string key = keyPrefix + "/" + i;
                bool canExpand = c.IsSubMenu && c.subMenu != null && !chain.Contains(c.subMenu);
                bool isExpanded = canExpand && expandedKeys.Contains(key);
                bool isSel = selected == i && SameChain(chain);

                var row = GUILayoutUtility.GetRect(10f, 18f, GUILayout.ExpandWidth(true));
                if (e.type == EventType.Repaint && c.preview)
                    EditorGUI.DrawRect(row, new Color(GWRadialMenu.ColPreview.r, GWRadialMenu.ColPreview.g, GWRadialMenu.ColPreview.b, 0.16f));
                if (e.type == EventType.Repaint && isSel) EditorGUI.DrawRect(row, SelColor);
                if (e.type == EventType.Repaint && c.source != null)
                    EditorGUI.DrawRect(new Rect(row.x, row.y, 3f, row.height), GWRadialMenu.ColPreview);
                float x = row.x + depth * 12f;
                var foldRect = new Rect(x, row.y, 14f, row.height);
                if (canExpand && e.type == EventType.Repaint)
                    EditorStyles.foldout.Draw(foldRect, false, false, isExpanded, false);
                x += 14f;
                var rowColor = GUI.color;
                if (c.movedTo != null) GUI.color *= new Color(1f, 1f, 1f, 0.5f);
                var ownIcon = c.buildIcon != null ? c.buildIcon : c.icon;
                var tex = ownIcon != null ? ownIcon : FallbackIcon(c);
                if (tex != null)
                {
                    var oldColor = GUI.color;
                    if (ownIcon == null) GUI.color *= GWPlaceholderIcons.UiTint;
                    GUI.DrawTexture(new Rect(x, row.y + 1f, 16f, 16f), tex, ScaleMode.ScaleToFit);
                    GUI.color = oldColor;
                }
                x += 19f;
                var label = DisplayName(c);
                if (c.IsSubMenu && c.subMenu != null) label += $"  ({analysis.Controls(c.subMenu).Count}/{GWMenu.MaxControls})";
                if (c.preview) label += "  · " + T("pvBadge");
                if (c.movedTo != null) label += c.movedTo.Length > 0 ? "  → " + c.movedTo : "  · " + T("pvRemovedShort");
                if (c.IsSubMenu && c.subMenu != null && !canExpand) label += "  ↺";
                GUI.Label(new Rect(x, row.y, Mathf.Max(10f, row.xMax - x - 14f), row.height), new GUIContent(label, IssueTooltip(c)));
                GUI.color = rowColor;
                if (worst >= GWSeverity.Warning && e.type == EventType.Repaint)
                    EditorGUI.DrawRect(new Rect(row.xMax - 11f, row.y + 5f, 8f, 8f), GWRadialMenu.SeverityColor(worst));

                if (e.type == EventType.MouseDown && row.Contains(e.mousePosition))
                {
                    var k = key;
                    if (canExpand && e.button == 0 && foldRect.Contains(e.mousePosition))
                        Defer(() => ToggleExpanded(k));
                    else
                    {
                        var ch = new List<ScriptableObject>(chain);
                        var nm = new List<string>(names);
                        int idx = i;
                        var m = menu;
                        Defer(() => Navigate(ch, nm, idx));
                        if (e.button == 1) Defer(() => ShowControlMenu(m, idx));
                        else if (e.clickCount == 2 && canExpand) Defer(() => ToggleExpanded(k));
                    }
                    e.Use();
                }

                if (isExpanded)
                {
                    var subChain = new List<ScriptableObject>(chain) { c.subMenu };
                    var subNames = new List<string>(names) { DisplayName(c) };
                    DrawTreeLevel(c.subMenu, subChain, subNames, depth + 1, key);
                }
            }
        }

        void ToggleExpanded(string key)
        {
            if (!expandedKeys.Remove(key)) expandedKeys.Add(key);
        }

        void ExpandAll()
        {
            expandedKeys.Clear();
            void Walk(ScriptableObject menu, string prefix, List<ScriptableObject> chain)
            {
                var controls = analysis.Controls(menu);
                for (int i = 0; i < controls.Count; i++)
                {
                    var c = controls[i];
                    if (!c.IsSubMenu || c.subMenu == null || chain.Contains(c.subMenu)) continue;
                    if (c.source != null) continue; // large menus of other tools stay closed
                    var key = prefix + "/" + i;
                    expandedKeys.Add(key);
                    Walk(c.subMenu, key, new List<ScriptableObject>(chain) { c.subMenu });
                }
            }
            Walk(rootMenu, "r", new List<ScriptableObject> { rootMenu });
        }

        bool SameChain(List<ScriptableObject> chain)
        {
            if (chain.Count != navPath.Count) return false;
            for (int i = 0; i < chain.Count; i++) if (chain[i] != navPath[i]) return false;
            return true;
        }

        void Navigate(List<ScriptableObject> chain, List<string> names, int idx)
        {
            navPath = chain;
            navNames = names;
            selected = idx;
            GUI.FocusControl(null);
        }

        // ------------------------------------------------------------------ radial view

        /// <summary>True if the build splits this menu into pages.</summary>
        bool Paged(List<GWControl> controls, List<int> view) => view.Count > GWMenu.MaxControls && view.Any(i => controls[i].source != null);

        /// <summary>First page after a change of menu, then the page of the selected entry.</summary>
        void UpdatePage(ScriptableObject menu, List<GWControl> controls, List<int> view)
        {
            if (pageMenu != menu) { pageMenu = menu; page = 0; pageSelected = -1; }
            if (selected != pageSelected)
            {
                pageSelected = selected;
                int at = view.IndexOf(selected);
                if (at >= 0) page = GWBuildMenus.PageOf(at, view.Count);
            }
            page = Paged(controls, view) ? Mathf.Clamp(page, 0, GWBuildMenus.PageCount(view.Count) - 1) : 0;
        }

        const int NextHit = -3;

        /// <summary>Hit test result as an index into the whole menu instead of the page, or NextHit.</summary>
        int MenuIndex(int hit, List<GWControl> controls, List<int> view)
        {
            if (hit < 0) return hit;
            if (Paged(controls, view))
            {
                if (hit == GWMenu.MaxControls - 1 && page < GWBuildMenus.PageCount(view.Count) - 1) return NextHit;
                hit += GWBuildMenus.PageStart(page);
            }
            return hit < view.Count ? view[hit] : GWRadialMenu.None;
        }

        void DrawRadialPanel()
        {
            var menu = CurrentMenu;
            var controls = analysis.Controls(menu);
            var view = analysis.View(menu);
            if (Event.current.type == EventType.Layout) UpdatePage(menu, controls, view);
            bool paged = Paged(controls, view);
            int pages = paged ? GWBuildMenus.PageCount(view.Count) : 1;
            int start = paged ? GWBuildMenus.PageStart(page) : 0;
            bool hasNext = page < pages - 1;
            var pageView = !paged ? view : view.Skip(start).Take(hasNext ? GWMenu.MaxControls - 1 : GWMenu.MaxControls).ToList();
            var shown = pageView.Select(i => controls[i]).ToList();
            int real = shown.Count; // without the "Next" entry
            if (hasNext) shown.Add(build.NextControl());

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                for (int k = 0; k < navPath.Count; k++)
                {
                    if (k > 0) GUILayout.Label("›", EditorStyles.miniLabel, GUILayout.Width(10));
                    var label = k == 0 ? T("root") : navNames[k];
                    if (GUILayout.Button(new GUIContent(label, label), EditorStyles.toolbarButton, GUILayout.MinWidth(24)))
                    {
                        int kk = k;
                        Defer(() => { TruncateNav(kk + 1); selected = -1; });
                    }
                }
                GUILayout.FlexibleSpace();
                int own = analysis.OwnCount(menu);
                GUILayout.Label(T("count", own, GWMenu.MaxControls) + (own < controls.Count ? T("pvCount", controls.Count - own) : "") + (paged ? T("pvPage", page + 1, pages) : ""), own > GWMenu.MaxControls ? errorMini : EditorStyles.miniLabel);
            }

            var area = GUILayoutUtility.GetRect(220f, 4000f, 220f, 4000f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            var layout = GWRadialMenu.Compute(area, shown.Count);
            HandleRadialInput(area, layout, menu, controls, view);

            bool canBack = navPath.Count > 1;
            string centerLabel = dragging && canBack ? T("dropToParent")
                : canBack || page > 0 ? "‹ " + T("back")
                : T("rootCenter");
            int dropTarget = dragging && hover >= 0 && hover < real && pageView[hover] != dragFrom && !shown[hover].preview ? hover : -1;
            int shownSel = pageView.IndexOf(selected);
            GWRadialMenu.Draw(layout, shown, shownSel, dragging ? -1 : hover, dropTarget,
                hover == GWRadialMenu.Center && (canBack || page > 0), centerLabel, T("emptyMenu"),
                i => i < real ? analysis.WorstWithSubtree(shown[i]) : GWSeverity.None, c => c.preview ? T("pvBadge") + (c.IsSubMenu ? " ›" : "") : TypeShort(c), FallbackIcon);

            if (dragging && dragFrom >= 0 && dragFrom < controls.Count && Event.current.type == EventType.Repaint)
                dragStyle.Draw(new Rect(mousePos.x + 14f, mousePos.y + 6f, 180f, 22f), new GUIContent(DisplayName(controls[dragFrom])), false, false, false, false);

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                using (new EditorGUI.DisabledScope(analysis.OwnCount(menu) >= GWMenu.MaxControls || Locked(menu)))
                {
                    if (GUILayout.Button(new GUIContent(T("add"), T("addTip")), EditorStyles.toolbarButton, GUILayout.Width(130)))
                        Defer(() => OpenNewEntry((int)GWControlType.Toggle));
                    using (new EditorGUI.DisabledScope(clipboard == null))
                        if (GUILayout.Button(new GUIContent(T("paste"), clipboard != null ? DisplayName(clipboard) : ""), EditorStyles.toolbarButton, GUILayout.Width(80)))
                        {
                            var m = menu;
                            Defer(() => Paste(m));
                        }
                }
                GUILayout.FlexibleSpace();
            }
            // wraps, so the long hint can't widen this column and push the inspector out of the window
            GUILayout.Label(T("radialHint"), hintStyle);
        }

        void HandleRadialInput(Rect area, GWRadialMenu.Layout l, ScriptableObject menu, List<GWControl> controls, List<int> view)
        {
            var e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseMove:
                {
                    int h = area.Contains(e.mousePosition) ? GWRadialMenu.HitTest(l, e.mousePosition) : GWRadialMenu.None;
                    if (h != hover) { hover = h; Repaint(); }
                    break;
                }
                case EventType.MouseDown:
                {
                    if (!area.Contains(e.mousePosition)) break;
                    int hit = MenuIndex(GWRadialMenu.HitTest(l, e.mousePosition), controls, view);
                    var m = menu;
                    if (e.button == 0)
                    {
                        if (hit >= 0)
                        {
                            int idx = hit;
                            if (e.clickCount == 2 && controls[idx].IsSubMenu && controls[idx].subMenu != null)
                                Defer(() => EnterSubmenu(idx));
                            else
                            {
                                Defer(() => { selected = idx; GUI.FocusControl(null); });
                                if (!controls[idx].preview && !Locked(m))
                                {
                                    dragFrom = idx;
                                    dragStart = mousePos = e.mousePosition;
                                    dragging = false;
                                    GUIUtility.hotControl = id;
                                }
                            }
                        }
                        else if (hit == NextHit) Defer(() => { page++; selected = -1; });
                        else if (hit == GWRadialMenu.Center)
                        {
                            if (page > 0) Defer(() => { page--; selected = -1; });
                            else if (navPath.Count > 1) Defer(GoBack);
                        }
                        else Defer(() => selected = -1);
                        e.Use();
                    }
                    else if (e.button == 1)
                    {
                        if (hit >= 0)
                        {
                            int idx = hit;
                            Defer(() => { selected = idx; ShowControlMenu(m, idx); });
                        }
                        else if (hit != NextHit) Defer(() => ShowEmptyAreaMenu(m));
                        e.Use();
                    }
                    break;
                }
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != id) break;
                    mousePos = e.mousePosition;
                    if (!dragging && (e.mousePosition - dragStart).magnitude > 6f) dragging = true;
                    hover = GWRadialMenu.HitTest(l, e.mousePosition);
                    e.Use();
                    Repaint();
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != id) break;
                    GUIUtility.hotControl = 0;
                    if (dragging && dragFrom >= 0)
                    {
                        int from = dragFrom, to = MenuIndex(GWRadialMenu.HitTest(l, e.mousePosition), controls, view);
                        var m = menu;
                        if (to >= 0 && to != from) Defer(() => MoveWithin(m, from, to));
                        else if (to == GWRadialMenu.Center && navPath.Count > 1)
                        {
                            var parent = navPath[navPath.Count - 2];
                            Defer(() => MoveToMenu(m, from, parent));
                        }
                    }
                    dragging = false;
                    dragFrom = -1;
                    e.Use();
                    Repaint();
                    break;
            }
        }

        void EnterSubmenu(int idx)
        {
            var controls = analysis.Controls(CurrentMenu);
            if (idx < 0 || idx >= controls.Count) return;
            var c = controls[idx];
            if (!c.IsSubMenu || c.subMenu == null) return;
            navPath.Add(c.subMenu);
            navNames.Add(DisplayName(c));
            selected = -1;
            GUI.FocusControl(null);
        }

        void GoBack()
        {
            if (navPath.Count <= 1) return;
            var left = navPath[navPath.Count - 1];
            TruncateNav(navPath.Count - 1);
            selected = analysis.Controls(CurrentMenu).FindIndex(c => c.IsSubMenu && c.subMenu == left);
            GUI.FocusControl(null);
        }

        // ------------------------------------------------------------------ inspector

        void DrawInspector()
        {
            float oldLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = InspectorLabelWidth;
            try { DrawInspectorContent(); }
            finally { EditorGUIUtility.labelWidth = oldLabelWidth; }
        }

        void DrawInspectorContent()
        {
            var menu = CurrentMenu;
            var controls = analysis.Controls(menu);
            if (draft != null)
            {
                inspScroll = EditorGUILayout.BeginScrollView(inspScroll);
                DrawNewEntryForm(menu, controls, draft);
                EditorGUILayout.EndScrollView();
                return;
            }
            inspScroll = EditorGUILayout.BeginScrollView(inspScroll);

            var snap = selected >= 0 && selected < controls.Count ? controls[selected] : null; // layout decisions use this snapshot, so Layout and Repaint match
            var source = snap != null ? snap.source : analysis.SourceOf(menu);
            if (source != null) DrawSourceBox(source, snap);
            if (snap != null && source != null)
            {
                DrawPreviewSummary(snap);
                EditorGUILayout.EndScrollView();
                return;
            }

            var so = new SerializedObject(menu);
            var arr = GWMenu.ControlsProp(so);
            if (arr == null || snap == null || selected >= arr.arraySize)
            {
                DrawMenuInfo(menu, controls);
                EditorGUILayout.EndScrollView();
                return;
            }

            var el = arr.GetArrayElementAtIndex(selected);
            GUILayout.Label(T("entry"), EditorStyles.boldLabel);
            if (snap.movedTo != null) EditorGUILayout.HelpBox(snap.movedTo.Length > 0 ? T("pvMoved", snap.movedTo) : T("pvRemoved"), MessageType.Info);
            else if (snap.buildName != null && snap.buildName != snap.name) EditorGUILayout.HelpBox(T("pvRenamed", GWMenu.PlainName(snap.buildName)), MessageType.Info);

            var pName = el.FindPropertyRelative("name");
            var newName = EditorGUILayout.DelayedTextField(T("name"), pName.stringValue);
            if (newName != pName.stringValue) pName.stringValue = newName;

            var pIcon = el.FindPropertyRelative("icon");
            var newIcon = EditorGUILayout.ObjectField(T("icon"), pIcon.objectReferenceValue, typeof(Texture2D), false, GUILayout.Height(EditorGUIUtility.singleLineHeight));
            if (newIcon != pIcon.objectReferenceValue) pIcon.objectReferenceValue = newIcon;

            int ti = Array.IndexOf(TypeValues, snap.type);
            int nti = EditorGUILayout.Popup(T("type"), ti, TypeKeys.Select(k => T(k)).ToArray());
            bool typeChanged = nti != ti && nti >= 0;

            var pParam = el.FindPropertyRelative("parameter")?.FindPropertyRelative("name");
            ParamField(snap.IsButtonOrToggle ? T("parameter") : T("paramOptional"), pParam,
                snap.IsButtonOrToggle ? (int)GWValueType.Bool : (int)GWValueType.Float,
                snap.IsButtonOrToggle ? null : T("paramOptionalTip"));

            if (snap.IsButtonOrToggle || !string.IsNullOrEmpty(snap.parameter))
            {
                var pVal = el.FindPropertyRelative("value");
                if (pVal != null)
                {
                    var gp = analysis.FindParam(snap.parameter, null);
                    float nv;
                    if (gp != null && gp.valueType == (int)GWValueType.Int)
                        nv = EditorGUILayout.IntSlider(T("value"), Mathf.RoundToInt(pVal.floatValue), 0, 255);
                    else if (gp != null && gp.valueType == (int)GWValueType.Bool)
                        nv = EditorGUILayout.Toggle(new GUIContent(T("value"), T("valueBoolTip")), pVal.floatValue > 0.5f) ? 1f : 0f;
                    else
                        nv = EditorGUILayout.FloatField(T("value"), pVal.floatValue);
                    if (!Mathf.Approximately(nv, pVal.floatValue)) pVal.floatValue = nv;
                }
            }

            if (snap.IsSubMenu)
            {
                var pSub = el.FindPropertyRelative("subMenu");
                var newSub = EditorGUILayout.ObjectField(T("subMenu"), pSub.objectReferenceValue, GWMenu.MenuType, false);
                if (newSub != pSub.objectReferenceValue) pSub.objectReferenceValue = newSub;
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(EditorGUIUtility.labelWidth);
                    using (new EditorGUI.DisabledScope(snap.subMenu == null))
                        if (GUILayout.Button(T("open"), EditorStyles.miniButtonLeft)) { int idx = selected; Defer(() => EnterSubmenu(idx)); }
                    if (GUILayout.Button(T("createSub"), EditorStyles.miniButtonRight)) { var m = menu; int idx = selected; Defer(() => CreateSubmenu(m, idx)); }
                }
            }

            if (snap.IsPuppet)
            {
                EditorGUILayout.Space(4);
                var axis = AxisNames(snap.type);
                var sp = el.FindPropertyRelative("subParameters");
                if (sp != null)
                {
                    if (sp.arraySize < axis.Length)
                        EditorGUILayout.HelpBox(T("slotsMissing"), MessageType.Warning);
                    for (int i = 0; i < Mathf.Min(axis.Length, sp.arraySize, snap.subParameters.Count); i++)
                        ParamField(axis[i], sp.GetArrayElementAtIndex(i).FindPropertyRelative("name"), (int)GWValueType.Float, null);
                }
                var lp = el.FindPropertyRelative("labels");
                var lnames = LabelNames(snap.type);
                if (lp != null && lnames.Length > 0)
                {
                    EditorGUILayout.Space(2);
                    GUILayout.Label(T("labels"), EditorStyles.miniBoldLabel);
                    for (int i = 0; i < Mathf.Min(lnames.Length, lp.arraySize, snap.labels.Count); i++)
                    {
                        var l = lp.GetArrayElementAtIndex(i);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            var ln = l.FindPropertyRelative("name");
                            var nl = EditorGUILayout.DelayedTextField(lnames[i], ln.stringValue);
                            if (nl != ln.stringValue) ln.stringValue = nl;
                            var li = l.FindPropertyRelative("icon");
                            var ni = EditorGUILayout.ObjectField(li.objectReferenceValue, typeof(Texture2D), false, GUILayout.Width(80));
                            if (ni != li.objectReferenceValue) li.objectReferenceValue = ni;
                        }
                    }
                }
            }

            if (typeChanged)
            {
                var data = GWControl.Read(el);
                data.type = TypeValues[nti];
                data.ResizeForType();
                data.Write(el);
            }
            if (so.hasModifiedProperties)
            {
                GWMenu.Commit(so, T("undoEdit"));
                dirty = true;
            }

            DrawParamFileSettings(snap);

            // diagnostics
            EditorGUILayout.Space(6);
            GUILayout.Label(T("diagnosis"), EditorStyles.boldLabel);
            var issues = analysis.Issues(snap);
            if (issues.Count == 0) GUILayout.Label(T("noIssues"), okMini);
            foreach (var i in issues)
                EditorGUILayout.HelpBox(i.text, i.severity == GWSeverity.Error ? MessageType.Error : i.severity == GWSeverity.Warning ? MessageType.Warning : MessageType.Info);
            DrawUsage(snap);

            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                var m = menu;
                int idx = selected;
                using (new EditorGUI.DisabledScope(analysis.OwnCount(menu) >= GWMenu.MaxControls))
                    if (GUILayout.Button(T("duplicate"))) Defer(() => Duplicate(m, idx));
                if (GUILayout.Button(T("moveTo"))) Defer(() => ShowMoveMenu(m, idx));
                var old = GUI.backgroundColor;
                GUI.backgroundColor = new Color(1f, 0.55f, 0.5f);
                if (GUILayout.Button(T("delete"))) Defer(() => Delete(m, idx));
                GUI.backgroundColor = old;
            }

            EditorGUILayout.Space(8);
            DrawMenuAssetLine(menu);
            EditorGUILayout.EndScrollView();
        }

        // ------------------------------------------------------------------ entries added during the build

        /// <summary>Menus that other tools add during the build are only shown, never edited.</summary>
        bool Locked(ScriptableObject menu) => analysis.SourceOf(menu) != null;

        bool Blocked(ScriptableObject menu)
        {
            if (!Locked(menu)) return false;
            Notify(T("pvBlocked"));
            return true;
        }

        void DrawSourceBox(GWBuildSource s, GWControl entry)
        {
            bool preview = entry != null && entry.preview;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                var old = GUI.contentColor;
                if (EditorGUIUtility.isProSkin) GUI.contentColor = Color.Lerp(GWRadialMenu.ColPreview, Color.white, 0.35f);
                GUILayout.Label(preview && entry.original != null ? T("pvMovedTitle", s.tool) : preview ? T("pvTitle", s.tool) : T("pvInside", s.tool), previewTitle);
                GUI.contentColor = old;
                GUILayout.Label(preview && entry.original != null ? T("pvMovedHere", entry.originalPath) : T("pvReadOnly", s.Title), wrapMini);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (entry != null && entry.IsSubMenu && entry.subMenu != null && GUILayout.Button(T("open"), EditorStyles.miniButton))
                    {
                        int idx = selected;
                        Defer(() => EnterSubmenu(idx));
                    }
                    if (GUILayout.Button(new GUIContent(T("pvSelect"), T("pvSelectTip")), EditorStyles.miniButton)) Defer(() => SelectSource(s));
                }
            }
            EditorGUILayout.Space(4);
        }

        static void SelectSource(GWBuildSource s)
        {
            if (s?.component == null) return;
            Selection.activeGameObject = s.component.gameObject;
            EditorGUIUtility.PingObject(s.component.gameObject);
        }

        void DrawPreviewSummary(GWControl c)
        {
            EditorGUILayout.LabelField(T("name"), DisplayName(c));
            EditorGUILayout.LabelField(T("type"), TypeShort(c));
            foreach (var p in c.ReferencedParameters().Distinct())
            {
                var info = analysis.FindParam(p, c.source);
                EditorGUILayout.LabelField(T("parameter"), p + (info != null ? $"   ({TypeName(info.valueType)})" : ""));
            }
            if (c.IsButtonOrToggle) EditorGUILayout.LabelField(T("value"), c.value.ToString("0.##", CultureInfo.InvariantCulture));
            foreach (var i in analysis.Issues(c)) EditorGUILayout.HelpBox(i.text, MessageType.Warning);
        }

        void DrawMenuInfo(ScriptableObject menu, List<GWControl> controls)
        {
            GUILayout.Label(navPath.Count > 1 ? navNames[navNames.Count - 1] : T("root"), EditorStyles.boldLabel);
            GUILayout.Label(T("selectHint"), wrapMini);
            EditorGUILayout.Space(4);
            if (AssetDatabase.Contains(menu)) DrawMenuAssetLine(menu);
            EditorGUILayout.Space(4);
            int problems = controls.Count(c => analysis.WorstWithSubtree(c) >= GWSeverity.Warning);
            int own = analysis.OwnCount(menu);
            GUILayout.Label(T("menuSummary", own, GWMenu.MaxControls, problems), wrapMini);
            if (own > GWMenu.MaxControls) EditorGUILayout.HelpBox(T("issTooMany", own), MessageType.Error);
            EditorGUILayout.Space(8);
            using (new EditorGUI.DisabledScope(own >= GWMenu.MaxControls || Locked(menu)))
                if (GUILayout.Button(new GUIContent(T("add"), T("addTip")), GUILayout.Height(28)))
                    Defer(() => OpenNewEntry((int)GWControlType.Toggle));
            if (own >= GWMenu.MaxControls) GUILayout.Label(T("menuFull"), wrapMini);
        }

        void DrawMenuAssetLine(ScriptableObject menu)
        {
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField(T("menuFile"), menu, typeof(ScriptableObject), false);
        }

        void DrawUsage(GWControl c)
        {
            foreach (var p in c.ReferencedParameters().Distinct())
            {
                EditorGUILayout.Space(2);
                GUILayout.Label(p, EditorStyles.miniBoldLabel);
                analysis.menuUse.TryGetValue(p, out var mu);
                int menuCount = mu?.Count ?? 0;
                GUILayout.Label(new GUIContent(T("useMenu", menuCount), mu != null ? string.Join("\n", mu) : ""), wrapMini);
                if (scan != null)
                {
                    scan.animatorUse.TryGetValue(p, out var au);
                    if (au != null && au.Count > 0)
                        GUILayout.Label(new GUIContent(T("useAnim", string.Join(", ", au.Take(3)) + (au.Count > 3 ? " …" : "")), string.Join("\n", au)), wrapMini);
                    else GUILayout.Label(T("useAnimNone"), wrapMini);
                    if (scan.driverWrites.TryGetValue(p, out var dw))
                        GUILayout.Label(new GUIContent(T("useDriver", dw.Count), string.Join("\n", dw)), wrapMini);
                    if (scan.componentUse.TryGetValue(p, out var cu))
                        GUILayout.Label(new GUIContent(T("useComp", string.Join(", ", cu.Take(2)) + (cu.Count > 2 ? " …" : "")), string.Join("\n", cu)), wrapMini);
                }
            }
        }

        void ParamField(string label, SerializedProperty prop, int newParamType, string tooltip)
        {
            if (prop == null) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                var v = EditorGUILayout.DelayedTextField(new GUIContent(label, tooltip), prop.stringValue);
                if (v != prop.stringValue) prop.stringValue = v.Trim();
                if (GUILayout.Button(new GUIContent("…", T("pickParam")), EditorStyles.miniButton, GUILayout.Width(24)))
                    ShowParamPicker(prop.serializedObject.targetObject, prop.propertyPath);
            }
            var name = prop.stringValue;
            if (string.IsNullOrEmpty(name)) return;
            if (!analysis.paramByName.ContainsKey(name) && analysis.FindParam(name, null) != null)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(EditorGUIUtility.labelWidth);
                    GUILayout.Label(ParamSummary(analysis.FindParam(name, null)) + " · " + T("pvBadge"), wrapMini);
                }
            }
            else if (analysis.paramByName.TryGetValue(name, out var gp))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(EditorGUIUtility.labelWidth);
                    GUILayout.Label(ParamSummary(gp), wrapMini);
                }
            }
            else if (GWMenu.BuiltIns.Contains(name))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(EditorGUIUtility.labelWidth);
                    GUILayout.Label(T("builtIn"), EditorStyles.miniLabel);
                }
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(EditorGUIUtility.labelWidth);
                    GUILayout.Label(T("notInList"), errorMini);
                    using (new EditorGUI.DisabledScope(paramsAsset == null))
                        if (GUILayout.Button(T("addParam"), EditorStyles.miniButton, GUILayout.Width(90)))
                        {
                            var n = name;
                            Defer(() => GWMenu.AddParam(paramsAsset, n, newParamType, T("undoAddParam")));
                        }
                }
            }
        }

        string ParamSummary(GWParam p) =>
            $"{TypeName(p.valueType)} · {(p.synced ? T("synced") : T("local"))} · {(p.saved ? T("saved") : T("notSaved"))} · {p.Cost} {T("bitUnit")}";

        void ShowParamPicker(Object target, string propertyPath)
        {
            var gm = new GenericMenu();
            if (analysis.parameters.Count == 0) gm.AddDisabledItem(new GUIContent(T("noParamsInList")));
            foreach (var p in analysis.parameters.OrderBy(x => x.name, StringComparer.OrdinalIgnoreCase))
            {
                var name = p.name;
                gm.AddItem(new GUIContent($"{name}   [{TypeName(p.valueType)}]"), false, () => SetStringProperty(target, propertyPath, name));
            }
            gm.ShowAsContext();
        }

        void SetStringProperty(Object target, string propertyPath, string value)
        {
            if (target == null) return;
            var so = new SerializedObject(target);
            var p = so.FindProperty(propertyPath);
            if (p == null || p.stringValue == value) return;
            p.stringValue = value;
            GWMenu.Commit(so, T("undoEdit"));
            dirty = true;
            Repaint();
        }

        // ------------------------------------------------------------------ context menus

        void ShowControlMenu(ScriptableObject menu, int idx)
        {
            var shown = analysis.Controls(menu);
            if (idx >= 0 && idx < shown.Count && (shown[idx].preview || Locked(menu)))
            {
                var pc = shown[idx];
                var pm = new GenericMenu();
                if (pc.IsSubMenu && pc.subMenu != null)
                    pm.AddItem(new GUIContent(T("ctxOpen")), false, () => { if (menu == CurrentMenu) EnterSubmenu(idx); Repaint(); });
                if (pc.source != null) pm.AddItem(new GUIContent(T("pvSelect")), false, () => SelectSource(pc.source));
                pm.ShowAsContext();
                return;
            }
            var controls = GWMenu.ReadControls(menu);
            if (idx < 0 || idx >= controls.Count) return;
            var c = controls[idx];
            int n = controls.Count;
            bool full = n >= GWMenu.MaxControls;
            var gm = new GenericMenu();

            if (c.IsSubMenu && c.subMenu != null)
            {
                gm.AddItem(new GUIContent(T("ctxOpen")), false, () => { if (menu == CurrentMenu) EnterSubmenu(idx); Repaint(); });
                gm.AddSeparator("");
            }
            AddItem(gm, T("ctxDuplicate"), !full, () => Duplicate(menu, idx));
            AddItem(gm, T("ctxCopy"), true, () => clipboard = c.Clone());
            AddItem(gm, T("ctxCut"), true, () => { clipboard = c.Clone(); Delete(menu, idx); });
            AddItem(gm, T("ctxPaste"), clipboard != null && !full, () => Paste(menu));
            gm.AddSeparator("");
            AddItem(gm, T("ctxEarlier"), idx > 0, () => MoveWithin(menu, idx, idx - 1));
            AddItem(gm, T("ctxLater"), idx < n - 1, () => MoveWithin(menu, idx, idx + 1));
            AddMoveTargets(gm, T("ctxMoveTo") + "/", menu, idx, c);
            gm.AddSeparator("");
            AddItem(gm, T("ctxDelete"), true, () => Delete(menu, idx));
            gm.ShowAsContext();
        }

        void ShowMoveMenu(ScriptableObject menu, int idx)
        {
            var controls = GWMenu.ReadControls(menu);
            if (idx < 0 || idx >= controls.Count) return;
            var gm = new GenericMenu();
            AddMoveTargets(gm, "", menu, idx, controls[idx]);
            gm.ShowAsContext();
        }

        void AddMoveTargets(GenericMenu gm, string prefix, ScriptableObject menu, int idx, GWControl c)
        {
            var targets = MenuPaths();
            bool any = false;
            foreach (var (target, path) in targets)
            {
                if (target == menu || Locked(target)) continue;
                any = true;
                bool cycle = c.IsSubMenu && GWMenu.ContainsMenu(c.subMenu, target);
                bool full = analysis.OwnCount(target) >= GWMenu.MaxControls;
                var label = prefix + path.Replace("/", "∕") + (full ? "  (8/8)" : "") + (cycle ? "  ↺" : "");
                var t = target;
                AddItem(gm, label, !cycle && !full, () => MoveToMenu(menu, idx, t));
            }
            if (!any) gm.AddDisabledItem(new GUIContent(prefix + T("noTargets")));
        }

        /// <summary>All menus reachable from the root with a readable path, root first.</summary>
        List<(ScriptableObject menu, string path)> MenuPaths()
        {
            var list = new List<(ScriptableObject, string)>();
            var seen = new HashSet<ScriptableObject>();
            void Walk(ScriptableObject m, string path)
            {
                if (m == null || !seen.Add(m)) return;
                list.Add((m, path));
                foreach (var c in analysis.Controls(m))
                    if (c.IsSubMenu && c.subMenu != null) Walk(c.subMenu, path + " › " + DisplayName(c));
            }
            Walk(rootMenu, T("root"));
            return list;
        }

        void ShowEmptyAreaMenu(ScriptableObject menu)
        {
            if (Blocked(menu)) return;
            bool full = GWMenu.ControlCount(menu) >= GWMenu.MaxControls;
            var gm = new GenericMenu();
            for (int i = 0; i < TypeValues.Length; i++)
            {
                int t = TypeValues[i];
                AddItem(gm, T("ctxNew") + "/" + T(TypeKeys[i]), !full, () => OpenNewEntry(t));
            }
            AddItem(gm, T("ctxPaste"), clipboard != null && !full, () => Paste(menu));
            gm.ShowAsContext();
        }

        void AddItem(GenericMenu gm, string label, bool enabled, Action action)
        {
            if (enabled) gm.AddItem(new GUIContent(label), false, () => { action(); dirty = true; Repaint(); });
            else gm.AddDisabledItem(new GUIContent(label));
        }

        // ------------------------------------------------------------------ operations

        int Append(ScriptableObject menu, GWControl c, string undo)
        {
            var so = new SerializedObject(menu);
            var arr = GWMenu.ControlsProp(so);
            if (arr == null) return -1;
            arr.arraySize++;
            c.Write(arr.GetArrayElementAtIndex(arr.arraySize - 1));
            GWMenu.Commit(so, undo);
            return arr.arraySize - 1;
        }

        // ------------------------------------------------------------------ new entry form

        static bool TypeUsesParam(int type) =>
            type == (int)GWControlType.Toggle || type == (int)GWControlType.Button || type == (int)GWControlType.RadialPuppet;

        void OpenNewEntry(int type)
        {
            if (Blocked(CurrentMenu)) return;
            if (GWMenu.ControlCount(CurrentMenu) >= GWMenu.MaxControls) { Notify(T("menuFull")); return; }
            draft = new NewDraft();
            selected = -1;
            SetDraftType(draft, type, true);
        }

        void SetDraftType(NewDraft d, int type, bool renameDefault)
        {
            int oldTi = Array.IndexOf(TypeValues, d.type);
            bool defaultName = renameDefault || d.name == T("newEntry", oldTi >= 0 ? T(TypeKeys[oldTi]) : "?");
            d.type = type;
            int ti = Array.IndexOf(TypeValues, type);
            if (defaultName) SetDraftName(d, T("newEntry", ti >= 0 ? T(TypeKeys[ti]) : "?"));
            if (type == (int)GWControlType.RadialPuppet) { d.paramType = (int)GWValueType.Float; d.defaultValue = 0f; }
            else if (d.paramType == (int)GWValueType.Float) { d.paramType = (int)GWValueType.Bool; d.defaultValue = 0f; d.value = 1f; }
            if (!d.newParam && !DraftParamChoices(d).Contains(d.existingParam)) d.existingParam = "";
        }

        void SetDraftName(NewDraft d, string name)
        {
            d.name = name;
            if (!d.paramNameEdited) d.paramName = SuggestParamName(name);
        }

        /// <summary>Entry name without spaces / special characters, made unique within the parameter list.</summary>
        string SuggestParamName(string entryName)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var ch in entryName ?? "")
                if (char.IsLetterOrDigit(ch) || ch == '_' || ch == '/' || ch == '-') sb.Append(ch);
            var baseName = sb.Length > 0 ? sb.ToString() : "NewParameter";
            var n = baseName;
            for (int i = 2; analysis.paramByName.ContainsKey(n) || GWMenu.BuiltIns.Contains(n); i++) n = baseName + "_" + i;
            return n;
        }

        /// <summary>Existing parameters the entry type can use (radial puppets need a Float).</summary>
        List<string> DraftParamChoices(NewDraft d) => analysis.parameters
            .Where(p => d.type != (int)GWControlType.RadialPuppet || p.valueType == (int)GWValueType.Float)
            .Select(p => p.name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

        int DraftValueType(NewDraft d)
        {
            if (d.newParam) return d.type == (int)GWControlType.RadialPuppet ? (int)GWValueType.Float : d.paramType;
            return analysis.paramByName.TryGetValue(d.existingParam ?? "", out var gp) ? gp.valueType : (int)GWValueType.Bool;
        }

        /// <summary>Why the entry cannot be created yet, or null.</summary>
        string DraftError(NewDraft d, ScriptableObject menu)
        {
            if (GWMenu.ControlCount(menu) >= GWMenu.MaxControls) return T("menuFull");
            if (Locked(menu)) return T("pvBlocked");
            if (TypeUsesParam(d.type))
            {
                if (d.newParam)
                {
                    var pn = (d.paramName ?? "").Trim();
                    if (paramsAsset == null) return T("errNoParamsAsset");
                    if (pn.Length == 0) return T("errParamEmpty");
                    if (GWMenu.BuiltIns.Contains(pn)) return T("errParamBuiltIn");
                    if (analysis.paramByName.ContainsKey(pn)) return T("errParamExists");
                    int cost = GWMenu.TypeCost(DraftValueType(d));
                    if (d.synced && analysis.usedBits + cost > analysis.maxBits)
                        return T("errOverBudget", cost, Mathf.Max(0, analysis.maxBits - analysis.usedBits));
                }
                else if (string.IsNullOrEmpty(d.existingParam)) return T("errPickParam");
            }
            if (d.type == (int)GWControlType.SubMenu && !d.createSubMenu)
            {
                if (d.subMenu == null) return T("errPickSub");
                if (GWMenu.ContainsMenu(d.subMenu, menu)) return T("moveCycle");
            }
            return null;
        }

        void DrawNewEntryForm(ScriptableObject menu, List<GWControl> controls, NewDraft d)
        {
            GUILayout.Label(T("newTitle"), EditorStyles.boldLabel);
            GUILayout.Label(T("newIn", navPath.Count > 1 ? navNames[navNames.Count - 1] : T("root"), controls.Count, GWMenu.MaxControls), wrapMini);
            EditorGUILayout.Space(4);

            var nn = EditorGUILayout.TextField(T("name"), d.name);
            if (nn != d.name) Defer(() => SetDraftName(d, nn));
            var ni = (Texture2D)EditorGUILayout.ObjectField(T("icon"), d.icon, typeof(Texture2D), false, GUILayout.Height(EditorGUIUtility.singleLineHeight));
            if (ni != d.icon) Defer(() => d.icon = ni);
            int ti = Array.IndexOf(TypeValues, d.type);
            int nti = EditorGUILayout.Popup(T("type"), ti, TypeKeys.Select(k => T(k)).ToArray());
            if (nti != ti && nti >= 0) { int t = TypeValues[nti]; Defer(() => SetDraftType(d, t, false)); }

            EditorGUILayout.Space(6);
            if (TypeUsesParam(d.type)) DrawDraftParam(d);
            else if (d.type == (int)GWControlType.SubMenu)
            {
                bool cs = EditorGUILayout.ToggleLeft(new GUIContent(T("newSubCreate"), T("newSubCreateTip")), d.createSubMenu);
                if (cs != d.createSubMenu) Defer(() => d.createSubMenu = cs);
                if (!d.createSubMenu)
                {
                    var sm = (ScriptableObject)EditorGUILayout.ObjectField(T("subMenu"), d.subMenu, GWMenu.MenuType, false);
                    if (sm != d.subMenu) Defer(() => d.subMenu = sm);
                }
            }
            else GUILayout.Label(T("newPuppetHint"), wrapMini);

            EditorGUILayout.Space(8);
            var err = DraftError(d, menu);
            if (err != null) EditorGUILayout.HelpBox(err, MessageType.Warning);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(err != null))
                    if (GUILayout.Button(T("newCreate"), GUILayout.Height(26))) Defer(() => CreateFromDraft(d));
                if (GUILayout.Button(T("cancel"), GUILayout.Height(26), GUILayout.Width(100))) Defer(() => draft = null);
            }
        }

        void DrawDraftParam(NewDraft d)
        {
            GUILayout.Label(T("parameter"), EditorStyles.miniBoldLabel);
            int mode = GUILayout.Toolbar(d.newParam ? 0 : 1, new[] { T("newParamNew"), T("newParamExisting") });
            if (mode != (d.newParam ? 0 : 1)) Defer(() => d.newParam = mode == 0);
            EditorGUILayout.Space(2);
            bool radial = d.type == (int)GWControlType.RadialPuppet;

            if (d.newParam)
            {
                var pn = EditorGUILayout.TextField(T("newParamName"), d.paramName);
                if (pn != d.paramName) Defer(() => { d.paramName = pn; d.paramNameEdited = true; });

                if (radial)
                {
                    using (new EditorGUI.DisabledScope(true))
                        EditorGUILayout.Popup(T("newParamType"), 0, new[] { TypeName((int)GWValueType.Float) });
                }
                else
                {
                    int cur = d.paramType == (int)GWValueType.Int ? 1 : 0;
                    int nt = EditorGUILayout.Popup(T("newParamType"), cur, new[] { TypeName((int)GWValueType.Bool), TypeName((int)GWValueType.Int) });
                    if (nt != cur) Defer(() => { d.paramType = nt == 1 ? (int)GWValueType.Int : (int)GWValueType.Bool; d.defaultValue = 0f; d.value = 1f; });
                    if (d.paramType == (int)GWValueType.Int) DrawDraftValue(d, (int)GWValueType.Int);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(new GUIContent(T("pendDefault"), T("newDefaultTip")), GUILayout.Width(EditorGUIUtility.labelWidth));
                    float nd = DefaultValueField(DraftValueType(d), d.defaultValue);
                    if (!Mathf.Approximately(nd, d.defaultValue)) Defer(() => d.defaultValue = nd);
                    GUILayout.FlexibleSpace();
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool ns = EditorGUILayout.ToggleLeft(new GUIContent(T("paramSynced"), T("newSyncedTip")), d.synced, GUILayout.Width(150));
                    if (ns != d.synced) Defer(() => d.synced = ns);
                    bool nsv = EditorGUILayout.ToggleLeft(new GUIContent(T("pendSaved"), T("newSavedTip")), d.saved, GUILayout.Width(150));
                    if (nsv != d.saved) Defer(() => d.saved = nsv);
                }
                int cost = GWMenu.TypeCost(DraftValueType(d));
                GUILayout.Label(d.synced
                    ? T("newCost", cost, analysis.usedBits + cost, analysis.maxBits)
                    : T("newCostLocal"), wrapMini);
            }
            else
            {
                var choices = DraftParamChoices(d);
                if (choices.Count == 0) GUILayout.Label(radial ? T("newNoFloatParams") : T("noParamsInList"), wrapMini);
                else
                {
                    int cur = choices.IndexOf(d.existingParam);
                    var labels = choices.Select(n => analysis.paramByName.TryGetValue(n, out var gp) ? $"{n}   [{TypeName(gp.valueType)}]" : n).ToArray();
                    int np = EditorGUILayout.Popup(T("parameter"), cur, labels);
                    if (np != cur && np >= 0) { var pick = choices[np]; Defer(() => { d.existingParam = pick; d.value = 1f; }); }
                    if (analysis.paramByName.TryGetValue(d.existingParam ?? "", out var sel))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            GUILayout.Space(EditorGUIUtility.labelWidth);
                            GUILayout.Label(ParamSummary(sel), wrapMini);
                        }
                        if (!radial && sel.valueType != (int)GWValueType.Bool) DrawDraftValue(d, sel.valueType);
                    }
                }
            }
        }

        /// <summary>The value the toggle / button sets (only needed for Int and Float parameters).</summary>
        void DrawDraftValue(NewDraft d, int valueType)
        {
            float nv = valueType == (int)GWValueType.Int
                ? EditorGUILayout.IntSlider(new GUIContent(T("value"), T("newValueTip")), Mathf.RoundToInt(d.value), 0, 255)
                : EditorGUILayout.FloatField(new GUIContent(T("value"), T("newValueTip")), d.value);
            if (!Mathf.Approximately(nv, d.value)) Defer(() => d.value = nv);
        }

        void CreateFromDraft(NewDraft d)
        {
            var menu = CurrentMenu;
            if (d == null || menu == null) return;
            var err = DraftError(d, menu);
            if (err != null) { Notify(err); return; }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(T("undoAdd"));

            var c = new GWControl { type = d.type, name = (d.name ?? "").Trim(), icon = d.icon, value = 1f };
            c.ResizeForType();
            if (TypeUsesParam(d.type))
            {
                int vt = DraftValueType(d);
                string pn;
                if (d.newParam)
                {
                    pn = d.paramName.Trim();
                    GWMenu.AddParam(paramsAsset, pn, vt, T("undoAddParam"), d.defaultValue, d.saved, d.synced);
                }
                else pn = d.existingParam;

                if (d.type == (int)GWControlType.RadialPuppet) c.subParameters[0] = pn;
                else
                {
                    c.parameter = pn;
                    c.value = vt == (int)GWValueType.Bool ? 1f : vt == (int)GWValueType.Int ? Mathf.Clamp(Mathf.Round(d.value), 0f, 255f) : d.value;
                }
            }
            else if (d.type == (int)GWControlType.SubMenu)
                c.subMenu = d.createSubMenu ? CreateMenuAsset(menu, c.name) : d.subMenu;

            int idx = Append(menu, c, T("undoAdd"));
            Undo.CollapseUndoOperations(group);
            draft = null;
            selected = idx;
            Notify(T("newCreated", DisplayName(c)));
            dirty = true;
        }

        /// <summary>Creates an empty expressions menu next to <paramref name="parent"/>.</summary>
        ScriptableObject CreateMenuAsset(ScriptableObject parent, string entryName)
        {
            var path = AssetDatabase.GetAssetPath(parent);
            if (string.IsNullOrEmpty(path)) return null;
            var baseName = string.IsNullOrEmpty(entryName) ? "Menu" : entryName;
            foreach (var ch in Path.GetInvalidFileNameChars()) baseName = baseName.Replace(ch, '_');
            var dir = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "Assets";
            var newPath = AssetDatabase.GenerateUniqueAssetPath($"{dir}/{parent.name} - {baseName}.asset");
            var asset = CreateInstance(GWMenu.MenuType);
            AssetDatabase.CreateAsset(asset, newPath);
            AssetDatabase.SaveAssets();
            return asset;
        }

        void Paste(ScriptableObject menu)
        {
            if (clipboard == null || Blocked(menu)) return;
            if (GWMenu.ControlCount(menu) >= GWMenu.MaxControls) { Notify(T("menuFull")); return; }
            var c = clipboard.Clone();
            if (c.IsSubMenu && GWMenu.ContainsMenu(c.subMenu, menu)) { Notify(T("moveCycle")); return; }
            int idx = Append(menu, c, T("undoPaste"));
            if (menu == CurrentMenu) selected = idx;
            dirty = true;
        }

        void Duplicate(ScriptableObject menu, int idx)
        {
            if (Blocked(menu)) return;
            var so = new SerializedObject(menu);
            var arr = GWMenu.ControlsProp(so);
            if (arr == null || idx < 0 || idx >= arr.arraySize) return;
            if (arr.arraySize >= GWMenu.MaxControls) { Notify(T("menuFull")); return; }
            arr.InsertArrayElementAtIndex(idx);
            var n = arr.GetArrayElementAtIndex(idx + 1).FindPropertyRelative("name");
            if (n != null) n.stringValue += T("copySuffix");
            GWMenu.Commit(so, T("undoDuplicate"));
            if (menu == CurrentMenu) selected = idx + 1;
            dirty = true;
        }

        void Delete(ScriptableObject menu, int idx)
        {
            if (Blocked(menu)) return;
            var so = new SerializedObject(menu);
            var arr = GWMenu.ControlsProp(so);
            if (arr == null || idx < 0 || idx >= arr.arraySize) return;
            var c = GWControl.Read(arr.GetArrayElementAtIndex(idx));
            var names = GWMenu.ParametersInSubtree(c);
            arr.DeleteArrayElementAtIndex(idx);
            GWMenu.Commit(so, T("undoDelete"));
            if (menu == CurrentMenu) selected = -1;
            OfferUnsync(names);
        }

        void MoveWithin(ScriptableObject menu, int from, int to)
        {
            if (Blocked(menu)) return;
            var so = new SerializedObject(menu);
            var arr = GWMenu.ControlsProp(so);
            if (arr == null || from < 0 || to < 0 || from >= arr.arraySize || to >= arr.arraySize || from == to) return;
            arr.MoveArrayElement(from, to);
            GWMenu.Commit(so, T("undoReorder"));
            if (menu == CurrentMenu) selected = to;
            dirty = true;
        }

        void MoveToMenu(ScriptableObject src, int idx, ScriptableObject dst)
        {
            if (src == null || dst == null || src == dst || Blocked(src) || Blocked(dst)) return;
            if (GWMenu.ControlCount(dst) >= GWMenu.MaxControls) { Notify(T("menuFull")); return; }
            var so = new SerializedObject(src);
            var arr = GWMenu.ControlsProp(so);
            if (arr == null || idx < 0 || idx >= arr.arraySize) return;
            var c = GWControl.Read(arr.GetArrayElementAtIndex(idx));
            if (c.IsSubMenu && GWMenu.ContainsMenu(c.subMenu, dst)) { Notify(T("moveCycle")); return; }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            arr.DeleteArrayElementAtIndex(idx);
            GWMenu.Commit(so, T("undoMove"));
            Append(dst, c, T("undoMove"));
            Undo.CollapseUndoOperations(group);
            if (src == CurrentMenu) selected = -1;
            Notify(T("moved", DisplayName(c)));
            dirty = true;
        }

        void CreateSubmenu(ScriptableObject menu, int idx)
        {
            if (Blocked(menu)) return;
            var controls = GWMenu.ReadControls(menu);
            if (idx < 0 || idx >= controls.Count) return;
            var asset = CreateMenuAsset(menu, controls[idx].name);
            if (asset == null) return;

            var so = new SerializedObject(menu);
            var arr = GWMenu.ControlsProp(so);
            var p = arr?.GetArrayElementAtIndex(idx).FindPropertyRelative("subMenu");
            if (p == null) return;
            p.objectReferenceValue = asset;
            GWMenu.Commit(so, T("undoEdit"));
            Notify(T("subCreated", Path.GetFileName(AssetDatabase.GetAssetPath(asset))));
            dirty = true;
        }

        void HandleCommands()
        {
            if (tab != Tab.Menu || rootMenu == null) return;
            var e = Event.current;
            if (e.type != EventType.ValidateCommand && e.type != EventType.ExecuteCommand) return;
            if (EditorGUIUtility.editingTextField) return;
            var menu = CurrentMenu;
            int count = analysis.OwnCount(menu); // previews come last and cannot be edited here
            bool hasSel = !Locked(menu) && selected >= 0 && selected < count;
            int idx = selected;
            bool exec = e.type == EventType.ExecuteCommand;
            Action action = null;
            switch (e.commandName)
            {
                case "Delete":
                case "SoftDelete":
                    if (hasSel) action = () => Delete(menu, idx);
                    break;
                case "Duplicate":
                    if (hasSel && count < GWMenu.MaxControls) action = () => Duplicate(menu, idx);
                    break;
                case "Copy":
                    if (hasSel) action = () => clipboard = analysis.Controls(menu)[idx].Clone();
                    break;
                case "Cut":
                    if (hasSel) action = () => { clipboard = analysis.Controls(menu)[idx].Clone(); Delete(menu, idx); };
                    break;
                case "Paste":
                    if (clipboard != null && count < GWMenu.MaxControls) action = () => Paste(menu);
                    break;
            }
            if (action == null) return;
            if (exec) Defer(action);
            e.Use();
        }

        // ================================================================== parameters tab

        void DrawParamsTab()
        {
            if (paramsAsset == null)
            {
                EditorGUILayout.HelpBox(T("noParams"), MessageType.Info);
                return;
            }
            var a = analysis;
            var r = GUILayoutUtility.GetRect(18f, 20f, GUILayout.ExpandWidth(true));
            EditorGUI.ProgressBar(r, Mathf.Clamp01(a.usedBits / (float)Mathf.Max(1, a.maxBits)), T("bits", a.usedBits, a.maxBits, a.maxBits - a.usedBits));

            var candidates = a.parameters.Where(p => p.synced && !a.InMenu(p.name)).ToList();
            EditorGUILayout.HelpBox(T("paramsIntro", candidates.Count, candidates.Sum(p => p.Cost)), MessageType.Info);
            if (scan == null) EditorGUILayout.HelpBox(T("paramsNoScan"), MessageType.Warning);

            var filter = paramSearch; // rows of this pass use the filter from the Layout pass
            var filterOnly = paramOnlyCandidates;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                var ns = EditorGUILayout.TextField(paramSearch, EditorStyles.toolbarSearchField, GUILayout.MinWidth(160));
                if (ns != paramSearch) Defer(() => paramSearch = ns);
                var oc = GUILayout.Toggle(paramOnlyCandidates, T("onlyCandidates"), EditorStyles.toolbarButton);
                if (oc != paramOnlyCandidates) Defer(() => paramOnlyCandidates = oc);
                GUILayout.FlexibleSpace();
            }

            const float wChk = 20, wType = 50, wFlag = 52, wBits = 36, wMenu = 54, wAnim = 70, wStatus = 230;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(wChk + 4);
                GUILayout.Label(T("colName"), EditorStyles.miniBoldLabel, GUILayout.MinWidth(120));
                GUILayout.Label(T("colType"), EditorStyles.miniBoldLabel, GUILayout.Width(wType));
                GUILayout.Label(T("colSynced"), EditorStyles.miniBoldLabel, GUILayout.Width(wFlag));
                GUILayout.Label(T("colSaved"), EditorStyles.miniBoldLabel, GUILayout.Width(wFlag));
                GUILayout.Label(T("colBits"), EditorStyles.miniBoldLabel, GUILayout.Width(wBits));
                GUILayout.Label(T("colMenu"), EditorStyles.miniBoldLabel, GUILayout.Width(wMenu));
                GUILayout.Label(T("colAnim"), EditorStyles.miniBoldLabel, GUILayout.Width(wAnim));
                GUILayout.Label(T("colStatus"), EditorStyles.miniBoldLabel, GUILayout.Width(wStatus));
            }

            paramScroll = EditorGUILayout.BeginScrollView(paramScroll);
            foreach (var p in a.parameters)
            {
                bool cand = p.synced && !a.InMenu(p.name);
                if (filterOnly && !cand) continue;
                if (!string.IsNullOrEmpty(filter) && p.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;

                using (new EditorGUILayout.HorizontalScope())
                {
                    bool chk = paramChecked.Contains(p.name);
                    bool nchk = EditorGUILayout.Toggle(chk, GUILayout.Width(wChk));
                    if (nchk != chk) { if (nchk) paramChecked.Add(p.name); else paramChecked.Remove(p.name); }
                    GUILayout.Label(new GUIContent(p.name, p.name), GUILayout.MinWidth(120));
                    GUILayout.Label(TypeName(p.valueType), GUILayout.Width(wType));

                    bool ns = EditorGUILayout.Toggle(p.synced, GUILayout.Width(wFlag));
                    if (ns != p.synced)
                    {
                        var n = p.name;
                        Defer(() => GWMenu.SetParamFlag(paramsAsset, new[] { n }, "networkSynced", ns, ns ? T("undoSync") : T("undoUnsync")));
                    }
                    bool nsv = EditorGUILayout.Toggle(p.saved, GUILayout.Width(wFlag));
                    if (nsv != p.saved)
                    {
                        var n = p.name;
                        Defer(() => GWMenu.SetParamFlag(paramsAsset, new[] { n }, "saved", nsv, T("undoEdit")));
                    }
                    GUILayout.Label(p.Cost.ToString(CultureInfo.InvariantCulture), GUILayout.Width(wBits));

                    a.menuUse.TryGetValue(p.name, out var mu);
                    GUILayout.Label(new GUIContent((mu?.Count ?? 0).ToString(CultureInfo.InvariantCulture), mu != null ? string.Join("\n", mu) : T("useMenu", 0)), GUILayout.Width(wMenu));
                    if (scan != null)
                    {
                        scan.animatorUse.TryGetValue(p.name, out var au);
                        GUILayout.Label(new GUIContent((au?.Count ?? 0).ToString(CultureInfo.InvariantCulture), au != null ? string.Join("\n", au) : T("useAnimNone")), GUILayout.Width(wAnim));
                    }
                    else GUILayout.Label("?", GUILayout.Width(wAnim));

                    var (status, style, tip) = ParamStatus(p);
                    GUILayout.Label(new GUIContent(status, tip), style, GUILayout.Width(wStatus));
                }
            }
            EditorGUILayout.EndScrollView();

            var checkedParams = a.parameters.Where(p => paramChecked.Contains(p.name)).ToList();
            int checkedBits = checkedParams.Sum(p => p.Cost);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent(T("selectSafe"), T("selectSafeTip")), GUILayout.Width(200)))
                    Defer(() =>
                    {
                        paramChecked.Clear();
                        foreach (var p in analysis.parameters)
                            if (p.synced && !analysis.InMenu(p.name) && !analysis.UnsyncNotes(p.name).Any(x => x.caution))
                                paramChecked.Add(p.name);
                    });
                if (GUILayout.Button(T("selectNone"), GUILayout.Width(110))) Defer(() => paramChecked.Clear());
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(checkedBits == 0))
                    if (GUILayout.Button(T("unsyncChecked", checkedParams.Count(p => p.synced), checkedBits), GUILayout.Height(24)))
                    {
                        var names = checkedParams.Where(p => p.synced).Select(p => p.name).ToList();
                        Defer(() =>
                        {
                            int n = GWMenu.SetParamFlag(paramsAsset, names, "networkSynced", false, T("undoUnsync"));
                            Notify(T("unsyncDone", n, checkedBits));
                            paramChecked.Clear();
                        });
                    }
                using (new EditorGUI.DisabledScope(checkedParams.Count == 0))
                    if (GUILayout.Button(T("removeChecked", checkedParams.Count), GUILayout.Height(24)))
                    {
                        var list = checkedParams;
                        Defer(() => RemoveParams(list));
                    }
            }
        }

        (string text, GUIStyle style, string tip) ParamStatus(GWParam p)
        {
            var a = analysis;
            if (!p.synced) return (T("stLocal"), EditorStyles.miniLabel, T("stLocalTip"));
            if (a.InMenu(p.name)) return (T("stInMenu"), okMini, string.Join("\n", a.menuUse[p.name]));
            var notes = a.UnsyncNotes(p.name);
            var tip = string.Join("\n", notes.Select(n => (n.caution ? "! " : "• ") + n.text));
            if (notes.Any(n => n.caution)) return (T("stCaution"), warnMini, tip);
            if (scan != null && !scan.animatorUse.ContainsKey(p.name) && !scan.componentUse.ContainsKey(p.name) && !scan.driverWrites.ContainsKey(p.name))
                return (T("stUnused"), warnMini, tip);
            return (T("stNoMenu"), warnMini, tip);
        }

        void RemoveParams(List<GWParam> list)
        {
            var used = list.Where(p => analysis.InMenu(p.name) || (scan != null && scan.animatorUse.ContainsKey(p.name))).Select(p => p.name).ToList();
            var msg = T("removeConfirm", list.Count, string.Join("\n", list.Take(15).Select(p => "• " + p.name)) + (list.Count > 15 ? "\n…" : ""));
            if (used.Count > 0) msg += "\n\n" + T("removeStillUsed", string.Join(", ", used.Take(8)));
            if (!EditorUtility.DisplayDialog(T("title"), msg, T("remove"), T("cancel"))) return;
            int n = GWMenu.RemoveParams(paramsAsset, list.Select(p => p.name).ToList(), T("undoRemoveParam"));
            paramChecked.Clear();
            Notify(T("removed", n));
        }

        // ================================================================== backups tab

        void DrawBackupsTab()
        {
            var en = EditorGUILayout.ToggleLeft(T("backupEnabled"), GWBackup.Enabled);
            if (en != GWBackup.Enabled) GWBackup.Enabled = en;
            EditorGUILayout.HelpBox(T("backupInfo", GWBackup.Root), MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(T("refresh"), GUILayout.Width(120))) Defer(() => backups = null);
                if (GUILayout.Button(T("openFolder"), GUILayout.Width(160)))
                {
                    Directory.CreateDirectory(GWBackup.Root);
                    EditorUtility.RevealInFinder(GWBackup.Root);
                }
            }
            if (backups == null && Event.current.type == EventType.Layout) backups = GWBackup.List();
            if (backups == null) return;
            if (backups.Count == 0) GUILayout.Label(T("noBackups"), wrapMini);

            backupScroll = EditorGUILayout.BeginScrollView(backupScroll);
            foreach (var set in backups)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(FormatStamp(set.label), EditorStyles.boldLabel);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button(T("restore"), GUILayout.Width(110)))
                        {
                            var s = set;
                            Defer(() =>
                            {
                                if (!EditorUtility.DisplayDialog(T("title"), T("restoreConfirm", FormatStamp(s.label), string.Join("\n", s.files.Select(f => "• " + f))), T("restore"), T("cancel"))) return;
                                GWBackup.Restore(s);
                                backups = null;
                                Notify(T("restored"));
                            });
                        }
                        if (GUILayout.Button(T("show"), GUILayout.Width(80))) EditorUtility.RevealInFinder(set.dir);
                    }
                    foreach (var f in set.files) GUILayout.Label(f, EditorStyles.miniLabel);
                }
            }
            EditorGUILayout.EndScrollView();
        }

        static string FormatStamp(string stamp) =>
            DateTime.TryParseExact(stamp, "yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? d.ToString("yyyy-MM-dd  HH:mm:ss", CultureInfo.InvariantCulture)
                : stamp;

        // ================================================================== helpers

        static Color SelColor => EditorGUIUtility.isProSkin ? new Color(0.17f, 0.36f, 0.53f, 1f) : new Color(0.24f, 0.49f, 0.91f, 0.45f);

        static string DisplayName(GWControl c)
        {
            var name = GWMenu.PlainName(c.buildName ?? c.name);
            return string.IsNullOrWhiteSpace(name) ? T("unnamed") : name;
        }

        static string TypeName(int valueType)
        {
            switch ((GWValueType)valueType)
            {
                case GWValueType.Int: return "Int";
                case GWValueType.Float: return "Float";
                case GWValueType.Bool: return "Bool";
                default: return "?";
            }
        }

        static string TypeShort(GWControl c)
        {
            int i = Array.IndexOf(TypeValues, c.type);
            if (i < 0) return "?";
            return c.IsSubMenu ? T(TypeKeys[i]) + " ›" : T(TypeKeys[i]);
        }

        /// <summary>Shown in this window only, for entries without an icon of their own.</summary>
        static Texture FallbackIcon(GWControl c) => GWPlaceholderIcons.Get(c.type);

        string IssueTooltip(GWControl c)
        {
            var issues = analysis.Issues(c);
            if (c.movedTo != null && issues.Count == 0) return c.movedTo.Length > 0 ? T("pvMoved", c.movedTo) : T("pvRemoved");
            if (c.preview && c.source != null && issues.Count == 0) return T("pvTitle", c.source.tool);
            return issues.Count == 0 ? TypeShort(c) : string.Join("\n", issues.Select(i => i.text));
        }

        static string[] AxisNames(int type)
        {
            switch ((GWControlType)type)
            {
                case GWControlType.TwoAxisPuppet: return new[] { T("axisH"), T("axisV") };
                case GWControlType.FourAxisPuppet: return new[] { T("dirUp"), T("dirRight"), T("dirDown"), T("dirLeft") };
                case GWControlType.RadialPuppet: return new[] { T("axisRot") };
                default: return new string[0];
            }
        }

        static string[] LabelNames(int type)
        {
            switch ((GWControlType)type)
            {
                case GWControlType.TwoAxisPuppet:
                case GWControlType.FourAxisPuppet:
                    return new[] { T("dirUp"), T("dirRight"), T("dirDown"), T("dirLeft") };
                default: return new string[0];
            }
        }
    }
}
