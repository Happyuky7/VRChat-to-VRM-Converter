// Happyuky7 VRM Converter - lilToon / Poiyomi / UnityChanToon / Standard / Unlit -> MToon (VRM 0.x)
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal static class H7MaterialConverter
    {
        private enum Family { LilToon, Poiyomi, UnityChanToon, MToon, Unlit, Standard }
        private const int Opaque = 0, Cutout = 1, Transparent = 2;

        /// <summary>Replaces every material of the avatar with a saved MToon copy.</summary>
        public static int ConvertAll(GameObject avatar, H7VrmProfile p, string folder, H7Report report, HashSet<string> used)
        {
            H7Util.EnsureFolder(folder);
            var cache = new Dictionary<Material, Material>();
            foreach (var renderer in avatar.GetComponentsInChildren<Renderer>(true))
            {
                if (!(renderer is SkinnedMeshRenderer) && !(renderer is MeshRenderer)) continue;
                var materials = renderer.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    var src = materials[i];
                    if (src == null) continue;
                    if (!cache.TryGetValue(src, out var dst))
                    {
                        try { dst = Convert(src, p, folder, used); }
                        catch (Exception e)
                        {
                            report.Warn($"Material '{src.name}' could not be converted ({e.Message}); using a plain MToon.");
                            dst = Fallback(src, folder, used);
                        }
                        cache[src] = dst;
                    }
                    materials[i] = dst;
                }
                renderer.sharedMaterials = materials;
            }
            AssetDatabase.SaveAssets();
            return cache.Count;
        }

        /// <summary>Materials that really need alpha blending (lenses, tears, blush, eye highlights...).</summary>
        private static readonly System.Text.RegularExpressions.Regex KeepBlend = new System.Text.RegularExpressions.Regex(
            @"glass|lens|レンズ|眼鏡|メガネ|effect|eff\b|highlight|ハイライト|tear|涙|namida|blush|cheek|頬|hoho|shadow|kage|影|transparent|clear|veil|ベール",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private static Family Detect(Material m)
        {
            var s = m.shader != null ? m.shader.name.ToLowerInvariant() : "";
            if (s == "vrm/mtoon") return Family.MToon;
            if (s.Contains("liltoon") || s.Contains("lil/") || s.Contains("_lil/") || m.HasProperty("_lilToonVersion")) return Family.LilToon;
            if (s.Contains("poiyomi") || s.Contains(".poi")) return Family.Poiyomi;
            if (s.Contains("unitychan") || s.Contains("toon (built-in)") || m.HasProperty("_1st_ShadeColor")) return Family.UnityChanToon;
            if (s.Contains("unlit")) return Family.Unlit;
            return Family.Standard;
        }

        public static Material Convert(Material src, H7VrmProfile p, string folder, HashSet<string> used)
        {
            var family = Detect(src);
            var shader = Shader.Find("VRM/MToon");
            if (shader == null) throw new InvalidOperationException("VRM/MToon shader not found (is UniVRM installed?)");

            Material m;
            if (family == Family.MToon)
            {
                m = new Material(src);
            }
            else
            {
                m = new Material(shader);
                Fill(src, m, family, p, folder);
            }
            m.name = src.name.Replace(" (Instance)", "").Replace("(Clone)", "").Trim();
            MToon.Utils.ValidateProperties(m, true);
            return Save(m, folder, used);
        }

        private static Material Fallback(Material src, string folder, HashSet<string> used)
        {
            var m = new Material(Shader.Find("VRM/MToon")) { name = src.name };
            var tex = Tex(src, "_MainTex") ?? Tex(src, "_BaseMap");
            m.SetTexture("_MainTex", H7Util.EnsureTextureAsset(tex, folder + "/Textures", src.name + "_main"));
            m.SetTexture("_ShadeTexture", m.GetTexture("_MainTex"));
            MToon.Utils.ValidateProperties(m, true);
            return Save(m, folder, used);
        }

        private static void Fill(Material src, Material m, Family family, H7VrmProfile p, string folder)
        {
            var texFolder = folder + "/Textures";
            var name = src.name;

            // ---- base color / texture
            Texture main;
            Color color;
            if (family == Family.UnityChanToon)
            {
                main = Tex(src, "_MainTex") ?? Tex(src, "_BaseMap");
                color = Col(src, "_BaseColor", Col(src, "_Color", Color.white));
            }
            else
            {
                main = Tex(src, "_MainTex") ?? Tex(src, "_BaseMap");
                color = Col(src, "_Color", Col(src, "_BaseColor", Color.white));
            }

            if (family == Family.LilToon && p.bakeLilToonColors && NeedsLilBake(src) && main != null)
            {
                var baked = BakeLilToon(src, main, texFolder);
                if (baked != null)
                {
                    main = baked;
                    color = new Color(1f, 1f, 1f, color.a); // color is inside the baked texture
                }
            }
            main = ApplyAlphaMask(src, main, texFolder) ?? main;
            main = H7Util.EnsureTextureAsset(main, texFolder, name + "_main");

            m.SetTexture("_MainTex", main);
            if (src.HasProperty("_MainTex"))
            {
                m.SetTextureScale("_MainTex", src.GetTextureScale("_MainTex"));
                m.SetTextureOffset("_MainTex", src.GetTextureOffset("_MainTex"));
            }
            m.SetColor("_Color", color);

            // ---- render mode
            var mode = RenderMode(src, family);
            if (mode == Transparent && (p.transparency == H7Transparency.Cutout ||
                                        p.transparency == H7Transparency.Auto && !KeepBlend.IsMatch(src.name)))
                mode = Cutout; // semi-transparent hair / clothes sort badly in VTuber apps
            m.SetFloat("_BlendMode", mode);
            // lilToon transparent materials often have _Cutoff <= 0: as cutout that would draw the whole hair card.
            var cutoff = Float(src, "_Cutoff", 0.5f);
            if (mode == Cutout && (cutoff < 0.05f || cutoff > 0.95f || RenderMode(src, family) == Transparent)) cutoff = 0.5f;
            m.SetFloat("_Cutoff", cutoff);
            var cull = Float(src, "_Cull", Float(src, "_CullMode", family == Family.Unlit || family == Family.Standard ? 2f : 2f));
            m.SetFloat("_CullMode", cull);

            // ---- shading
            var shadeTex = main;
            Color shade;
            float shift = 0f, toony = 0.9f;
            switch (family)
            {
                case Family.LilToon:
                    if (Float(src, "_UseShadow", 0f) > 0.5f)
                    {
                        var strength = Float(src, "_ShadowStrength", 1f);
                        var sc = Col(src, "_ShadowColor", new Color(0.82f, 0.76f, 0.85f));
                        shade = Color.Lerp(Color.white, sc, strength) * new Color(color.r, color.g, color.b, 1f);
                        var shadowTex = Tex(src, "_ShadowColorTex");
                        if (shadowTex != null)
                        {
                            shadeTex = H7Util.EnsureTextureAsset(shadowTex, texFolder, name + "_shade");
                            shade = Color.Lerp(Color.white, sc, strength);
                        }
                        var border = Float(src, "_ShadowBorder", 0.5f);
                        var blur = Float(src, "_ShadowBlur", 0.1f);
                        shift = Mathf.Clamp(2f * border - 1f - blur, -1f, 1f);
                        toony = Mathf.Clamp01(1f - 2f * blur);
                    }
                    else
                    {
                        shade = color; // no shadow in lilToon -> flat
                    }
                    break;
                case Family.UnityChanToon:
                    shade = Col(src, "_1st_ShadeColor", color * 0.75f);
                    var ucShade = Tex(src, "_1st_ShadeMap");
                    if (ucShade != null) shadeTex = H7Util.EnsureTextureAsset(ucShade, texFolder, name + "_shade");
                    var step = Float(src, "_BaseColor_Step", 0.5f);
                    var feather = Float(src, "_BaseShade_Feather", 0.0001f);
                    shift = Mathf.Clamp(2f * step - 1f, -1f, 1f);
                    toony = Mathf.Clamp01(1f - feather);
                    break;
                case Family.Poiyomi:
                    shade = src.HasProperty("_ShadowColor") ? Col(src, "_ShadowColor", Color.white) * color
                        : src.HasProperty("_LightingShadowColor") ? Col(src, "_LightingShadowColor", Color.white) * color
                        : color * new Color(0.85f, 0.8f, 0.85f);
                    shift = -0.05f;
                    break;
                case Family.Unlit:
                    shade = color;
                    break;
                default:
                    shade = color * 0.78f;
                    toony = 0.5f;
                    break;
            }
            var soft = p.shading == H7ShadingStyle.Soft;
            if (soft)
            {
                // Soft anime shading (like hand-made VTuber VRMs): light, even shadow that looks right in any app lighting.
                var tint = new Color(color.r, color.g, color.b, 1f);
                shade = Color.Lerp(new Color(0.82f, 0.82f, 0.82f) * tint, shade, 0.3f);
                shift = 0f;
                toony = 0.9f;
            }
            shade.a = 1f;
            m.SetTexture("_ShadeTexture", shadeTex);
            m.SetColor("_ShadeColor", shade);
            m.SetFloat("_ShadeShift", shift);
            m.SetFloat("_ShadeToony", toony);
            m.SetFloat("_LightColorAttenuation", 0f);
            m.SetFloat("_IndirectLightIntensity", 0.1f);

            // ---- normal map
            var useNormal = family == Family.LilToon ? Float(src, "_UseBumpMap", 0f) > 0.5f : true;
            var normal = family == Family.UnityChanToon ? Tex(src, "_NormalMap") : Tex(src, "_BumpMap");
            if (useNormal && normal != null)
            {
                m.SetTexture("_BumpMap", H7Util.EnsureTextureAsset(normal, texFolder, name + "_normal", true));
                m.SetFloat("_BumpScale", Float(src, "_BumpScale", 1f));
            }

            // ---- emission
            Texture emissionMap = null;
            var emissionColor = Color.black;
            switch (family)
            {
                case Family.LilToon:
                    if (Float(src, "_UseEmission", 0f) > 0.5f)
                    {
                        emissionMap = Tex(src, "_EmissionMap");
                        emissionColor = Col(src, "_EmissionColor", Color.white) * Float(src, "_EmissionBlend", 1f);
                    }
                    break;
                case Family.Poiyomi:
                    if (Float(src, "_EnableEmission", 0f) > 0.5f)
                    {
                        emissionMap = Tex(src, "_EmissionMap");
                        emissionColor = Col(src, "_EmissionColor", Color.white) * Mathf.Max(0f, Float(src, "_EmissionStrength", 1f));
                    }
                    break;
                case Family.UnityChanToon:
                    emissionMap = Tex(src, "_Emissive_Tex");
                    emissionColor = emissionMap != null ? Col(src, "_Emissive_Color", Color.black) : Color.black;
                    break;
                default:
                    if (src.IsKeywordEnabled("_EMISSION"))
                    {
                        emissionMap = Tex(src, "_EmissionMap");
                        emissionColor = Col(src, "_EmissionColor", Color.black);
                    }
                    break;
            }
            emissionColor.a = 1f;
            if (emissionColor.maxColorComponent > 0.001f)
            {
                m.SetTexture("_EmissionMap", H7Util.EnsureTextureAsset(emissionMap, texFolder, name + "_emission"));
                m.SetColor("_EmissionColor", emissionColor);
            }
            else
            {
                m.SetColor("_EmissionColor", Color.black);
            }

            // ---- matcap (MToon only has an additive sphere map)
            if (!soft && family == Family.LilToon && Float(src, "_UseMatCap", 0f) > 0.5f)
            {
                var blendMode = Mathf.RoundToInt(Float(src, "_MatCapBlendMode", 1f));
                var matcap = Tex(src, "_MatCapTex");
                if (matcap != null && (blendMode == 1 || blendMode == 2))
                    m.SetTexture("_SphereAdd", H7Util.EnsureTextureAsset(matcap, texFolder, name + "_matcap"));
            }

            // ---- rim light
            if (!soft && family == Family.LilToon && Float(src, "_UseRim", 0f) > 0.5f)
            {
                var rim = Col(src, "_RimColor", new Color(0.66f, 0.5f, 0.48f));
                m.SetColor("_RimColor", new Color(rim.r * rim.a, rim.g * rim.a, rim.b * rim.a, 1f));
                m.SetFloat("_RimFresnelPower", Mathf.Clamp(Float(src, "_RimFresnelPower", 3.5f), 0f, 100f));
                m.SetFloat("_RimLightingMix", Float(src, "_RimEnableLighting", 1f));
                m.SetFloat("_RimLift", 0f);
            }
            else
            {
                m.SetColor("_RimColor", Color.black);
            }

            // ---- outline
            m.SetFloat("_OutlineWidthMode", 0f);
            // outlines on alpha-blended meshes draw the whole polygon as a dark shell
            if (p.keepOutlines && mode != Transparent)
            {
                var shaderName = src.shader != null ? src.shader.name.ToLowerInvariant() : "";
                float width = 0f;
                Color outline = Color.black;
                Texture widthMask = null;
                if (family == Family.LilToon && (shaderName.Contains("outline") || Float(src, "_UseOutline", 0f) > 0.5f))
                {
                    width = Float(src, "_OutlineWidth", 0.08f);
                    outline = Col(src, "_OutlineColor", new Color(0.6f, 0.56f, 0.73f));
                    widthMask = Tex(src, "_OutlineWidthMask");
                }
                else if (family == Family.Poiyomi && (shaderName.Contains("outline") || Float(src, "_EnableOutlines", 0f) > 0.5f))
                {
                    width = Float(src, "_LineWidth", 0f) * 0.1f;
                    outline = Col(src, "_LineColor", Color.black);
                    widthMask = Tex(src, "_OutlineMask");
                }
                else if (family == Family.UnityChanToon && shaderName.Contains("outline") || src.HasProperty("_Outline_Width") && family == Family.UnityChanToon)
                {
                    width = Float(src, "_Outline_Width", 0f) * 0.1f;
                    outline = Col(src, "_Outline_Color", Color.black);
                }
                if (width > 0.001f)
                {
                    m.SetFloat("_OutlineWidthMode", 1f); // world coordinates (cm)
                    m.SetFloat("_OutlineWidth", Mathf.Clamp(width, 0.01f, 1f));
                    m.SetColor("_OutlineColor", outline);
                    m.SetFloat("_OutlineColorMode", 1f);
                    m.SetFloat("_OutlineLightingMix", 1f);
                    if (widthMask != null)
                        m.SetTexture("_OutlineWidthTexture", H7Util.EnsureTextureAsset(widthMask, texFolder, name + "_outline"));
                }
            }
        }

        private static int RenderMode(Material src, Family family)
        {
            var shaderName = src.shader != null ? src.shader.name.ToLowerInvariant() : "";
            switch (family)
            {
                case Family.LilToon:
                    if (src.HasProperty("_TransparentMode") && shaderName.Contains("multi"))
                    {
                        var t = Mathf.RoundToInt(src.GetFloat("_TransparentMode"));
                        return t == 1 || t == 5 ? Cutout : t >= 2 ? Transparent : Opaque;
                    }
                    if (shaderName.Contains("cutout")) return Cutout;
                    if (shaderName.Contains("trans") || shaderName.Contains("fur") || shaderName.Contains("gem")) return Transparent;
                    return src.renderQueue >= 2900 ? Transparent : src.renderQueue >= 2450 ? Cutout : Opaque;
                case Family.Poiyomi:
                    if (src.HasProperty("_Mode"))
                    {
                        var mode = Mathf.RoundToInt(src.GetFloat("_Mode"));
                        if (mode == 0) return Opaque;
                        if (mode == 1 || mode == 2) return Cutout;
                        return Transparent;
                    }
                    break;
            }
            if (shaderName.Contains("cutout") || src.IsKeywordEnabled("_ALPHATEST_ON")) return Cutout;
            if (shaderName.Contains("transparent") || src.IsKeywordEnabled("_ALPHABLEND_ON") ||
                src.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON") || src.renderQueue >= 2900) return Transparent;
            if (src.renderQueue >= 2450) return Cutout;
            return Opaque;
        }

        // ------------------------------------------------------------------ lilToon bake
        private static bool NeedsLilBake(Material src)
        {
            var hsvg = src.HasProperty("_MainTexHSVG") ? src.GetVector("_MainTexHSVG") : new Vector4(0, 1, 1, 1);
            return Float(src, "_UseMain2ndTex", 0f) > 0.5f || Float(src, "_UseMain3rdTex", 0f) > 0.5f ||
                   hsvg != new Vector4(0, 1, 1, 1) || Float(src, "_MainGradationStrength", 0f) > 0f;
        }

        /// <summary>Uses lilToon's own baker shader (same as the "Bake" button in the lilToon inspector).</summary>
        private static Texture BakeLilToon(Material src, Texture main, string folder)
        {
            var baker = Shader.Find("Hidden/ltsother_baker");
            if (baker == null) return null;
            var bakeMaterial = new Material(src) { shader = baker };
            var w = Mathf.Min(main.width, 4096);
            var h = Mathf.Min(main.height, 4096);
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            var image = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(main, rt, bakeMaterial);
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                image.Apply(false, false);
                H7Util.EnsureFolder(folder);
                return H7Util.SavePng(image, folder + "/" + H7Util.SafeFileName(src.name) + "_" + H7Util.ShortGuid(src) + "_baked.png");
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(bakeMaterial);
            }
        }

        /// <summary>lilToon alpha masks are a separate texture; MToon only reads the main texture alpha.</summary>
        private static Texture ApplyAlphaMask(Material src, Texture color, string folder)
        {
            var mode = src.HasProperty("_AlphaMaskMode") ? Mathf.RoundToInt(src.GetFloat("_AlphaMaskMode")) : 0;
            var mask = Tex(src, "_AlphaMask");
            if (mode == 0 || color == null || mask == null) return null;
            var w = color.width;
            var h = color.height;
            var c = H7Util.ReadTexture(color, w, h);
            var k = H7Util.ReadTexture(mask, w, h);
            try
            {
                var cs = c.GetPixels32();
                var ks = k.GetPixels32();
                var scale = Float(src, "_AlphaMaskScale", 1f);
                var offset = Float(src, "_AlphaMaskValue", 0f);
                for (var i = 0; i < cs.Length; i++)
                {
                    var original = cs[i].a / 255f;
                    var mk = Mathf.Clamp01(ks[i].r / 255f * scale + offset);
                    float alpha;
                    switch (mode)
                    {
                        case 1: alpha = mk; break;
                        case 2: alpha = original * mk; break;
                        case 3: alpha = Mathf.Clamp01(original + mk); break;
                        case 4: alpha = Mathf.Clamp01(original - mk); break;
                        default: alpha = original; break;
                    }
                    cs[i].a = (byte)Mathf.RoundToInt(alpha * 255f);
                }
                c.SetPixels32(cs);
                c.Apply(false, false);
                H7Util.EnsureFolder(folder);
                return H7Util.SavePng(c, folder + "/" + H7Util.SafeFileName(src.name) + "_" + H7Util.ShortGuid(src) + "_alpha.png");
            }
            finally
            {
                Object.DestroyImmediate(c);
                Object.DestroyImmediate(k);
            }
        }

        /// <summary>Copy of a texture with alpha forced to 1 (opaque clothes switched to cutout for toggles).</summary>
        public static Texture OpaqueCopy(Texture source, string folder)
        {
            if (source == null) return null;
            H7Util.EnsureFolder(folder);
            var path = folder + "/Opaque_" + H7Util.SafeFileName(source.name) + "_" + H7Util.ShortGuid(source) + ".png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            var copy = H7Util.ReadTexture(source, source.width, source.height);
            try
            {
                var px = copy.GetPixels32();
                for (var i = 0; i < px.Length; i++) px[i].a = 255;
                copy.SetPixels32(px);
                copy.Apply(false, false);
                return H7Util.SavePng(copy, path, false);
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }

        // ------------------------------------------------------------------ helpers
        /// <summary>
        /// Saves the material as folder/&lt;name&gt;.mat. Names are unique per export because VRM expressions
        /// (clothing toggles) find materials by name.
        /// </summary>
        public static Material Save(Material m, string folder, HashSet<string> used)
        {
            var baseName = H7Util.SafeFileName(m.name).Replace('.', '_');
            var name = baseName;
            for (var i = 2; used != null && used.Contains(name); i++) name = baseName + "_" + i;
            used?.Add(name);
            m.name = name;
            var path = folder + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(m, existing);
                existing.name = name;
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(m);
                return existing;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        internal static Texture Tex(Material m, string p) => m.HasProperty(p) ? m.GetTexture(p) : null;
        internal static Color Col(Material m, string p, Color fallback) => m.HasProperty(p) ? m.GetColor(p) : fallback;
        internal static float Float(Material m, string p, float fallback) => m.HasProperty(p) ? m.GetFloat(p) : fallback;
    }
}
