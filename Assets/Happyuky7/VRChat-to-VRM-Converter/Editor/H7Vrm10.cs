// Happyuky7 VRM Converter - VRM 1.0 output.
// Uses UniVRM's own VRM 0.x -> 1.0 migration (package com.vrmc.vrm). Looked up by reflection so this tool
// compiles and works (VRM 0.x only) when that package is not installed.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor.PackageManager;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal static class H7Vrm10
    {
        /// <summary>Version of the installed UniVRM (com.vrmc.vrm must match it).</summary>
        public static string Version
        {
            get
            {
                var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(VRM.VRMMeta).Assembly);
                return string.IsNullOrEmpty(info?.version) ? "0.128.1" : info.version;
            }
        }

        public static string ReleaseUrl => "https://github.com/vrm-c/UniVRM/releases/tag/v" + Version;
        public static string PackageUrl => "https://github.com/vrm-c/UniVRM.git?path=/Packages/VRM10#v" + Version;

        private static MethodInfo FindMigrate()
        {
            var type = H7Util.FindType("UniVRM10.MigrationVrm");
            return type?.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.Name == "Migrate" && m.ReturnType == typeof(byte[]))
                .Where(m => m.GetParameters().Length >= 1 && m.GetParameters()[0].ParameterType == typeof(byte[]))
                .Where(m => m.GetParameters().Skip(1).All(p => p.IsOptional))
                .OrderBy(m => m.GetParameters().Length)
                .FirstOrDefault();
        }

        public static bool Available => FindMigrate() != null;

        public static void Install() => Client.Add(PackageUrl);

        public static bool TryWrite(byte[] vrm0, string path, H7Report report)
        {
            var migrate = FindMigrate();
            if (migrate == null)
            {
                report.Warn("VRM 1.0 skipped: install the UniVRM package com.vrmc.vrm (" + Version + ") to enable it.");
                return false;
            }
            try
            {
                var args = new object[migrate.GetParameters().Length];
                args[0] = vrm0;
                for (var i = 1; i < args.Length; i++) args[i] = Type.Missing;
                var bytes = (byte[])migrate.Invoke(null, BindingFlags.OptionalParamBinding, null, args, null);
                File.WriteAllBytes(path, bytes);
                report.outputs.Add("VRM 1.0: " + path);
                return true;
            }
            catch (Exception e)
            {
                var inner = e is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : e;
                report.Warn("VRM 1.0 migration failed: " + inner.Message);
                UnityEngine.Debug.LogException(inner);
                return false;
            }
        }
    }
}
