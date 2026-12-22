// Happyuky7 VRM Converter - clothing / accessory toggles.
// VRM 0.x cannot switch objects on and off, so every toggled mesh gets its own MToon material and the
// expression Outfit_<Name> animates that material's _Color alpha (0 = the garment is discarded by the cutout).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal sealed class H7ToggleMaterial
    {
        public string materialName;
        public Color color;
        public float visibleAlpha;
        public bool initiallyVisible;
    }

    internal static class H7Toggles
    {
        public static IEnumerable<H7Toggle> Active(H7VrmProfile p) =>
            p.toggles.Where(t => t.enabled && t.paths.Count > 0);

        /// <summary>Before the build: Shape Changers on toggled clothes would leave holes when the garment is hidden.</summary>
        public static void RemoveShapeChangers(GameObject copy, H7VrmProfile p, H7Report report)
        {
            if (!p.removeShapeChangersOnToggles) return;
            var paths = Active(p).SelectMany(t => t.paths).Distinct().ToArray();
            if (paths.Length == 0) return;
            var removed = 0;
            foreach (var c in copy.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c.GetType().Name != "ModularAvatarShapeChanger") continue;
                var path = H7Util.RelativePath(copy.transform, c.transform);
                if (!paths.Any(t => path == t || path.StartsWith(t + "/", StringComparison.Ordinal) ||
                                    t.StartsWith(path + "/", StringComparison.Ordinal))) continue;
                Object.DestroyImmediate(c);
                removed++;
            }
            if (removed > 0) report.Info($"Removed {removed} Shape Changer(s) from toggled clothes.");
        }

        /// <summary>
        /// Makes every toggled mesh exist in the export (hidden ones included) and removes meshes that are
        /// hidden in VRChat and not part of any toggle. Returns renderer -> toggles it belongs to.
        /// </summary>
        public static Dictionary<Renderer, List<H7Toggle>> Activate(GameObject avatar, H7VrmProfile p, H7Report report)
        {
            var root = avatar.transform;
            var all = Renderers(avatar);
            var visibleBefore = new HashSet<Renderer>(all.Where(r => r.enabled && r.gameObject.activeInHierarchy));
            var members = new Dictionary<Renderer, List<H7Toggle>>();

            foreach (var toggle in Active(p))
            {
                foreach (var path in toggle.paths)
                {
                    var t = root.Find(path);
                    if (t == null)
                    {
                        report.Warn($"Toggle '{toggle.name}': '{path}' not found in the built avatar.");
                        continue;
                    }
                    for (var x = t; x != null && x != root; x = x.parent) x.gameObject.SetActive(true);
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                        // A parent menu item does not make its inactive child outfits visible.
                        // A child with its own toggle is handled when that path is processed.
                        if (!r.enabled || !VisibleWithinToggle(r.transform, t)) continue;
                        for (var x = r.transform; x != t && x != null; x = x.parent) x.gameObject.SetActive(true);
                        r.enabled = true;
                        if (!members.TryGetValue(r, out var list)) members[r] = list = new List<H7Toggle>();
                        if (!list.Contains(toggle)) list.Add(toggle);
                    }
                }
            }

            // Activating a parent can reveal siblings that were never meant to be seen: drop them.
            var dropped = 0;
            foreach (var r in Renderers(avatar))
            {
                if (members.ContainsKey(r)) continue;
                var visibleNow = r.enabled && r.gameObject.activeInHierarchy;
                if (visibleNow && visibleBefore.Contains(r)) continue;
                if (!visibleNow && !r.gameObject.activeInHierarchy) continue; // the converter removes inactive objects
                Object.DestroyImmediate(r);
                dropped++;
            }
            if (dropped > 0) report.Info($"Skipped {dropped} hidden mesh(es) that are not in any toggle.");
            return members;
        }

        private static bool VisibleWithinToggle(Transform renderer, Transform toggleRoot)
        {
            for (var t = renderer; t != null && t != toggleRoot; t = t.parent)
                if (!t.gameObject.activeSelf) return false;
            return renderer == toggleRoot || renderer.IsChildOf(toggleRoot);
        }

        private static List<Renderer> Renderers(GameObject avatar) =>
            avatar.GetComponentsInChildren<Renderer>(true).Where(r => r is SkinnedMeshRenderer || r is MeshRenderer).ToList();

        /// <summary>After MToon conversion: unique cutout material per toggled mesh slot.</summary>
        public static Dictionary<H7Toggle, List<H7ToggleMaterial>> ApplyMaterials(
            Dictionary<Renderer, List<H7Toggle>> members, string folder, HashSet<string> used)
        {
            var result = new Dictionary<H7Toggle, List<H7ToggleMaterial>>();
            foreach (var pair in members)
            {
                var renderer = pair.Key;
                if (renderer == null) continue;
                var toggles = pair.Value;
                var initiallyVisible = toggles.All(t => t.defaultVisible);
                var keyTag = string.Join("+", toggles.Select(t => H7Util.Key(t.name)));
                var materials = renderer.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    var src = materials[i];
                    if (src == null) continue;
                    var m = new Material(src) { name = $"H7T__{keyTag}__{H7Util.Key(renderer.name)}_{i}" };
                    var blend = m.HasProperty("_BlendMode") ? Mathf.RoundToInt(m.GetFloat("_BlendMode")) : 0;
                    var transparent = blend >= 2;
                    if (blend == 0)
                    {
                        // Opaque textures often carry garbage alpha: force it to 1 before switching to cutout.
                        var opaque = H7MaterialConverter.OpaqueCopy(m.GetTexture("_MainTex"), folder + "/Textures");
                        if (opaque != null) m.SetTexture("_MainTex", opaque);
                        m.SetFloat("_BlendMode", 1f);
                        m.SetFloat("_Cutoff", 0.5f);
                    }
                    var color = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                    var visibleAlpha = transparent ? Mathf.Max(color.a, 0.05f) : 1f;
                    color.a = initiallyVisible ? visibleAlpha : 0f;
                    m.SetColor("_Color", color);
                    MToon.Utils.ValidateProperties(m, true);
                    m = H7MaterialConverter.Save(m, folder, used);
                    materials[i] = m;

                    foreach (var toggle in toggles)
                    {
                        if (!result.TryGetValue(toggle, out var list)) result[toggle] = list = new List<H7ToggleMaterial>();
                        list.Add(new H7ToggleMaterial
                        {
                            materialName = m.name, color = color, visibleAlpha = visibleAlpha, initiallyVisible = initiallyVisible,
                        });
                    }
                }
                renderer.sharedMaterials = materials;
            }
            return result;
        }
    }
}
