// Happyuky7 VRM Converter - editor window (Tools > Happyuky7 > VRM Converter)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRM;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal sealed class H7VrmConverterWindow : EditorWindow
    {
        public const string Version = "1.0.0";
        public const string Author = "Happyuky7";
        public const string GitHub = "https://github.com/Happyuky7/VRChat-to-VRM-Converter";
        public const string Website = "https://happyuky7.com";
        public const string ConverterUrl = "https://github.com/esperecyan/VRMConverterForVRChat";

        [SerializeField] private GameObject source;
        private H7VrmProfile profile;
        private H7Analysis analysis;
        private string lastReport;
        private Vector2 scroll;
        private int tab;
        private bool advanced;
        private bool showGimmicks;

        [MenuItem("Tools/Happyuky7/VRChat to VRM Converter")]
        private static void Open()
        {
            var w = GetWindow<H7VrmConverterWindow>(false, "VRChat to VRM");
            w.minSize = new Vector2(560, 600);
            if (w.source == null && Selection.activeGameObject != null)
            {
                var root = Selection.activeGameObject.GetComponentInParent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>(true);
                if (root != null) w.SetSource(root.gameObject);
            }
            w.Show();
        }

        [MenuItem("GameObject/Happyuky7/Convert VRChat Avatar to VRM", false, 30)]
        private static void OpenFromHierarchy()
        {
            Open();
            var w = GetWindow<H7VrmConverterWindow>();
            var root = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponentInParent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>(true) : null;
            if (root != null) w.SetSource(root.gameObject);
        }

        private void OnEnable()
        {
            if (source != null && H7Pipeline.IsValidAvatar(source)) profile = H7VrmProfile.LoadOrCreate(source);
        }

        private void SetSource(GameObject go)
        {
            source = go;
            analysis = null;
            lastReport = null;
            profile = H7Pipeline.IsValidAvatar(go) ? H7VrmProfile.LoadOrCreate(go) : null;
        }

        // ------------------------------------------------------------------ GUI
        private void OnGUI()
        {
            DrawTopBar();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.HelpBox(H7Lang.T("intro"), MessageType.None);

            EditorGUI.BeginChangeCheck();
            var picked = (GameObject)EditorGUILayout.ObjectField(H7Lang.T("source"), source, typeof(GameObject), true);
            if (EditorGUI.EndChangeCheck()) SetSource(picked);
            if (source == null)
            {
                EditorGUILayout.HelpBox(H7Lang.T("source_hint"), MessageType.Info);
                EditorGUILayout.EndScrollView();
                return;
            }
            if (!H7Pipeline.IsValidAvatar(source) || profile == null)
            {
                EditorGUILayout.HelpBox(H7Lang.T("invalid_avatar"), MessageType.Error);
                EditorGUILayout.EndScrollView();
                return;
            }

            EditorGUILayout.Space(4);
            tab = GUILayout.Toolbar(tab, new[] { H7Lang.T("tab_avatar"), H7Lang.T("tab_toggles"), H7Lang.T("tab_face"), H7Lang.T("tab_look"), H7Lang.T("tab_export") });
            EditorGUILayout.Space(6);

            EditorGUI.BeginChangeCheck();
            switch (tab)
            {
                case 0: DrawAvatar(); break;
                case 1: DrawToggles(); break;
                case 2: DrawFace(); break;
                case 3: DrawLook(); break;
                default: DrawExport(); break;
            }
            if (EditorGUI.EndChangeCheck() && profile != null) EditorUtility.SetDirty(profile);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField(H7Lang.F("save_profile", H7VrmProfile.PathFor(source)), EditorStyles.centeredGreyMiniLabel);
            EditorGUILayout.EndScrollView();
        }

        private void DrawTopBar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Happyuky7  |  VRChat to VRM Converter", EditorStyles.boldLabel);
                GUILayout.Label("v" + Version, EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("happyuky7.com", EditorStyles.toolbarButton)) Application.OpenURL(Website);
                if (GUILayout.Button("GitHub / Docs", EditorStyles.toolbarButton)) Application.OpenURL(GitHub);
                var lang = EditorGUILayout.Popup(H7Lang.Language, H7Lang.Names, EditorStyles.toolbarPopup, GUILayout.Width(90));
                if (lang != H7Lang.Language) H7Lang.Language = lang;
            }
            EditorGUILayout.LabelField("VRChat avatar to VRM 0.x / 1.0  •  Modular Avatar, VRCFury, NDMF  •  by Happyuky7", EditorStyles.centeredGreyMiniLabel);
        }

        // ------------------------------------------------------------------ 1. avatar
        private void DrawAvatar()
        {
            EditorGUILayout.HelpBox(H7Lang.T("analyze_help"), MessageType.Info);
            if (GUILayout.Button(H7Lang.T("analyze"), GUILayout.Height(32))) RunAnalyze(false);
            if (analysis == null)
            {
                EditorGUILayout.HelpBox(H7Lang.T("not_analyzed"), MessageType.Warning);
                return;
            }

            var a = analysis;
            var face = H7Face.Resolve(a, profile);
            string Has(string n) => face.FirstOrDefault(e => e.name == n)?.values.Count > 0 ? H7Lang.T("yes") : H7Lang.T("missing");
            var visemes = string.Join(" ", new[] { "A", "I", "U", "E", "O" }.Select(n => n + ":" + Has(n)));
            var hasLook = face.Any(e => e.name.StartsWith("Look") && e.values.Count > 0);

            EditorGUILayout.LabelField(H7Lang.T("summary"), EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(H7Lang.F("sum_meshes", a.meshes.Count, a.meshes.Count(m => m.visible), a.AllShapes.Count()));
                EditorGUILayout.LabelField(H7Lang.F("sum_face", a.faceRenderer ?? H7Lang.T("missing")));
                Line(H7Lang.F("sum_visemes", visemes), face.Take(5).All(e => e.values.Count > 0));
                Line(H7Lang.F("sum_blink", Has("Blink"), Has("Blink_L"), Has("Blink_R")), face.First(e => e.name == "Blink").values.Count > 0);
                Line(H7Lang.F("sum_eyes", a.eyeBones ? H7Lang.T("eyes_bones") : hasLook ? H7Lang.T("eyes_shapes") : H7Lang.T("eyes_none")), a.eyeBones || hasLook);
                EditorGUILayout.LabelField(H7Lang.F("sum_arkit", a.arkitCount));
                EditorGUILayout.LabelField(H7Lang.F("sum_toggles", a.detectedToggles.Count, a.faceClips.Count));
                EditorGUILayout.LabelField(H7Lang.F("sum_phys", a.physBones, a.bustPhysBones, a.tailPhysBones));
            }
        }

        private static void Line(string text, bool ok)
        {
            var c = GUI.color;
            if (!ok) GUI.color = new Color(1f, 0.6f, 0.5f);
            EditorGUILayout.LabelField((ok ? "✔ " : "✖ ") + text);
            GUI.color = c;
        }

        private void RunAnalyze(bool reseed)
        {
            try
            {
                analysis = H7Pipeline.Analyze(source, profile, reseed);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog(H7Lang.T("title"), H7Lang.F("failed", e.Message), H7Lang.T("ok"));
            }
            GUIUtility.ExitGUI();
        }

        // ------------------------------------------------------------------ 2. toggles
        private void DrawToggles()
        {
            EditorGUILayout.HelpBox(H7Lang.T("toggles_help"), MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(H7Lang.T("redetect")) &&
                    EditorUtility.DisplayDialog(H7Lang.T("title"), H7Lang.T("redetect_confirm"), H7Lang.T("ok"), H7Lang.T("cancel")))
                    RunAnalyze(true);
                if (GUILayout.Button(H7Lang.T("add_toggle")))
                    profile.toggles.Add(new H7Toggle { name = "Toggle" + (profile.toggles.Count + 1), foldout = true });
                using (new EditorGUI.DisabledScope(analysis == null))
                    if (GUILayout.Button(H7Lang.T("one_per_mesh"))) AddOnePerMesh();
            }
            profile.removeShapeChangersOnToggles = EditorGUILayout.ToggleLeft(
                new GUIContent(H7Lang.T("remove_shape_changers"), H7Lang.T("remove_shape_changers_tip")), profile.removeShapeChangersOnToggles);
            profile.removeGimmicks = EditorGUILayout.ToggleLeft(H7Lang.T("remove_gimmicks"), profile.removeGimmicks);
            if (analysis != null && analysis.gimmicks.Count > 0)
            {
                showGimmicks = EditorGUILayout.Foldout(showGimmicks, H7Lang.F("gimmicks_found", analysis.gimmicks.Count), true);
                if (showGimmicks)
                    foreach (var g in analysis.gimmicks) EditorGUILayout.LabelField("   " + g, EditorStyles.miniLabel);
            }
            EditorGUILayout.Space(4);

            if (profile.toggles.Count == 0) EditorGUILayout.HelpBox(H7Lang.T("no_toggles"), MessageType.None);
            H7Toggle remove = null;
            foreach (var t in profile.toggles)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        t.enabled = EditorGUILayout.Toggle(t.enabled, GUILayout.Width(18));
                        using (new EditorGUI.DisabledScope(!t.enabled))
                        {
                            t.name = H7Util.Key(EditorGUILayout.TextField(t.name));
                            t.defaultVisible = EditorGUILayout.ToggleLeft(H7Lang.T("default_visible"), t.defaultVisible, GUILayout.Width(140));
                        }
                        if (GUILayout.Button("✕", GUILayout.Width(24))) remove = t;
                    }
                    EditorGUILayout.LabelField("Outfit_" + H7Util.Key(t.name), EditorStyles.miniLabel);
                    if (t.gimmick) EditorGUILayout.LabelField(H7Lang.T("gimmick_tag"), EditorStyles.miniBoldLabel);
                    t.foldout = EditorGUILayout.Foldout(t.foldout, H7Lang.F("meshes", t.paths.Count), true);
                    if (!t.foldout) continue;
                    string removePath = null;
                    foreach (var path in t.paths)
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            EditorGUILayout.LabelField(path, EditorStyles.miniLabel);
                            if (GUILayout.Button("−", GUILayout.Width(22))) removePath = path;
                        }
                    }
                    if (removePath != null) t.paths.Remove(removePath);
                    if (GUILayout.Button(H7Lang.T("add_mesh"), GUILayout.Width(140))) ShowMeshMenu(t);
                }
            }
            if (remove != null) profile.toggles.Remove(remove);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField(H7Lang.T("remove_objects"), EditorStyles.boldLabel);
            EditorGUILayout.LabelField(H7Lang.T("remove_objects_help"), EditorStyles.wordWrappedMiniLabel);
            string removeObject = null;
            foreach (var path in profile.removePaths)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(path, EditorStyles.miniLabel);
                    if (GUILayout.Button("−", GUILayout.Width(22))) removeObject = path;
                }
            }
            if (removeObject != null) profile.removePaths.Remove(removeObject);
            if (GUILayout.Button(H7Lang.T("add_remove_object"), GUILayout.Width(220)))
            {
                var menu = new GenericMenu();
                foreach (var path in MeshPaths().Distinct().OrderBy(x => x))
                {
                    var p = path;
                    menu.AddItem(new GUIContent(p.Replace('/', '∕')), profile.removePaths.Contains(p), () =>
                    {
                        if (profile.removePaths.Contains(p)) profile.removePaths.Remove(p);
                        else profile.removePaths.Add(p);
                        EditorUtility.SetDirty(profile);
                    });
                }
                menu.ShowAsContext();
            }
        }

        private IEnumerable<string> MeshPaths()
        {
            if (analysis != null) return analysis.meshes.Select(m => m.path);
            return source.GetComponentsInChildren<Renderer>(true)
                .Where(r => r is SkinnedMeshRenderer || r is MeshRenderer)
                .Select(r => H7Util.RelativePath(source.transform, r.transform));
        }

        private void ShowMeshMenu(H7Toggle toggle)
        {
            var menu = new GenericMenu();
            foreach (var path in MeshPaths().Distinct().OrderBy(p => p))
            {
                var p = path;
                menu.AddItem(new GUIContent(p.Replace('/', '∕')), toggle.paths.Contains(p), () =>
                {
                    if (toggle.paths.Contains(p)) toggle.paths.Remove(p);
                    else toggle.paths.Add(p);
                    EditorUtility.SetDirty(profile);
                });
            }
            menu.ShowAsContext();
        }

        private void AddOnePerMesh()
        {
            foreach (var m in analysis.meshes.Where(m => m.visible && m.path != analysis.faceRendererPath))
            {
                if (profile.toggles.Any(t => t.paths.Contains(m.path))) continue;
                profile.toggles.Add(new H7Toggle { name = H7Util.Key(m.name), paths = new List<string> { m.path }, defaultVisible = true });
            }
        }

        // ------------------------------------------------------------------ 3. face
        private void DrawFace()
        {
            EditorGUILayout.HelpBox(H7Lang.T("face_help"), MessageType.Info);
            if (analysis == null)
            {
                EditorGUILayout.HelpBox(H7Lang.T("not_analyzed"), MessageType.Warning);
                if (GUILayout.Button(H7Lang.T("analyze"))) RunAnalyze(false);
                return;
            }
            var resolved = H7Face.Resolve(analysis, profile);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                foreach (var e in resolved.Where(e => !H7VrmProfile.EmotionPresets.Contains(e.name)))
                {
                    var shapes = e.values.Count > 0 ? string.Join(", ", e.values.Select(v => v.shape).Distinct()) : H7Lang.T("missing");
                    Line(e.name + "  →  " + shapes + (e.source != null ? "   [" + e.source + "]" : ""), e.values.Count > 0);
                }
            }

            EditorGUILayout.Space(6);
            var clipNames = analysis.faceClips.Select(c => c.name).ToList();
            var options = new List<string> { H7Lang.T("auto"), H7Lang.T("none_opt") };
            options.AddRange(clipNames.Select(n => n.Replace('/', '∕')));
            foreach (var preset in H7VrmProfile.EmotionPresets)
            {
                var current = profile.GetEmotion(preset);
                var index = current == "" ? 0 : current == "-" ? 1 : Mathf.Max(0, clipNames.IndexOf(current) + 2);
                using (new EditorGUILayout.HorizontalScope())
                {
                    var next = EditorGUILayout.Popup(preset, index, options.ToArray());
                    if (next != index) profile.SetEmotion(preset, next == 0 ? "" : next == 1 ? "-" : clipNames[next - 2]);
                }
                var r = resolved.FirstOrDefault(e => e.name == preset);
                EditorGUILayout.LabelField("   " + H7Lang.F("preview_face", r != null && r.source != null ? r.source : H7Lang.T("missing")), EditorStyles.miniLabel);
            }

            EditorGUILayout.Space(6);
            profile.perfectSync = EditorGUILayout.ToggleLeft(H7Lang.T("perfect_sync") + $"  ({analysis.arkitCount}/52)", profile.perfectSync);
            profile.faceClipsAsExpressions = EditorGUILayout.ToggleLeft(H7Lang.T("face_clips") + $"  ({analysis.faceClips.Count})", profile.faceClipsAsExpressions);
        }

        // ------------------------------------------------------------------ 4. shaders & physics
        private void DrawFixedShapes()
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField(H7Lang.T("fixed_shapes"), EditorStyles.boldLabel);
            EditorGUILayout.LabelField(H7Lang.T("fixed_shapes_help"), EditorStyles.wordWrappedMiniLabel);
            H7FixedShape remove = null;
            foreach (var f in profile.fixedShapes)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(f.renderer + " / " + f.shape, GUILayout.MinWidth(160));
                    f.weight = EditorGUILayout.Slider(f.weight, 0f, 100f);
                    if (GUILayout.Button("✕", GUILayout.Width(24))) remove = f;
                }
            }
            if (remove != null) profile.fixedShapes.Remove(remove);
            using (new EditorGUI.DisabledScope(analysis == null))
            {
                if (GUILayout.Button(H7Lang.T("add_fixed_shape"), GUILayout.Width(220)))
                {
                    var menu = new GenericMenu();
                    foreach (var pair in analysis.shapesByRenderer.OrderBy(x => x.Key))
                    {
                        // face shapes (visemes, ARKit, vrc.*) are expressions, not body shape
                        foreach (var shape in pair.Value.Where(x => !x.StartsWith("vrc.", StringComparison.OrdinalIgnoreCase) && !H7Face.IsArkit(x)))
                        {
                            var renderer = pair.Key;
                            var name = shape;
                            menu.AddItem(new GUIContent(renderer.Replace('/', '∕') + "/" + name.Replace('/', '∕')), false, () =>
                            {
                                profile.fixedShapes.Add(new H7FixedShape { renderer = renderer, shape = name, weight = 50f });
                                EditorUtility.SetDirty(profile);
                            });
                        }
                    }
                    menu.ShowAsContext();
                }
            }
            if (analysis == null) EditorGUILayout.LabelField(H7Lang.T("not_analyzed"), EditorStyles.miniLabel);
        }

        private void DrawBustSize()
        {
            EditorGUILayout.LabelField(H7Lang.T("bust_size_enabled"), EditorStyles.boldLabel);
            profile.bustSize = EditorGUILayout.Slider(H7Lang.T("bust_size"), profile.bustSize, 0f, 100f);
            profile.setBustSize = EditorGUILayout.ToggleLeft(H7Lang.T("bust_size_apply"), profile.setBustSize);
            var variants = (analysis != null ? analysis.shapesByRenderer.SelectMany(x => x.Value) :
                source.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null)
                    .SelectMany(r => Enumerable.Range(0, r.sharedMesh.blendShapeCount).Select(r.sharedMesh.GetBlendShapeName)))
                .Where(H7Pipeline.IsBustShape).Distinct().OrderBy(x => x).ToArray();
            EditorGUILayout.HelpBox(variants.Length > 0
                ? H7Lang.F("bust_shapes_found", string.Join(", ", variants))
                : H7Lang.T("bust_shapes_missing"), variants.Length > 0 ? MessageType.Info : MessageType.Warning);
        }

        private void ApplyRecommended()
        {
            profile.transparency = H7Transparency.Auto;
            profile.removeGimmicks = true;
            profile.fixPhysics = true;
            profile.faceClipsAsExpressions = false;
            profile.keepOutlines = false;
            profile.shading = H7ShadingStyle.Soft;
            profile.bakeLilToonColors = true;
            if (profile.tail == H7TailMode.Off) profile.tail = H7TailMode.Stable;
            foreach (var t in profile.toggles.Where(t => t.gimmick)) t.enabled = false;
            EditorUtility.SetDirty(profile);
        }

        private void DrawLook()
        {
            if (GUILayout.Button(new GUIContent(H7Lang.T("recommended"), H7Lang.T("recommended_tip")), GUILayout.Width(220))) ApplyRecommended();
            EditorGUILayout.LabelField(H7Lang.T("shaders"), EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(H7Lang.T("shaders_help"), MessageType.Info);
            profile.shading = (H7ShadingStyle)EditorGUILayout.Popup(H7Lang.T("shading"), (int)profile.shading,
                new[] { H7Lang.T("shading_soft"), H7Lang.T("shading_faithful") });
            profile.keepOutlines = EditorGUILayout.ToggleLeft(H7Lang.T("keep_outline"), profile.keepOutlines);
            profile.bakeLilToonColors = EditorGUILayout.ToggleLeft(H7Lang.T("bake_lil"), profile.bakeLilToonColors);
            profile.transparency = (H7Transparency)EditorGUILayout.Popup(H7Lang.T("transparency"), (int)profile.transparency,
                new[] { H7Lang.T("transp_keep"), H7Lang.T("transp_cutout"), H7Lang.T("transp_auto") });
            DrawBustSize();
            DrawFixedShapes();
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField(H7Lang.T("accessory_offset"), EditorStyles.boldLabel);
            H7AccessoryOffset removeOffset = null;
            foreach (var correction in profile.accessoryOffsets)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    correction.path = EditorGUILayout.TextField(correction.path);
                    correction.localOffset = EditorGUILayout.Vector3Field("", correction.localOffset);
                    if (GUILayout.Button("✕", GUILayout.Width(24))) removeOffset = correction;
                }
            }
            if (removeOffset != null) profile.accessoryOffsets.Remove(removeOffset);
            if (GUILayout.Button(H7Lang.T("add_accessory_offset"), GUILayout.Width(260)))
                profile.accessoryOffsets.Add(new H7AccessoryOffset());

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField(H7Lang.T("physics"), EditorStyles.boldLabel);
            profile.fixPhysics = EditorGUILayout.ToggleLeft(H7Lang.T("fix_physics"), profile.fixPhysics);
            profile.bust = (H7BustMode)EditorGUILayout.Popup(H7Lang.T("bust"), (int)profile.bust,
                new[] { H7Lang.T("bust_natural"), H7Lang.T("bust_soft"), H7Lang.T("bust_firm"), H7Lang.T("off") });
            using (new EditorGUI.DisabledScope(profile.bust == H7BustMode.Off))
                profile.bustMotion = EditorGUILayout.Slider(H7Lang.T("bust_motion"), profile.bustMotion, 0f, 100f);
            profile.glutes = (H7GluteMode)EditorGUILayout.Popup(H7Lang.T("glute_physics"), (int)profile.glutes,
                new[] { H7Lang.T("off"), H7Lang.T("bust_soft"), H7Lang.T("bust_firm") });
            if (analysis != null && analysis.bustPhysBones == 0) EditorGUILayout.LabelField(" ", H7Lang.T("not_detected"), EditorStyles.miniLabel);
            using (new EditorGUI.DisabledScope(profile.bust == H7BustMode.Off))
                profile.exportNoBustVariant = EditorGUILayout.ToggleLeft(H7Lang.T("no_bust_variant"), profile.exportNoBustVariant);
            profile.tail = (H7TailMode)EditorGUILayout.Popup(H7Lang.T("tail"), (int)profile.tail,
                new[] { H7Lang.T("tail_converted"), H7Lang.T("tail_stable"), H7Lang.T("off") });
            if (analysis != null && analysis.tailPhysBones == 0) EditorGUILayout.LabelField(" ", H7Lang.T("not_detected"), EditorStyles.miniLabel);
        }

        // ------------------------------------------------------------------ 5. export
        private void DrawExport()
        {
            DrawBustSize();
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField(H7Lang.T("meta"), EditorStyles.boldLabel);
            profile.fileName = EditorGUILayout.TextField(H7Lang.T("file_name"), profile.fileName);
            profile.title = EditorGUILayout.TextField(H7Lang.T("vrm_title"), profile.title);
            var author = EditorGUILayout.TextField(H7Lang.T("author"), profile.author);
            if (author != profile.author)
            {
                profile.author = author;
                EditorPrefs.SetString(H7VrmProfile.AuthorPref, author);
            }
            profile.version = EditorGUILayout.TextField(H7Lang.T("version"), profile.version);
            EditorGUILayout.HelpBox(H7Lang.T("license_help"), MessageType.None);
            profile.allowedUser = (AllowedUser)EditorGUILayout.EnumPopup(H7Lang.T("allowed_user"), profile.allowedUser);
            profile.violent = (UssageLicense)EditorGUILayout.EnumPopup(H7Lang.T("violent"), profile.violent);
            profile.sexual = (UssageLicense)EditorGUILayout.EnumPopup(H7Lang.T("sexual"), profile.sexual);
            profile.commercial = (UssageLicense)EditorGUILayout.EnumPopup(H7Lang.T("commercial"), profile.commercial);
            profile.license = (LicenseType)EditorGUILayout.EnumPopup(H7Lang.T("license"), profile.license);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField(H7Lang.T("formats"), EditorStyles.boldLabel);
            profile.exportVrm0 = EditorGUILayout.ToggleLeft(H7Lang.T("vrm0"), profile.exportVrm0);
            profile.exportVrm1 = EditorGUILayout.ToggleLeft(H7Lang.T("vrm1"), profile.exportVrm1);
            if (profile.exportVrm1)
            {
                if (H7Vrm10.Available) EditorGUILayout.LabelField(" ", H7Lang.T("vrm1_ok"), EditorStyles.miniLabel);
                else
                {
                    EditorGUILayout.HelpBox(H7Lang.T("vrm1_missing"), MessageType.Warning);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(string.Format(H7Lang.T("vrm1_install"), H7Vrm10.Version), GUILayout.Width(260))) H7Vrm10.Install();
                        if (GUILayout.Button(H7Lang.T("open_github"), GUILayout.Width(150))) Application.OpenURL(H7Vrm10.ReleaseUrl);
                    }
                    EditorGUILayout.SelectableLabel(H7Vrm10.PackageUrl, EditorStyles.miniLabel, GUILayout.Height(16));
                }
            }

            EditorGUILayout.Space(8);
            advanced = EditorGUILayout.Foldout(advanced, H7Lang.T("advanced"), true);
            if (advanced)
            {
                EditorGUI.indentLevel++;
                profile.bakeMode = (H7BakeMode)EditorGUILayout.Popup(H7Lang.T("bake_mode"), (int)profile.bakeMode,
                    new[] { H7Lang.T("bake_vrc"), H7Lang.T("bake_ndmf"), H7Lang.T("bake_none") });
                profile.skipAvatarOptimizer = EditorGUILayout.ToggleLeft(H7Lang.T("skip_aao"), profile.skipAvatarOptimizer);
                profile.thumbnail = EditorGUILayout.ToggleLeft(H7Lang.T("thumbnail"), profile.thumbnail);
                using (new EditorGUILayout.HorizontalScope())
                {
                    profile.outputFolder = EditorGUILayout.TextField(H7Lang.T("output"), profile.outputFolder);
                    if (GUILayout.Button(H7Lang.T("browse"), GUILayout.Width(28)))
                    {
                        var picked = EditorUtility.OpenFolderPanel(H7Lang.T("output"), profile.OutputFolderFull, "");
                        if (!string.IsNullOrEmpty(picked)) profile.outputFolder = picked;
                    }
                }
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(10);
            using (new EditorGUI.DisabledScope(!profile.exportVrm0 && !profile.exportVrm1 || string.IsNullOrWhiteSpace(profile.fileName)))
            {
                var c = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.55f, 0.85f, 0.6f);
                if (GUILayout.Button(H7Lang.T("export"), GUILayout.Height(40))) RunExport();
                GUI.backgroundColor = c;
            }
            if (GUILayout.Button(H7Lang.T("open_output")))
            {
                Directory.CreateDirectory(profile.OutputFolderFull);
                EditorUtility.RevealInFinder(profile.OutputFolderFull + Path.DirectorySeparatorChar);
            }

            if (!string.IsNullOrEmpty(lastReport))
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField(H7Lang.T("last_report"), EditorStyles.boldLabel);
                EditorGUILayout.TextArea(lastReport, EditorStyles.wordWrappedLabel);
            }
        }

        private void RunExport()
        {
            AssetDatabase.SaveAssets();
            try
            {
                var report = H7Pipeline.Export(source, profile);
                lastReport = report.ToString();
                EditorUtility.DisplayDialog(H7Lang.T("title"), H7Lang.T("done") + "\n\n" + string.Join("\n", report.outputs), H7Lang.T("ok"));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                lastReport = "✖ " + e.Message;
                EditorUtility.DisplayDialog(H7Lang.T("title"), H7Lang.F("failed", e.Message), H7Lang.T("ok"));
            }
            GUIUtility.ExitGUI();
        }
    }
}
