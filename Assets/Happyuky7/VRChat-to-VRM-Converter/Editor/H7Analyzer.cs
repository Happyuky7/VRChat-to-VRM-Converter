// Happyuky7 VRM Converter - reads a processed avatar copy: meshes, menu toggles, face data and physics.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal sealed class H7MeshInfo
    {
        public string path;
        public string name;
        public bool visible;
        public int blendShapes;
    }

    internal struct H7ShapeValue
    {
        public string renderer; // renderer GameObject name
        public string shape;
        public float weight;    // 0..100
        public bool anyMesh;    // also bind the same shape name on every other mesh (teeth, tongue...)
    }

    internal sealed class H7FaceClip
    {
        public string name;
        public List<H7ShapeValue> values = new List<H7ShapeValue>();
    }

    internal sealed class H7Analysis
    {
        public string avatarName;
        public List<H7MeshInfo> meshes = new List<H7MeshInfo>();
        public string faceRenderer;          // GameObject name
        public string faceRendererPath;
        public readonly Dictionary<string, List<string>> shapesByRenderer = new Dictionary<string, List<string>>();
        public string[] descriptorVisemes = new string[5]; // A I U E O (VRChat aa ih ou E oh)
        public string descriptorBlink;
        public bool eyeBones;
        public List<H7Toggle> detectedToggles = new List<H7Toggle>();
        public List<H7FaceClip> faceClips = new List<H7FaceClip>();
        public int physBones, bustPhysBones, tailPhysBones;
        public int arkitCount;
        public List<string> gimmicks = new List<string>(); // VRChat-only effect meshes (removed on export)

        public IEnumerable<string> AllShapes => shapesByRenderer.Values.SelectMany(s => s).Distinct();
    }

    internal static class H7Analyzer
    {
        internal static readonly Regex BustPattern = new Regex(
            @"breast|bust|oppai|boob|mune|胸|おっぱい|乳", RegexOptions.IgnoreCase);
        internal static readonly Regex TailPattern = new Regex(@"tail|shippo|しっぽ|尻尾|尾", RegexOptions.IgnoreCase);
        internal static readonly Regex NotTailPattern = new Regex(@"pony|hair|髪|twin|side", RegexOptions.IgnoreCase);
        private static readonly Regex ToggleNoise = new Regex(
            @"\b(toggle|object toggle|ma responsive|responsive|on|off|show|hide)\b|[_\s-](on|off)$",
            RegexOptions.IgnoreCase);

        public static H7Analysis Analyze(GameObject avatar)
        {
            var a = new H7Analysis { avatarName = avatar.name };
            var root = avatar.transform;
            var descriptor = avatar.GetComponent<VRCAvatarDescriptor>();
            var animator = avatar.GetComponent<Animator>();

            foreach (var r in avatar.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                var smr = r as SkinnedMeshRenderer;
                var mesh = smr != null ? smr.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null) continue;
                a.meshes.Add(new H7MeshInfo
                {
                    path = H7Util.RelativePath(root, r.transform),
                    name = r.name,
                    visible = r.enabled && r.gameObject.activeInHierarchy,
                    blendShapes = smr != null ? mesh.blendShapeCount : 0,
                });
                if (smr != null && mesh.blendShapeCount > 0 && !a.shapesByRenderer.ContainsKey(r.name))
                    a.shapesByRenderer[r.name] = Enumerable.Range(0, mesh.blendShapeCount).Select(mesh.GetBlendShapeName).ToList();
            }

            // ---- face mesh, visemes, blink
            var face = descriptor != null ? descriptor.VisemeSkinnedMesh : null;
            if (face == null || face.sharedMesh == null)
            {
                face = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Where(s => s.sharedMesh != null)
                    .OrderByDescending(s => HasShape(s, "vrc.v_aa") ? 1 : 0)
                    .ThenByDescending(s => s.sharedMesh.blendShapeCount)
                    .FirstOrDefault();
            }
            if (face != null)
            {
                a.faceRenderer = face.name;
                a.faceRendererPath = H7Util.RelativePath(root, face.transform);
            }

            if (descriptor != null && descriptor.lipSync == VRC.SDKBase.VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShape &&
                descriptor.VisemeBlendShapes != null && descriptor.VisemeBlendShapes.Length >= 15 && face != null)
            {
                var indices = new[] { 10, 12, 14, 11, 13 }; // aa ih ou E oh
                for (var i = 0; i < 5; i++)
                {
                    var name = descriptor.VisemeBlendShapes[indices[i]];
                    if (!string.IsNullOrEmpty(name) && HasShape(face, name)) a.descriptorVisemes[i] = name;
                }
            }

            if (descriptor != null && descriptor.enableEyeLook)
            {
                var eyes = descriptor.customEyeLookSettings;
                if (eyes.eyelidType == VRCAvatarDescriptor.EyelidType.Blendshapes && eyes.eyelidsSkinnedMesh != null &&
                    eyes.eyelidsSkinnedMesh.sharedMesh != null && eyes.eyelidsBlendshapes != null &&
                    eyes.eyelidsBlendshapes.Length > 0)
                {
                    var index = eyes.eyelidsBlendshapes[0];
                    var mesh = eyes.eyelidsSkinnedMesh.sharedMesh;
                    if (index >= 0 && index < mesh.blendShapeCount) a.descriptorBlink = mesh.GetBlendShapeName(index);
                }
            }

            a.eyeBones = animator != null && animator.isHuman &&
                         animator.GetBoneTransform(HumanBodyBones.LeftEye) != null &&
                         animator.GetBoneTransform(HumanBodyBones.RightEye) != null;

            var shapes = a.AllShapes.ToArray();
            a.arkitCount = H7Face.ArkitNames.Count(n => H7Face.FindShape(shapes, H7Face.ArkitCandidates(n)) != null);

            // ---- FX controller: toggles and face animations
            var fx = descriptor != null
                ? descriptor.baseAnimationLayers.FirstOrDefault(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX).animatorController as AnimatorController
                : null;
            if (fx != null)
            {
                ScanToggles(fx, avatar, a);
                ScanFaceClips(fx, a);
            }

            // ---- PhysBones (type looked up by name: no hard dependency on the SDK assembly layout)
            foreach (var c in avatar.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c.GetType().Name != "VRCPhysBone") continue;
                a.physBones++;
                var rootField = c.GetType().GetField("rootTransform");
                var pbRoot = rootField?.GetValue(c) as Transform ?? c.transform;
                if (IsBust(pbRoot)) a.bustPhysBones++;
                else if (IsTail(pbRoot)) a.tailPhysBones++;
            }
            return a;
        }

        internal static bool IsBust(Transform t)
        {
            for (var x = t; x != null; x = x.parent)
            {
                if (BustPattern.IsMatch(x.name)) return true;
                if (x.parent != null && IsHumanoidName(x.name)) break;
            }
            return false;
        }

        internal static bool IsBustName(Transform t) => t != null && BustPattern.IsMatch(t.name);

        internal static bool IsTail(Transform t) =>
            t != null && TailPattern.IsMatch(t.name) && !NotTailPattern.IsMatch(t.name);

        private static bool IsHumanoidName(string name) =>
            Regex.IsMatch(name, @"^(hips|spine|chest|upperchest|upper_chest|neck|head)$", RegexOptions.IgnoreCase);

        private static bool HasShape(SkinnedMeshRenderer r, string name) =>
            r != null && r.sharedMesh != null && r.sharedMesh.GetBlendShapeIndex(name) >= 0;

        // ------------------------------------------------------------------ Modular Avatar toggles
        private static readonly Regex JunkToggle = new Regex(
            @"islocal|afk|collider|contact|mirror|debug|gesture|sps|pcs|penetr|orifice|camera|light|particle|nade|dummy|proxy",
            RegexOptions.IgnoreCase);

        /// <summary>
        /// Reads MA Menu Item + MA Object Toggle on the unprocessed avatar. Since MA 1.10 these become one combined
        /// "reactive" blend tree in the FX layer, which cannot be split back into toggles reliably.
        /// The controlling menu item is the closest one on the Object Toggle's GameObject or its parents (MA's own rule).
        /// </summary>
        public static List<H7Toggle> ScanModularAvatarToggles(GameObject source)
        {
            var root = source.transform;
            var buckets = new Dictionary<Component, (List<string> visible, List<string> hidden)>();
            var order = new List<Component>();
            foreach (var c in source.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c.GetType().Name != "ModularAvatarObjectToggle") continue;
                var menuItem = FindMenuItem(c.transform, root);
                if (menuItem == null || !IsToggleControl(menuItem)) continue;
                var isDefault = menuItem.GetType().GetField("isDefault")?.GetValue(menuItem) is bool d && d;
                if (!(c.GetType().GetProperty("Objects")?.GetValue(c) is System.Collections.IEnumerable objects)) continue;

                foreach (var item in objects)
                {
                    var reference = item.GetType().GetField("Object")?.GetValue(item);
                    var active = item.GetType().GetField("Active")?.GetValue(item) is bool a && a;
                    var target = reference?.GetType().GetMethod("Get", new[] { typeof(Component) })?.Invoke(reference, new object[] { c }) as GameObject;
                    if (target == null) continue;
                    if (target.activeSelf == active) continue; // the menu item does not change this object
                    if (!target.GetComponentsInChildren<Renderer>(true).Any(r => r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
                    var visibleByDefault = isDefault ? active : target.activeSelf;
                    if (!buckets.TryGetValue(menuItem, out var b))
                    {
                        b = (new List<string>(), new List<string>());
                        buckets[menuItem] = b;
                        order.Add(menuItem);
                    }
                    var path = H7Util.RelativePath(root, target.transform);
                    var list = visibleByDefault ? b.visible : b.hidden;
                    if (!list.Contains(path)) list.Add(path);
                }
            }

            var result = new List<H7Toggle>();
            foreach (var menuItem in order)
            {
                var (visible, hidden) = buckets[menuItem];
                var name = H7Util.Key(menuItem.gameObject.name);
                if (JunkToggle.IsMatch(name)) continue;
                if (visible.Count > 0)
                    result.Add(new H7Toggle { name = name, paths = visible, defaultVisible = true });
                if (hidden.Count > 0)
                    result.Add(new H7Toggle { name = visible.Count > 0 ? name + "Alt" : name, paths = hidden, defaultVisible = false });
            }
            return result;
        }

        private static Component FindMenuItem(Transform t, Transform root)
        {
            for (var x = t; x != null && x != root; x = x.parent)
            {
                var item = x.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "ModularAvatarMenuItem");
                if (item != null) return item;
            }
            return null;
        }

        private static bool IsToggleControl(Component menuItem)
        {
            var control = menuItem.GetType().GetField("Control")?.GetValue(menuItem);
            var type = control?.GetType().GetField("type")?.GetValue(control)?.ToString();
            return type == null || type == "Toggle" || type == "Button";
        }

        /// <summary>MA toggles first; FX toggles only when they are not junk and not already covered.</summary>
        public static List<H7Toggle> MergeToggles(List<H7Toggle> fromMa, List<H7Toggle> fromFx)
        {
            var result = new List<H7Toggle>(fromMa);
            var covered = new HashSet<string>(fromMa.SelectMany(t => t.paths));
            var fx = fromFx.Where(t => !JunkToggle.IsMatch(t.name)).ToList();
            foreach (var t in fx)
            {
                if (t.paths.All(covered.Contains)) continue;
                // "reset" / "base fit" clips touch the meshes of several other toggles at once
                var overlaps = fx.Concat(fromMa).Count(o => o != t && o.paths.Count < t.paths.Count && o.paths.Any(t.paths.Contains));
                if (overlaps >= 2) continue;
                var name = t.name;
                for (var i = 2; result.Any(x => x.name == name); i++) name = t.name + i;
                t.name = name;
                result.Add(t);
            }
            return result;
        }

        // ------------------------------------------------------------------ FX toggles
        private static void ScanToggles(AnimatorController fx, GameObject avatar, H7Analysis a)
        {
            var root = avatar.transform;
            var found = new List<H7Toggle>();
            foreach (var layer in fx.layers)
            {
                var clips = new List<AnimationClip>();
                CollectClips(layer.stateMachine, clips);
                var perClip = new List<(AnimationClip clip, Dictionary<string, bool> values)>();
                foreach (var clip in clips.Distinct())
                {
                    var values = new Dictionary<string, bool>();
                    foreach (var b in AnimationUtility.GetCurveBindings(clip))
                    {
                        var isActive = b.type == typeof(GameObject) && b.propertyName == "m_IsActive";
                        var isEnabled = typeof(Renderer).IsAssignableFrom(b.type) && b.propertyName == "m_Enabled";
                        if (!isActive && !isEnabled) continue;
                        var curve = AnimationUtility.GetEditorCurve(clip, b);
                        if (curve == null || curve.length == 0) continue;
                        values[b.path] = curve.keys[0].value > 0.5f;
                    }
                    if (values.Count > 0) perClip.Add((clip, values));
                }
                if (perClip.Count == 0) continue;

                var sameSet = perClip.All(p => p.values.Keys.OrderBy(k => k).SequenceEqual(perClip[0].values.Keys.OrderBy(k => k)));
                if (sameSet)
                {
                    AddToggle(found, layer.name, perClip[0].values.Keys, root, a);
                }
                else
                {
                    foreach (var (clip, values) in perClip)
                        AddToggle(found, clip.name, values.Where(v => v.Value).Select(v => v.Key), root, a);
                }
            }

            // duplicates (ON / OFF layers of the same object, MA + VRCFury duplicates...)
            foreach (var t in found)
            {
                if (a.detectedToggles.Any(x => x.paths.OrderBy(p => p).SequenceEqual(t.paths.OrderBy(p => p)))) continue;
                var name = t.name;
                for (var i = 2; a.detectedToggles.Any(x => x.name == name); i++) name = t.name + i;
                t.name = name;
                a.detectedToggles.Add(t);
            }
        }

        private static void AddToggle(List<H7Toggle> list, string rawName, IEnumerable<string> paths, Transform root, H7Analysis a)
        {
            var valid = new List<string>();
            foreach (var path in paths.Distinct())
            {
                var t = string.IsNullOrEmpty(path) ? null : root.Find(path);
                if (t == null) continue;
                var renderers = t.GetComponentsInChildren<Renderer>(true)
                    .Where(r => r is SkinnedMeshRenderer || r is MeshRenderer).ToArray();
                if (renderers.Length == 0) continue;
                // toggles that would hide the face/body are "hide avatar" gimmicks, not clothes
                if (renderers.Any(r => H7Util.RelativePath(root, r.transform) == a.faceRendererPath)) continue;
                valid.Add(path);
            }
            if (valid.Count == 0) return;

            var name = ToggleNoise.Replace(rawName, " ").Replace("_", " ").Trim();
            if (string.IsNullOrWhiteSpace(name)) name = root.Find(valid[0])?.name ?? rawName;
            var visible = valid.Any(p =>
            {
                var t = root.Find(p);
                return t != null && t.gameObject.activeInHierarchy &&
                       t.GetComponentsInChildren<Renderer>(false).Any(r => r.enabled);
            });
            list.Add(new H7Toggle { name = H7Util.Key(name), paths = valid, defaultVisible = visible, enabled = true });
        }

        internal static void CollectClips(AnimatorStateMachine sm, List<AnimationClip> clips)
        {
            if (sm == null) return;
            foreach (var s in sm.states) CollectClips(s.state.motion, clips);
            foreach (var child in sm.stateMachines) CollectClips(child.stateMachine, clips);
        }

        private static void CollectClips(Motion motion, List<AnimationClip> clips)
        {
            if (motion is AnimationClip clip) clips.Add(clip);
            else if (motion is BlendTree tree)
                foreach (var c in tree.children) CollectClips(c.motion, clips);
        }

        // ------------------------------------------------------------------ face clips
        private static void ScanFaceClips(AnimatorController fx, H7Analysis a)
        {
            var seen = new HashSet<string>();
            foreach (var clip in fx.animationClips.Distinct())
            {
                if (clip == null || !seen.Add(clip.name)) continue;
                var fc = new H7FaceClip { name = clip.name };
                var touchesObjects = false;
                foreach (var b in AnimationUtility.GetCurveBindings(clip))
                {
                    if (b.propertyName == "m_IsActive" || b.propertyName == "m_Enabled") touchesObjects = true;
                    if (b.type != typeof(SkinnedMeshRenderer) || !b.propertyName.StartsWith("blendShape.", StringComparison.Ordinal)) continue;
                    var curve = AnimationUtility.GetEditorCurve(clip, b);
                    if (curve == null || curve.length == 0) continue;
                    var weight = curve.Evaluate(0f);
                    if (weight <= 1f) continue;
                    var rendererName = b.path.Split('/').Last();
                    fc.values.Add(new H7ShapeValue
                    {
                        renderer = rendererName,
                        shape = b.propertyName.Substring("blendShape.".Length),
                        weight = Mathf.Clamp(weight, 0f, 100f),
                    });
                }
                // a face animation changes the face mesh and does not toggle clothes
                if (touchesObjects || fc.values.Count == 0) continue;
                if (!fc.values.Any(v => v.renderer == a.faceRenderer)) continue;
                a.faceClips.Add(fc);
            }
        }
    }
}
