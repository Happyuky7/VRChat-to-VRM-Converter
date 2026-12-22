// Happyuky7 VRM Converter - shared helpers
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal static class H7Util
    {
        public static string SafeFileName(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Avatar";
            foreach (var c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
            return value.Trim();
        }

        /// <summary>Letters and digits only, for expression names (Outfit_Hat, Face_Smile...).</summary>
        public static string Key(string value)
        {
            if (string.IsNullOrEmpty(value)) return "Item";
            var sb = new StringBuilder();
            var upper = true;
            foreach (var c in value)
            {
                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(upper ? char.ToUpperInvariant(c) : c);
                    upper = false;
                }
                else upper = true;
            }
            var key = sb.Length > 0 ? sb.ToString() : "Item";
            return key.Length > 40 ? key.Substring(0, 40) : key;
        }

        public static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(path)) return;
            var parts = path.Split('/');
            var current = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                var next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        public static string RelativePath(Transform root, Transform t)
        {
            if (t == null || t == root) return "";
            var path = t.name;
            for (var p = t.parent; p != null && p != root; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        public static int Depth(Transform t)
        {
            var d = 0;
            for (; t.parent != null; t = t.parent) d++;
            return d;
        }

        /// <summary>Node names after the VRM round trip may carry a "$guid" suffix.</summary>
        public static string CleanName(string name)
        {
            var i = name.IndexOf('$');
            return i > 0 ? name.Substring(0, i) : name;
        }

        public static Texture2D ReadTexture(Texture source, int width, int height, bool linear = false)
        {
            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32,
                linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                var result = new Texture2D(width, height, TextureFormat.RGBA32, false, linear);
                result.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                result.Apply(false, false);
                return result;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        /// <summary>Writes a PNG inside Assets and imports it with sensible settings.</summary>
        public static Texture2D SavePng(Texture2D image, string assetPath, bool alpha = true, bool normalMap = false)
        {
            File.WriteAllBytes(Path.GetFullPath(assetPath), image.EncodeToPNG());
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                importer.alphaIsTransparency = alpha && !normalMap;
                importer.sRGBTexture = !normalMap;
                importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, Mathf.ClosestPowerOfTwo(Mathf.Max(image.width, image.height)));
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        /// <summary>
        /// Textures created during the build (atlases from TexTransTool, AAO, etc.) only live in memory.
        /// A material saved as an asset would lose them, so they are written as PNG files.
        /// </summary>
        public static Texture EnsureTextureAsset(Texture texture, string folder, string name, bool normalMap = false)
        {
            if (texture == null || AssetDatabase.Contains(texture)) return texture;
            if (!(texture is Texture2D) && !(texture is RenderTexture)) return texture;
            EnsureFolder(folder);
            var copy = ReadTexture(texture, texture.width, texture.height, normalMap);
            try
            {
                return SavePng(copy, folder + "/" + SafeFileName(name) + ".png", true, normalMap);
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }

        public static string ShortGuid(Object asset)
        {
            var path = asset != null ? AssetDatabase.GetAssetPath(asset) : null;
            var guid = string.IsNullOrEmpty(path) ? (asset != null ? asset.GetInstanceID().ToString("x8") : "runtime")
                : AssetDatabase.AssetPathToGUID(path);
            return guid.Length > 8 ? guid.Substring(0, 8) : guid;
        }

        public static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => { try { return a.GetType(fullName, false); } catch { return null; } })
                .FirstOrDefault(t => t != null);

        public static void DestroyComponentsByNamespace(GameObject root, string namespacePrefix)
        {
            foreach (var c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform) continue;
                var ns = c.GetType().Namespace ?? "";
                if (ns.StartsWith(namespacePrefix, StringComparison.Ordinal)) Object.DestroyImmediate(c);
            }
        }
    }
}
