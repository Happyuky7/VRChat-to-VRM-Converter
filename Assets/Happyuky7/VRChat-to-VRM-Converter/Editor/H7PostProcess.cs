// Happyuky7 VRM Converter - fixes applied to the VRM after the VRChat -> VRM conversion:
// expressions (mouth, blink, emotions, eyes, Perfect Sync, Face_*, Outfit_*), eye movement and physics.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using VRM;
using Object = UnityEngine.Object;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal static class H7PostProcess
    {
        public static void CleanNodeNames(GameObject avatar)
        {
            foreach (var t in avatar.GetComponentsInChildren<Transform>(true))
            {
                var clean = H7Util.CleanName(t.name);
                if (clean != t.name) t.name = clean;
            }
        }

        // ------------------------------------------------------------------ expressions
        public static int WriteExpressions(GameObject avatar, IEnumerable<H7Expression> expressions,
            Dictionary<H7Toggle, List<H7ToggleMaterial>> toggles, string folder, H7Report report)
        {
            var proxy = avatar.GetComponent<VRMBlendShapeProxy>();
            if (proxy == null) proxy = avatar.AddComponent<VRMBlendShapeProxy>();
            H7Util.EnsureFolder(folder);

            var blendShapeAvatar = ScriptableObject.CreateInstance<BlendShapeAvatar>();
            blendShapeAvatar.name = "BlendShape";
            var renderers = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(r => r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0).ToArray();

            var byName = new Dictionary<string, BlendShapeClip>();
            BlendShapeClip Clip(string name, BlendShapePreset preset)
            {
                var key = preset == BlendShapePreset.Unknown ? name : preset.ToString();
                if (byName.TryGetValue(key, out var existing)) return existing;
                var clip = ScriptableObject.CreateInstance<BlendShapeClip>();
                clip.name = "BlendShape." + key;
                clip.BlendShapeName = key;
                clip.Preset = preset;
                clip.Values = Array.Empty<BlendShapeBinding>();
                clip.MaterialValues = Array.Empty<MaterialValueBinding>();
                byName[key] = clip;
                blendShapeAvatar.Clips.Add(clip);
                return clip;
            }

            // VRM 0.x presets always exist (empty if the avatar has nothing for them)
            foreach (BlendShapePreset preset in Enum.GetValues(typeof(BlendShapePreset)))
                if (preset != BlendShapePreset.Unknown) Clip(preset.ToString(), preset);

            var missing = new List<string>();
            foreach (var e in expressions)
            {
                var clip = Clip(e.name, e.preset);
                clip.Values = Bind(avatar, renderers, e.values);
                clip.IsBinary = e.isBinary;
                if (clip.Values.Length == 0 && e.preset != BlendShapePreset.Unknown) missing.Add(e.name);
            }

            foreach (var pair in toggles)
            {
                var clip = Clip("Outfit_" + H7Util.Key(pair.Key.name), BlendShapePreset.Unknown);
                clip.IsBinary = true;
                clip.MaterialValues = pair.Value.Select(t =>
                {
                    var c = t.color;
                    var baseValue = new Vector4(c.r, c.g, c.b, t.initiallyVisible ? t.visibleAlpha : 0f);
                    var target = new Vector4(c.r, c.g, c.b, pair.Key.defaultVisible ? 0f : t.visibleAlpha);
                    return new MaterialValueBinding { MaterialName = t.materialName, ValueName = "_Color", BaseValue = baseValue, TargetValue = target };
                }).ToArray();
            }

            // Clips are saved first and the BlendShapeAvatar last: if the list is saved while it still points to
            // in-memory clips, an AssetDatabase refresh in between turns those references into null.
            var clips = blendShapeAvatar.Clips.Where(c => c != null).ToList();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var clip in clips)
                    AssetDatabase.CreateAsset(clip, folder + "/" + H7Util.SafeFileName(clip.name) + "_" + clips.IndexOf(clip) + ".asset");
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            blendShapeAvatar.Clips = clips;
            AssetDatabase.CreateAsset(blendShapeAvatar, folder + "/BlendShape.asset");
            EditorUtility.SetDirty(blendShapeAvatar);
            proxy.BlendShapeAvatar = blendShapeAvatar;
            EditorUtility.SetDirty(proxy);

            foreach (var name in missing.Where(n => n != "Neutral" && !n.StartsWith("Look", StringComparison.Ordinal)))
                report.Warn($"Expression '{name}' has no blendshape on this avatar.");
            return blendShapeAvatar.Clips.Count;
        }

        private static BlendShapeBinding[] Bind(GameObject avatar, SkinnedMeshRenderer[] renderers, IEnumerable<H7ShapeValue> values)
        {
            var result = new Dictionary<(string, int), BlendShapeBinding>();
            foreach (var v in values)
            {
                var targets = renderers.Where(r => H7Util.CleanName(r.name) == v.renderer && r.sharedMesh.GetBlendShapeIndex(v.shape) >= 0).ToList();
                if (v.anyMesh || targets.Count == 0)
                    targets.AddRange(renderers.Where(r => !targets.Contains(r) && r.sharedMesh.GetBlendShapeIndex(v.shape) >= 0));
                foreach (var r in targets)
                {
                    var path = H7Util.RelativePath(avatar.transform, r.transform);
                    var index = r.sharedMesh.GetBlendShapeIndex(v.shape);
                    var key = (path, index);
                    if (result.TryGetValue(key, out var existing) && existing.Weight >= v.weight) continue;
                    result[key] = new BlendShapeBinding { RelativePath = path, Index = index, Weight = v.weight };
                }
            }
            return result.Values.ToArray();
        }

        // ------------------------------------------------------------------ eyes
        public static string FixLookAt(GameObject avatar, bool hasLookShapes, H7Report report)
        {
            var bones = avatar.GetComponent<VRMLookAtBoneApplyer>();
            if (bones != null && bones.LeftEye.Transform != null && bones.RightEye.Transform != null)
            {
                foreach (var mapper in new[] { bones.HorizontalOuter, bones.HorizontalInner, bones.VerticalDown, bones.VerticalUp })
                {
                    mapper.CurveXRangeDegree = 90f;
                    if (mapper.CurveYRangeDegree < 1f) mapper.CurveYRangeDegree = 10f; // descriptor had no eye limits
                    mapper.CurveYRangeDegree = Mathf.Min(mapper.CurveYRangeDegree, 25f);
                }
                EditorUtility.SetDirty(bones);
                return "bones";
            }
            if (hasLookShapes)
            {
                if (bones != null) Object.DestroyImmediate(bones);
                if (avatar.GetComponent<VRMLookAtHead>() == null) avatar.AddComponent<VRMLookAtHead>();
                if (avatar.GetComponent<VRMLookAtBlendShapeApplyer>() == null) avatar.AddComponent<VRMLookAtBlendShapeApplyer>();
                return "blendshapes";
            }
            report.Warn("No eye bones and no look blendshapes: the eyes will not follow the camera/tracking.");
            return "none";
        }

        // ------------------------------------------------------------------ physics
        private static readonly Regex SkirtPattern = new Regex(@"skirt|スカート|dress|frill", RegexOptions.IgnoreCase);
        private static readonly Regex GlutePattern = new Regex(@"glute|butt|buttock|hip_jiggle|尻|お尻|おしり|臀", RegexOptions.IgnoreCase);

        public static string FixPhysics(GameObject avatar, H7VrmProfile p, H7Report report)
        {
            var animator = avatar.GetComponent<Animator>();
            var springs = avatar.GetComponentsInChildren<VRMSpringBone>(true).ToList();
            var secondary = springs.FirstOrDefault()?.gameObject;
            if (secondary == null)
            {
                var t = avatar.transform.Find("secondary");
                secondary = t != null ? t.gameObject : new GameObject("secondary");
                secondary.transform.SetParent(avatar.transform, false);
            }
            var colliderGroups = avatar.GetComponentsInChildren<VRMSpringBoneColliderGroup>(true);

            int fixedCount = 0, removedRoots = 0;
            foreach (var spring in springs)
            {
                var roots = spring.RootBones.Where(b => b != null).ToList();
                var bustSpring = BustHelper.IsMatch(spring.m_comment ?? "");
                var gluteSpring = GlutePattern.IsMatch(spring.m_comment ?? "") && !H7Analyzer.TailPattern.IsMatch(spring.m_comment ?? "");
                var keep = bustSpring ? new List<Transform>() : roots.Where(b => !H7Analyzer.IsBust(b) && !IsUnderBustHelper(b) &&
                    !gluteSpring && !IsGluteChain(b) &&
                    (p.tail == H7TailMode.Converted || !H7Analyzer.IsTail(b))).ToList();
                removedRoots += roots.Count - keep.Count;
                if (keep.Count == 0)
                {
                    Object.DestroyImmediate(spring);
                    continue;
                }
                spring.RootBones = keep;
                if (!p.fixPhysics) continue;

                // The VRChat -> VRM converter writes gravityPower = PhysBone gravity x 20: everything collapses.
                if (spring.m_gravityPower > 1f) spring.m_gravityPower /= 20f;
                spring.m_gravityPower = Mathf.Min(spring.m_gravityPower, 0.5f);
                if (keep.Any(b => SkirtPattern.IsMatch(b.name)))
                {
                    spring.m_gravityPower = Mathf.Min(spring.m_gravityPower, 0.1f);
                    spring.m_stiffnessForce = Mathf.Max(spring.m_stiffnessForce, 1f);
                    spring.m_dragForce = Mathf.Max(spring.m_dragForce, 0.4f);
                }
                fixedCount++;
            }

            // ---- bust (rebuilt from the bones, so it does not depend on what the converter kept)
            var weighted = WeightedBones(avatar);
            var bustRoots = OnePerSide(avatar, FindRoots(avatar, animator, t => H7Analyzer.IsBustName(t) && IsWeighted(t, weighted)), true);
            var bustInfo = "none";
            if (bustRoots.Count > 0 && p.bust != H7BustMode.Off && p.bustMotion > 0f)
            {
                var s = secondary.AddComponent<VRMSpringBone>();
                s.m_comment = "Bust (" + p.bust + ")";
                s.RootBones = bustRoots;
                s.m_gravityPower = 0f;
                s.m_hitRadius = 0.005f;
                // Hand colliders can reach across the chest during tracking and throw the springs through clothing.
                s.ColliderGroups = new VRMSpringBoneColliderGroup[0];
                float baseStiffness, baseDrag;
                switch (p.bust)
                {
                    case H7BustMode.Natural: baseStiffness = 1.2f; baseDrag = 0.8f; break;
                    case H7BustMode.Soft: baseStiffness = 2.0f; baseDrag = 0.93f; break;
                    default: baseStiffness = 3.0f; baseDrag = 0.98f; break;
                }
                var motion = Mathf.Clamp01(p.bustMotion / 100f);
                s.m_stiffnessForce = Mathf.Lerp(5f, baseStiffness, motion);
                s.m_dragForce = Mathf.Lerp(0.999f, baseDrag, motion);
                bustInfo = p.bust + $" {p.bustMotion:0.#}% (" + string.Join(", ", bustRoots.Select(b => b.name)) + ")";
            }
            else if (bustRoots.Count > 0) bustInfo = "off";

            var gluteRoots = OnePerSide(avatar, FindRoots(avatar, animator,
                t => GlutePattern.IsMatch(t.name) && !H7Analyzer.IsTail(t) && IsWeighted(t, weighted)), true);
            var gluteInfo = "none";
            if (gluteRoots.Count > 0 && p.glutes != H7GluteMode.Off)
            {
                var spring = secondary.AddComponent<VRMSpringBone>();
                spring.m_comment = "Glutes (" + p.glutes + ")";
                spring.RootBones = gluteRoots;
                spring.m_gravityPower = 0f;
                spring.m_hitRadius = 0.005f;
                spring.m_stiffnessForce = p.glutes == H7GluteMode.Soft ? 2.2f : 3.2f;
                spring.m_dragForce = p.glutes == H7GluteMode.Soft ? 0.9f : 0.97f;
                spring.ColliderGroups = new VRMSpringBoneColliderGroup[0];
                gluteInfo = p.glutes + " (" + string.Join(", ", gluteRoots.Select(b => b.name)) + ")";
            }
            else if (gluteRoots.Count > 0) gluteInfo = "off";

            // ---- tail
            var tailInfo = "none";
            var tailRoots = OnePerSide(avatar, FindRoots(avatar, animator, t => H7Analyzer.IsTail(t) && IsWeighted(t, weighted)), false);
            if (tailRoots.Count > 0)
            {
                tailInfo = p.tail + " (" + string.Join(", ", tailRoots.Select(b => b.name)) + ")";
                if (p.tail == H7TailMode.Stable)
                {
                    var s = secondary.AddComponent<VRMSpringBone>();
                    s.m_comment = "Tail (stable)";
                    s.RootBones = tailRoots;
                    s.m_stiffnessForce = 1.2f;
                    s.m_dragForce = 0.8f;
                    s.m_gravityPower = 0f;
                    s.m_hitRadius = 0.02f;
                    // only hips / legs: colliders on the head or arms push the tail into strange poses
                    s.ColliderGroups = colliderGroups.Where(g => IsUnder(animator, g.transform,
                        HumanBodyBones.Hips, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg)).ToArray();
                }
            }
            report.Info($"Physics: {fixedCount} spring(s) adjusted, bust {bustInfo}, glutes {gluteInfo}, tail {tailInfo}.");
            return $"bust={bustInfo} glutes={gluteInfo} tail={tailInfo}";
        }

        /// <summary>marshmallow PB and similar bust systems: helper chains that make no sense as VRM springs.</summary>
        private static readonly Regex BustHelper = new Regex(@"^mpb|marshmallow|breast|bust|oppai|胸", RegexOptions.IgnoreCase);
        private static readonly Regex HelperName = new Regex(
            @"adjust|inter|target|scale|gravity|collision|collider|inertia|helper|mpb|aim|pos$|^pb_|physbone", RegexOptions.IgnoreCase);

        private static bool IsGluteChain(Transform bone)
        {
            for (var t = bone; t != null; t = t.parent)
            {
                if (H7Analyzer.IsTail(t)) return false;
                if (GlutePattern.IsMatch(t.name)) return true;
            }
            return false;
        }

        private static bool IsUnderBustHelper(Transform t)
        {
            for (var x = t; x != null; x = x.parent)
                if (x.name.StartsWith("MPB", StringComparison.OrdinalIgnoreCase) ||
                    x.name.IndexOf("marshmallow", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>Bones that deform at least one vertex.</summary>
        private static HashSet<Transform> WeightedBones(GameObject avatar)
        {
            var set = new HashSet<Transform>();
            foreach (var smr in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh;
                if (mesh == null) continue;
                var bones = smr.bones;
                var used = new bool[bones.Length];
                var weights = mesh.GetAllBoneWeights();
                for (var i = 0; i < weights.Length; i++)
                {
                    var w = weights[i];
                    if (w.weight > 0.001f && w.boneIndex >= 0 && w.boneIndex < used.Length) used[w.boneIndex] = true;
                }
                for (var i = 0; i < bones.Length; i++) if (used[i] && bones[i] != null) set.Add(bones[i]);
            }
            return set;
        }

        private static bool IsWeighted(Transform t, HashSet<Transform> weighted) =>
            weighted.Contains(t) || t.GetComponentsInChildren<Transform>(true).Any(weighted.Contains);

        /// <summary>
        /// Drops helper bones (adjust / target / collision...) and keeps one chain per side (left / right / center):
        /// two springs on the same breast make it shake.
        /// </summary>
        private static List<Transform> OnePerSide(GameObject avatar, List<Transform> roots, bool sided)
        {
            var clean = roots.Where(t => !HelperName.IsMatch(t.name)).ToList();
            if (clean.Count == 0) clean = roots;
            clean = clean.Where(t => !clean.Any(o => o != t && t.IsChildOf(o))).ToList();
            var center = avatar.transform.position.x;
            int Side(Transform t)
            {
                if (!sided) return 0;
                var dx = t.position.x - center;
                return Mathf.Abs(dx) < 0.01f ? 0 : dx > 0 ? 1 : -1;
            }
            return clean.GroupBy(Side)
                .Select(g => g.OrderBy(H7Util.Depth).ThenByDescending(t => t.GetComponentsInChildren<Transform>(true).Length).First())
                .ToList();
        }

        private static bool IsUnder(Animator animator, Transform t, params HumanBodyBones[] bones)
        {
            if (animator == null || !animator.isHuman) return false;
            foreach (var b in bones)
            {
                var bone = animator.GetBoneTransform(b);
                if (bone == null) continue;
                // the collider group sits on that bone itself (children of the hips include the whole body)
                if (t == bone || t.parent == bone) return true;
            }
            return false;
        }

        private static bool IsUnderHand(Animator animator, Transform t)
        {
            if (animator == null || !animator.isHuman) return false;
            var l = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var r = animator.GetBoneTransform(HumanBodyBones.RightHand);
            return (l != null && (t == l || t.IsChildOf(l))) || (r != null && (t == r || t.IsChildOf(r)));
        }

        /// <summary>Top-most bones matching the rule (non-humanoid). A shared parent of L/R is split into its children.</summary>
        private static List<Transform> FindRoots(GameObject avatar, Animator animator, Func<Transform, bool> match)
        {
            var humanoid = new HashSet<Transform>();
            if (animator != null && animator.isHuman)
                for (var b = 0; b < (int)HumanBodyBones.LastBone; b++)
                {
                    var t = animator.GetBoneTransform((HumanBodyBones)b);
                    if (t != null) humanoid.Add(t);
                }
            var candidates = avatar.GetComponentsInChildren<Transform>(true)
                .Where(t => t != avatar.transform && !humanoid.Contains(t) && t.GetComponent<Renderer>() == null && match(t))
                .Where(t => !Regex.IsMatch(t.name, "collider|contact|_end$|\\.end$|end$", RegexOptions.IgnoreCase))
                .ToList();
            var set = new HashSet<Transform>(candidates);
            var roots = candidates.Where(t => t.parent == null || !set.Contains(t.parent)).ToList();
            var result = new List<Transform>();
            foreach (var root in roots)
            {
                var children = root.Cast<Transform>().Where(set.Contains).ToList();
                if (children.Count >= 2) result.AddRange(children);
                else result.Add(root);
            }
            return result;
        }
    }
}
