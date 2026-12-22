// Happyuky7 VRM Converter - VRChat-only gimmicks (NadeSystem, GogoLoco, contact spheres, shadow / stencil effects...).
// They work in VRChat thanks to special shaders and contacts; in a VRM they show up as black spheres or planes.
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal static class H7Gimmicks
    {
        /// <summary>Objects of known VRChat systems (anything under them is never part of the look).</summary>
        private static readonly Regex SystemPattern = new Regex(
            @"nadesystem|^nade|rednightworks|^rnw|gogoloco|gesturemanager|^gm_|world ?constraint|worlddrop|^pen\b|avatarpen|afk",
            RegexOptions.IgnoreCase);

        /// <summary>Toggle names that drive gimmicks instead of clothes.</summary>
        private static readonly Regex ToggleNamePattern = new Regex(
            @"activate$|^nade|gogoloco|shadow|contact|world|drop|^pen$|^afk",
            RegexOptions.IgnoreCase);

        private static readonly Regex PrimitivePattern = new Regex(
            @"^(sphere|球|cube|quad|plane|cylinder|capsule)\b", RegexOptions.IgnoreCase);

        private static readonly Regex KnownShader = new Regex(
            @"^vrm/|liltoon|lil/|poiyomi|\.poi|unitychan|toon|unlit|^standard|^legacy shaders|^mobile|^vrchat/mobile|^autodesk",
            RegexOptions.IgnoreCase);

        public static bool IsGimmickToggleName(string name) => !string.IsNullOrEmpty(name) && ToggleNamePattern.IsMatch(name);

        public static bool IsGimmick(Transform root, Renderer r)
        {
            if (r == null) return false;
            for (var x = r.transform; x != null && x != root; x = x.parent)
                if (SystemPattern.IsMatch(x.name)) return true;

            var materials = r.sharedMaterials.Where(m => m != null).ToArray();
            if (materials.Length > 0 && materials.All(m => m.shader == null || !KnownShader.IsMatch(m.shader.name)))
                return true; // shadow / stencil / grab-pass effects: MToon cannot reproduce them

            if (r is MeshRenderer)
            {
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh != null && PrimitivePattern.IsMatch(mesh.name)) return true;
                if (PrimitivePattern.IsMatch(r.name)) return true;
            }
            return false;
        }

        public static List<string> Find(GameObject avatar) =>
            avatar.GetComponentsInChildren<Renderer>(true)
                .Where(r => (r is SkinnedMeshRenderer || r is MeshRenderer) && IsGimmick(avatar.transform, r))
                .Select(r => H7Util.RelativePath(avatar.transform, r.transform))
                .ToList();

        /// <summary>Removes gimmick renderers (except those in an enabled toggle) and the objects the user chose.</summary>
        public static void Remove(GameObject avatar, H7VrmProfile p, ICollection<Renderer> keep, H7Report report)
        {
            var root = avatar.transform;
            var removed = 0;
            if (p.removeGimmicks)
            {
                foreach (var r in avatar.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                    if (keep.Contains(r) || !IsGimmick(root, r)) continue;
                    Object.DestroyImmediate(r);
                    removed++;
                }
                // PhysBones of the systems themselves (they would become useless spring bones)
                foreach (var c in avatar.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || c.GetType().Name != "VRCPhysBone") continue;
                    var under = false;
                    for (var x = c.transform; x != null && x != root; x = x.parent)
                        if (SystemPattern.IsMatch(x.name)) { under = true; break; }
                    if (under) Object.DestroyImmediate(c);
                }
            }
            foreach (var path in p.removePaths.Where(x => !string.IsNullOrEmpty(x)))
            {
                var t = root.Find(path);
                if (t == null || t == root) continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { Object.DestroyImmediate(r); removed++; }
            }
            if (removed > 0) report.Info($"Removed {removed} VRChat gimmick / excluded mesh(es).");
        }
    }
}
