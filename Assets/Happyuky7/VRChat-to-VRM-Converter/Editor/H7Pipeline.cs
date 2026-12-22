// Happyuky7 VRM Converter - the whole conversion:
// copy -> build (MA/VRCFury/NDMF) -> toggles -> MToon -> T-pose -> VRChat->VRM converter (Esperecyan)
// -> re-import -> expressions / eyes / physics -> UniVRM export (VRM 0.x) -> migration (VRM 1.0).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Esperecyan.Unity.VRMConverterForVRChat.VRChatToVRM;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRM;
using Object = UnityEngine.Object;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal static class H7Pipeline
    {
        public const string WorkRoot = "Assets/Happyuky7/VRChat-to-VRM-Converter/Work";

        public static bool IsValidAvatar(GameObject go)
        {
            if (go == null) return false;
            var animator = go.GetComponent<Animator>();
            return go.GetComponent<VRCAvatarDescriptor>() != null && animator != null && animator.avatar != null && animator.isHuman;
        }

        // ------------------------------------------------------------------ analyze (for the window)
        public static H7Analysis Analyze(GameObject source, H7VrmProfile profile, bool reseedToggles)
        {
            var report = new H7Report();
            GameObject copy = null;
            try
            {
                EditorUtility.DisplayProgressBar("Happyuky7 VRM", H7Lang.T("analyze"), 0.3f);
                copy = H7Baker.BuildCopy(source, profile, report);
                var analysis = H7Analyzer.Analyze(copy);
                // MA Menu Item + Object Toggle are read from the original avatar (they no longer exist after the build)
                analysis.detectedToggles = H7Analyzer.MergeToggles(H7Analyzer.ScanModularAvatarToggles(source), analysis.detectedToggles);
                analysis.gimmicks = H7Gimmicks.Find(copy);
                foreach (var t in analysis.detectedToggles)
                {
                    t.gimmick = H7Gimmicks.IsGimmickToggleName(t.name) ||
                                t.paths.Count > 0 && t.paths.All(path => IsGimmickPath(copy, path, analysis.gimmicks));
                    if (t.gimmick) t.enabled = false;
                }
                if (!profile.togglesSeeded || reseedToggles)
                {
                    // Re-detecting replaces the list, keeping the user's name/visibility/enabled for the same meshes.
                    var previous = profile.toggles;
                    profile.toggles = analysis.detectedToggles.Select(t =>
                    {
                        var old = previous.FirstOrDefault(x => x.paths.OrderBy(p => p).SequenceEqual(t.paths.OrderBy(p => p)));
                        if (old == null) return t;
                        if (t.gimmick && !old.gimmick) old.enabled = false; // flagged for the first time
                        old.gimmick = t.gimmick;
                        return old;
                    }).ToList();
                    profile.togglesSeeded = true;
                    EditorUtility.SetDirty(profile);
                    AssetDatabase.SaveAssets();
                }
                return analysis;
            }
            finally
            {
                if (copy != null) Object.DestroyImmediate(copy);
                EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>A toggle path is a gimmick when every mesh under it is one.</summary>
        private static bool IsGimmickPath(GameObject copy, string path, List<string> gimmicks)
        {
            var t = copy.transform.Find(path);
            if (t == null) return false;
            var renderers = t.GetComponentsInChildren<Renderer>(true).Where(r => r is SkinnedMeshRenderer || r is MeshRenderer).ToList();
            return renderers.Count > 0 && renderers.All(r => gimmicks.Contains(H7Util.RelativePath(copy.transform, r.transform)));
        }

        // ------------------------------------------------------------------ export
        public static H7Report Export(GameObject source, H7VrmProfile p)
        {
            if (!IsValidAvatar(source)) throw new InvalidOperationException(H7Lang.T("invalid_avatar"));
            if (!p.exportVrm0 && !p.exportVrm1) throw new InvalidOperationException("Choose VRM 0.x and/or VRM 1.0.");

            var report = new H7Report();
            var stem = H7Util.SafeFileName(p.fileName).Replace(' ', '_');
            var work = WorkRoot + "/" + stem;
            AssetDatabase.DeleteAsset(work);
            H7Util.EnsureFolder(work);
            var materialFolder = work + "/Materials";
            var support = work + "/VRM";
            H7Util.EnsureFolder(materialFolder);
            H7Util.EnsureFolder(support);
            var outFolder = p.OutputFolderFull;
            Directory.CreateDirectory(outFolder);

            GameObject baked = null, imported = null;
            var loadedResources = new List<Object>();
            try
            {
                Progress(0.05f, "Build");
                baked = H7Baker.BuildCopy(source, p, report, copy => H7Toggles.RemoveShapeChangers(copy, p, report));
                var analysis = H7Analyzer.Analyze(baked);

                Progress(0.2f, "Toggles");
                var members = H7Toggles.Activate(baked, p, report);
                H7Gimmicks.Remove(baked, p, members.Keys, report);
                RemoveUnsupported(baked, report);
                ApplyBustSize(baked, p, report);
                ApplyAccessoryOffsets(baked, p, report);

                Progress(0.3f, "MToon");
                var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var converted = H7MaterialConverter.ConvertAll(baked, p, materialFolder, report, usedNames);
                var toggleMaterials = H7Toggles.ApplyMaterials(members, materialFolder, usedNames);
                report.Info($"{converted} material(s) converted to MToon, {toggleMaterials.Count} toggle(s).");
                SaveStaticMeshes(baked, work);

                var meta = CreateMeta(p);
                if (p.thumbnail) meta.Thumbnail = H7Thumbnail.Render(baked, work + "/Thumbnail.png");

                try { VRMBoneNormalizer.EnforceTPose(baked); }
                catch (Exception e) { report.Warn("T-pose could not be enforced: " + e.Message); }

                // expressions decided on the built avatar (names survive the conversion)
                var expressions = H7Face.Resolve(analysis, p);
                var used = new HashSet<string>(expressions.Select(e => e.name));
                if (p.perfectSync && analysis.arkitCount >= 20)
                {
                    var ps = H7Face.PerfectSync(analysis);
                    expressions.AddRange(ps);
                    foreach (var e in ps) used.Add(e.name);
                    report.Info($"Perfect Sync: {ps.Count}/52 ARKit expressions.");
                }
                if (p.faceClipsAsExpressions)
                {
                    var faces = H7Face.FaceClipExpressions(analysis, used);
                    expressions.AddRange(faces);
                    if (faces.Count > 0) report.Info($"{faces.Count} menu face animation(s) exported as Face_* expressions.");
                }

                Progress(0.45f, "VRChat → VRM");
                // "(Baked)" tells the converter in this project that NDMF already ran (skips its own mesh merge).
                baked.name = stem + " (Baked)";
                // The intermediate VRM stays outside Assets: UniVRM's asset importer builds its prefab later
                // (EditorApplication.delayCall), so it is loaded in memory instead.
                var tempFolder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Temp", "Happyuky7VRM");
                Directory.CreateDirectory(tempFolder);
                var rawPath = Path.Combine(tempFolder, stem + "_raw.vrm");
                // The converter saves the meta it receives into its temporary folder and deletes it afterwards: give it a copy.
                RunConverter(baked, Object.Instantiate(meta), ToConverterExpressions(expressions), rawPath);
                Object.DestroyImmediate(baked);
                baked = null;

                Progress(0.65f, "Import");
                imported = LoadVrm(rawPath, loadedResources);
                imported.name = stem;
                imported.SetActive(true);
                imported.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                try { File.Delete(rawPath); } catch (IOException) { }

                Progress(0.75f, "Expressions / eyes / physics");
                H7PostProcess.CleanNodeNames(imported);
                ApplyFixedShapes(imported, p, report);
                ApplyBustSize(imported, p, report);
                var clipCount = H7PostProcess.WriteExpressions(imported, expressions, toggleMaterials, support, report);
                var hasLookShapes = expressions.Any(e => e.name.StartsWith("Look", StringComparison.Ordinal) && e.values.Count > 0);
                var eyes = H7PostProcess.FixLookAt(imported, hasLookShapes, report);
                H7PostProcess.FixPhysics(imported, p, report);
                report.Info($"{clipCount} VRM expressions · eyes: {eyes}.");

                var vrmMeta = imported.GetComponent<VRMMeta>();
                if (vrmMeta != null)
                {
                    var metaCopy = Object.Instantiate(meta);
                    metaCopy.name = "Meta";
                    AssetDatabase.CreateAsset(metaCopy, support + "/Meta.asset");
                    vrmMeta.Meta = metaCopy;
                }

                Progress(0.85f, "Export");
                var bytes = ExportVrm0(imported);
                var vrm1Possible = p.exportVrm1 && H7Vrm10.Available;
                if (p.exportVrm0 || !vrm1Possible)
                {
                    if (!p.exportVrm0) report.Warn("VRM 1.0 package not installed: the VRM 0.x file was exported instead.");
                    var path0 = Path.Combine(outFolder, stem + ".vrm");
                    File.WriteAllBytes(path0, bytes);
                    report.outputs.Add("VRM 0.x: " + path0);
                }
                if (p.exportVrm1)
                {
                    Progress(0.9f, "VRM 1.0");
                    H7Vrm10.TryWrite(bytes, Path.Combine(outFolder, stem + "_VRM1.vrm"), report);
                }

                // second file without bust physics (some apps / streams look better without it)
                var bustSprings = imported.GetComponentsInChildren<VRMSpringBone>(true)
                    .Where(sb => sb.m_comment != null && sb.m_comment.StartsWith("Bust", StringComparison.Ordinal)).ToList();
                if (p.exportNoBustVariant && bustSprings.Count > 0)
                {
                    Progress(0.95f, "No bust physics");
                    foreach (var sb in bustSprings) Object.DestroyImmediate(sb);
                    var noBust = ExportVrm0(imported);
                    if (p.exportVrm0 || !vrm1Possible)
                    {
                        var pathNb = Path.Combine(outFolder, stem + "_NoBustPhysics.vrm");
                        File.WriteAllBytes(pathNb, noBust);
                        report.outputs.Add("VRM 0.x (no bust physics): " + pathNb);
                    }
                    if (p.exportVrm1) H7Vrm10.TryWrite(noBust, Path.Combine(outFolder, stem + "_NoBustPhysics_VRM1.vrm"), report);
                }
                AssetDatabase.SaveAssets();
                return report;
            }
            finally
            {
                if (baked != null) Object.DestroyImmediate(baked);
                if (imported != null) Object.DestroyImmediate(imported);
                foreach (var r in loadedResources) if (r != null) Object.DestroyImmediate(r);
                EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>Loads a .vrm file into the scene (not into the AssetDatabase) and takes over its meshes/materials/textures.</summary>
        private static GameObject LoadVrm(string path, List<Object> resources)
        {
            using (var data = new UniGLTF.GlbFileParser(path).Parse())
            using (var context = new VRMImporterContext(new VRMData(data)))
            {
                var instance = UniGLTF.ImporterContextExtensions.Load(context);
                instance.ShowMeshes();
                instance.EnableUpdateWhenOffscreen();
                instance.TransferOwnership((key, obj) => resources.Add(obj));
                var go = instance.gameObject;
                Object.DestroyImmediate(instance);
                return go;
            }
        }

        /// <summary>Body shape keys chosen by the user (bust size, body type...) are baked into the mesh on export.</summary>
        private static void ApplyFixedShapes(GameObject avatar, H7VrmProfile p, H7Report report)
        {
            var applied = 0;
            foreach (var f in p.fixedShapes.Where(f => !string.IsNullOrEmpty(f.shape)))
            {
                foreach (var smr in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.sharedMesh == null || !string.IsNullOrEmpty(f.renderer) && smr.name != f.renderer) continue;
                    var index = smr.sharedMesh.GetBlendShapeIndex(f.shape);
                    if (index < 0) continue;
                    smr.SetBlendShapeWeight(index, Mathf.Clamp(f.weight, 0f, 100f));
                    applied++;
                }
            }
            if (applied > 0) report.Info($"{applied} fixed blendshape(s) baked into the meshes.");
        }

        private static void ApplyBustSize(GameObject avatar, H7VrmProfile p, H7Report report)
        {
            if (!p.setBustSize) return;
            var changed = 0;
            foreach (var renderer in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.sharedMesh == null) continue;
                for (var i = 0; i < renderer.sharedMesh.blendShapeCount; i++)
                {
                    var name = renderer.sharedMesh.GetBlendShapeName(i);
                    if (!IsBustShape(name)) continue;
                    // Some outfits use an inverse Small shape while others use a direct Big shape.
                    var inverse = System.Text.RegularExpressions.Regex.IsMatch(name,
                        @"small|smaller|flat|reduce|縮|小さ", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    renderer.SetBlendShapeWeight(i, inverse ? 100f - p.bustSize : p.bustSize);
                    changed++;
                }
            }
            if (changed == 0) report.Warn("Bust size: no matching blendshapes were found; the size was left unchanged.");
            else report.Info($"Bust size {p.bustSize:0.#}% applied to {changed} blendshape(s).");
        }

        internal static bool IsBustShape(string name) => !string.IsNullOrEmpty(name) &&
            System.Text.RegularExpressions.Regex.IsMatch(name,
                @"breast|bust|oppai|boob|mune|胸|おっぱい|乳", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private static void ApplyAccessoryOffsets(GameObject avatar, H7VrmProfile p, H7Report report)
        {
            foreach (var correction in p.accessoryOffsets)
            {
                if (string.IsNullOrEmpty(correction.path)) continue;
                var target = avatar.transform.Find(correction.path);
                if (target == null)
                {
                    report.Warn("Accessory offset path not found: " + correction.path);
                    continue;
                }
                target.localPosition += correction.localOffset;
                report.Info($"Accessory {correction.path} offset by {correction.localOffset}.");
            }
        }

        private static void Progress(float value, string step) =>
            EditorUtility.DisplayProgressBar("Happyuky7 VRM", H7Lang.T("working") + " " + step, value);

        // ------------------------------------------------------------------ steps
        private static void RemoveUnsupported(GameObject avatar, H7Report report)
        {
            var removed = 0;
            foreach (var ps in avatar.GetComponentsInChildren<ParticleSystem>(true)) { Object.DestroyImmediate(ps); removed++; }
            foreach (var c in avatar.GetComponentsInChildren<Component>(true))
            {
                if (c is ParticleSystemRenderer || c is TrailRenderer || c is LineRenderer || c is Light || c is Camera ||
                    c is AudioSource || c is Cloth)
                {
                    Object.DestroyImmediate(c);
                    removed++;
                }
            }
            foreach (var r in avatar.GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterials.All(m => m == null)) { Object.DestroyImmediate(r); removed++; }
            }
            if (removed > 0) report.Info($"Removed {removed} VRChat-only component(s) (particles, lights, audio...).");
        }

        /// <summary>The converter only saves skinned meshes; meshes of plain MeshRenderers must be assets too.</summary>
        private static void SaveStaticMeshes(GameObject avatar, string work)
        {
            var folder = work + "/Meshes";
            foreach (var filter in avatar.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || AssetDatabase.Contains(filter.sharedMesh)) continue;
                H7Util.EnsureFolder(folder);
                var mesh = filter.sharedMesh;
                AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + H7Util.SafeFileName(filter.name) + ".asset"));
            }
        }

        private static VRMMetaObject CreateMeta(H7VrmProfile p)
        {
            var meta = ScriptableObject.CreateInstance<VRMMetaObject>();
            meta.Title = string.IsNullOrWhiteSpace(p.title) ? p.fileName : p.title;
            meta.Version = p.version;
            meta.Author = string.IsNullOrWhiteSpace(p.author) ? "Unknown" : p.author;
            meta.ContactInformation = "";
            meta.Reference = "Converted with Happyuky7 VRM Converter";
            meta.AllowedUser = p.allowedUser;
            meta.ViolentUssage = p.violent;
            meta.SexualUssage = p.sexual;
            meta.CommercialUssage = p.commercial;
            meta.LicenseType = p.license;
            return meta;
        }

        private static IDictionary<ExpressionPreset, VRChatExpressionBinding> ToConverterExpressions(IEnumerable<H7Expression> expressions)
        {
            var map = new Dictionary<string, ExpressionPreset>
            {
                ["A"] = ExpressionPreset.Aa, ["I"] = ExpressionPreset.Ih, ["U"] = ExpressionPreset.Ou,
                ["E"] = ExpressionPreset.Ee, ["O"] = ExpressionPreset.Oh, ["Blink"] = ExpressionPreset.Blink,
                ["Blink_L"] = ExpressionPreset.BlinkLeft, ["Blink_R"] = ExpressionPreset.BlinkRight,
            };
            var result = new Dictionary<ExpressionPreset, VRChatExpressionBinding>();
            foreach (var e in expressions)
            {
                if (!map.TryGetValue(e.name, out var preset) || e.values.Count == 0) continue;
                result[preset] = new VRChatExpressionBinding { ShapeKeyNames = e.values.Select(v => v.shape).Distinct().ToArray() };
            }
            return result;
        }

        private static void RunConverter(GameObject avatar, VRMMetaObject meta,
            IDictionary<ExpressionPreset, VRChatExpressionBinding> expressions, string outputPath)
        {
            AssetDatabase.DeleteAsset("Assets/VRMConverterTemporary");
            var type = typeof(ExpressionPreset).Assembly.GetType("Esperecyan.Unity.VRMConverterForVRChat.VRChatToVRM.VRChatToVRMConverter", true);
            var convert = type.GetMethod("Convert", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (convert == null) throw new MissingMethodException("VRChatToVRMConverter.Convert");
            try
            {
                // keepUnusedShapeKeys = true: face tracking / custom blendshapes are kept
                convert.Invoke(null, new object[] { "Happyuky7 VRM Converter", outputPath, avatar, meta, expressions, true });
            }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            }
        }

        private static byte[] ExportVrm0(GameObject root)
        {
            var settings = ScriptableObject.CreateInstance<VRMExportSettings>();
            try
            {
                settings.PoseFreeze = true;
                settings.ForceTPose = false; // already in T-pose before the conversion
                settings.FreezeMeshUseCurrentBlendShapeWeight = true;
                settings.ReduceBlendshape = false;
                settings.ReduceBlendshapeClip = false;
                return VRMEditorExporter.Export(root, null, settings);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }
    }
}
