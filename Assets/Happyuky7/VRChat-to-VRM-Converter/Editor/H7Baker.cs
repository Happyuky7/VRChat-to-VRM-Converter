// Happyuky7 VRM Converter - builds a temporary, fully processed copy of the avatar
// (Modular Avatar / VRCFury / NDMF applied, exactly like a VRChat upload) without touching the source.
using System;
using System.Linq;
using System.Reflection;
using nadena.dev.ndmf;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal static class H7Baker
    {
        /// <param name="prepare">Runs on the unprocessed copy, before the build (e.g. remove Shape Changers).</param>
        public static GameObject BuildCopy(GameObject source, H7VrmProfile profile, H7Report report,
            Action<GameObject> prepare = null)
        {
            var mode = profile.bakeMode;
            if (mode == H7BakeMode.VRChatBuild)
            {
                var copy = MakeCopy(source, profile, prepare);
                if (RunVRChatPreprocess(copy, report)) return copy;
                Object.DestroyImmediate(copy);
                report.Warn("VRChat build pipeline failed or is unavailable: falling back to NDMF only.");
                mode = H7BakeMode.NdmfOnly;
            }

            if (mode == H7BakeMode.NdmfOnly)
            {
                var copy = MakeCopy(source, profile, prepare);
                try
                {
                    var baked = AvatarProcessor.ManualProcessAvatar(copy);
                    baked.name = source.name;
                    baked.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    report.Info("Built with NDMF (Modular Avatar).");
                    return baked;
                }
                finally
                {
                    Object.DestroyImmediate(copy);
                }
            }

            report.Info("Copy used as-is (no build).");
            return MakeCopy(source, profile, prepare);
        }

        private static GameObject MakeCopy(GameObject source, H7VrmProfile profile, Action<GameObject> prepare)
        {
            var copy = Object.Instantiate(source);
            copy.name = source.name;
            copy.SetActive(true);
            copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            // Avatar Optimizer freezes/removes blendshapes that VRChat does not animate (face tracking, ARKit...).
            if (profile.skipAvatarOptimizer) H7Util.DestroyComponentsByNamespace(copy, "Anatawa12.AvatarOptimizer");
            prepare?.Invoke(copy);
            return copy;
        }

        private static bool RunVRChatPreprocess(GameObject copy, H7Report report)
        {
            var type = H7Util.FindType("VRC.SDKBase.Editor.BuildPipeline.VRCBuildPipelineCallbacks");
            var method = type?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "OnPreprocessAvatar" && m.GetParameters().Length == 1 &&
                                     m.GetParameters()[0].ParameterType == typeof(GameObject));
            if (method == null) return false;
            try
            {
                var ok = method.Invoke(null, new object[] { copy });
                if (ok is bool b && !b) return false;
                // Components marked EditorOnly may survive when the SDK does not run its own strip step.
                foreach (var t in copy.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.CompareTag("EditorOnly"))
                             .OrderByDescending(H7Util.Depth).ToArray())
                    if (t != null && t != copy.transform) Object.DestroyImmediate(t.gameObject);
                report.Info("Built with the VRChat upload pipeline (Modular Avatar + VRCFury + NDMF).");
                return copy != null;
            }
            catch (Exception e)
            {
                Debug.LogException(e is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : e);
                return false;
            }
        }
    }
}
