// Happyuky7 VRM Converter - portrait thumbnail stored inside the VRM (shown by VTuber apps)
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal static class H7Thumbnail
    {
        private const int Layer = 31;
        private const int Size = 1024;

        public static Texture2D Render(GameObject avatar, string assetPath)
        {
            var animator = avatar.GetComponent<Animator>();
            var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head == null) return null;

            var layers = new Dictionary<GameObject, int>();
            foreach (var t in avatar.GetComponentsInChildren<Transform>(true))
            {
                layers[t.gameObject] = t.gameObject.layer;
                t.gameObject.layer = Layer;
            }

            var camObject = new GameObject("H7 Thumbnail Camera") { hideFlags = HideFlags.HideAndDontSave };
            var lightObject = new GameObject("H7 Thumbnail Light") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var image = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            try
            {
                var forward = avatar.transform.forward;
                var target = head.position + Vector3.up * 0.02f;
                var cam = camObject.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.93f, 0.9f, 0.96f, 1f);
                cam.cullingMask = 1 << Layer;
                cam.fieldOfView = 22f;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 10f;
                cam.transform.position = target + forward * 0.95f;
                cam.transform.rotation = Quaternion.LookRotation(target - cam.transform.position, Vector3.up);
                cam.targetTexture = rt;

                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.1f;
                light.cullingMask = 1 << Layer;
                light.transform.rotation = Quaternion.LookRotation(-forward + Vector3.down * 0.4f);

                cam.Render();
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                image.Apply(false, false);
                return H7Util.SavePng(image, assetPath, false);
            }
            finally
            {
                RenderTexture.active = previous;
                foreach (var pair in layers.Where(p => p.Key != null)) pair.Key.layer = pair.Value;
                Object.DestroyImmediate(camObject);
                Object.DestroyImmediate(lightObject);
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(image);
            }
        }
    }
}
