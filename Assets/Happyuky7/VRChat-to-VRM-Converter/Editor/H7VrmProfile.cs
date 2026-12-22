// Happyuky7 VRM Converter - per-avatar settings, saved as an asset so the export can be repeated.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using VRM;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal enum H7BakeMode { VRChatBuild = 0, NdmfOnly = 1, None = 2 }
    internal enum H7BustMode { Natural = 0, Soft = 1, Firm = 2, Off = 3 }
    internal enum H7GluteMode { Off = 0, Soft = 1, Firm = 2 }
    internal enum H7TailMode { Converted = 0, Stable = 1, Off = 2 }
    internal enum H7Transparency { Keep = 0, Cutout = 1, Auto = 2 }
    internal enum H7ShadingStyle { Soft = 0, Faithful = 1 }

    [Serializable]
    internal sealed class H7Toggle
    {
        public bool enabled = true;
        public string name = "Toggle";
        public bool defaultVisible = true;
        public bool gimmick;      // detected as a VRChat gimmick (disabled by default)
        public List<string> paths = new List<string>();
        [NonSerialized] public bool foldout;
    }

    [Serializable]
    internal sealed class H7EmotionChoice
    {
        public string preset;     // Joy, Angry, Sorrow, Fun, Surprised
        public string clipName;   // "" = automatic, "-" = none, otherwise an FX clip name
    }

    [Serializable]
    internal sealed class H7FixedShape
    {
        public string renderer;   // renderer GameObject name
        public string shape;
        public float weight = 50f; // 0..100, baked into the mesh
    }

    [Serializable]
    internal sealed class H7AccessoryOffset
    {
        public string path;
        public Vector3 localOffset;
    }

    internal sealed class H7VrmProfile : ScriptableObject
    {
        public const string Folder = "Assets/Happyuky7/VRChat-to-VRM-Converter/Profiles";
        public const int CurrentSettingsVersion = 2;
        public int settingsVersion = CurrentSettingsVersion;
        public const string AuthorPref = "Happyuky7.VRChatToVRMConverter.Author";
        public static readonly string[] EmotionPresets = { "Joy", "Angry", "Sorrow", "Fun", "Surprised" };

        // meta
        public string fileName = "Avatar";
        public string title = "Avatar";
        public string author = "";
        public string version = "1.0";
        public AllowedUser allowedUser = AllowedUser.OnlyAuthor;
        public UssageLicense violent = UssageLicense.Disallow;
        public UssageLicense sexual = UssageLicense.Disallow;
        public UssageLicense commercial = UssageLicense.Disallow;
        public LicenseType license = LicenseType.Redistribution_Prohibited;

        // toggles
        public List<H7Toggle> toggles = new List<H7Toggle>();
        public bool togglesSeeded;
        public bool removeShapeChangersOnToggles = true;
        public bool removeGimmicks = true;
        public List<string> removePaths = new List<string>();

        // face
        public List<H7EmotionChoice> emotions = new List<H7EmotionChoice>();
        public bool perfectSync = true;
        public bool faceClipsAsExpressions = false;

        // shaders
        public H7ShadingStyle shading = H7ShadingStyle.Soft;
        public bool keepOutlines = false;
        public bool bakeLilToonColors = true;
        public H7Transparency transparency = H7Transparency.Auto;
        public List<H7FixedShape> fixedShapes = new List<H7FixedShape>();
        public List<H7AccessoryOffset> accessoryOffsets = new List<H7AccessoryOffset>();

        // physics
        public bool fixPhysics = true;
        public H7BustMode bust = H7BustMode.Soft;
        public bool setBustSize;
        [Range(0f, 100f)] public float bustSize = 25f;
        [Range(0f, 100f)] public float bustMotion = 25f;
        public H7GluteMode glutes = H7GluteMode.Soft;
        public H7TailMode tail = H7TailMode.Stable;
        public bool exportNoBustVariant;

        // export
        public bool exportVrm0 = true;
        public bool exportVrm1 = true;
        public H7BakeMode bakeMode = H7BakeMode.VRChatBuild;
        public bool skipAvatarOptimizer = true;
        public bool thumbnail = true;
        public string outputFolder = "VRM_Exports";

        public string GetEmotion(string preset)
        {
            foreach (var e in emotions) if (e.preset == preset) return e.clipName ?? "";
            return "";
        }

        public void SetEmotion(string preset, string clip)
        {
            foreach (var e in emotions)
                if (e.preset == preset) { e.clipName = clip; return; }
            emotions.Add(new H7EmotionChoice { preset = preset, clipName = clip });
        }

        public static string PathFor(GameObject avatar) =>
            Folder + "/" + H7Util.SafeFileName(avatar != null ? avatar.name : "Avatar") + ".asset";

        public static H7VrmProfile LoadOrCreate(GameObject avatar)
        {
            var path = PathFor(avatar);
            var profile = AssetDatabase.LoadAssetAtPath<H7VrmProfile>(path);
            if (profile != null)
            {
                // Profiles from the first version: switch to the settings that match hand-made (Delta) VRMs.
                if (profile.settingsVersion < CurrentSettingsVersion)
                {
                    profile.transparency = H7Transparency.Auto;
                    profile.shading = H7ShadingStyle.Soft;
                    profile.keepOutlines = false;
                    profile.faceClipsAsExpressions = false;
                    profile.removeGimmicks = true;
                    profile.settingsVersion = CurrentSettingsVersion;
                    EditorUtility.SetDirty(profile);
                    AssetDatabase.SaveAssets();
                }
                return profile;
            }
            profile = CreateInstance<H7VrmProfile>();
            var clean = H7Util.SafeFileName(avatar != null ? avatar.name : "Avatar").Replace(' ', '_');
            profile.fileName = clean;
            profile.title = avatar != null ? avatar.name : "Avatar";
            profile.author = EditorPrefs.GetString(AuthorPref, "");
            H7Util.EnsureFolder(Folder);
            AssetDatabase.CreateAsset(profile, path);
            AssetDatabase.SaveAssets();
            return profile;
        }

        public string OutputFolderFull =>
            Path.IsPathRooted(outputFolder)
                ? outputFolder
                : Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName, outputFolder));
    }
}
