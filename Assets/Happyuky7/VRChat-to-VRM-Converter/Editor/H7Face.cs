// Happyuky7 VRM Converter - decides which blendshapes drive each VRM expression.
using System.Collections.Generic;
using System.Linq;
using System.Text;
using VRM;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal sealed class H7Expression
    {
        public string name;                  // BlendShapeName
        public BlendShapePreset preset;
        public List<H7ShapeValue> values = new List<H7ShapeValue>();
        public string source;                // where it came from, for the report / UI
        public bool isBinary = false;
    }

    internal static class H7Face
    {
        // ------------------------------------------------------------------ name matching
        /// <summary>lower-case letters/digits; trailing left/right shortened to l/r.</summary>
        public static string Norm(string name)
        {
            var sb = new StringBuilder();
            foreach (var c in name.ToLowerInvariant()) if (char.IsLetterOrDigit(c)) sb.Append(c);
            var s = sb.ToString();
            if (s.StartsWith("arkit")) s = s.Substring(5);
            if (s.StartsWith("blendshape")) s = s.Substring(10);
            if (s.EndsWith("left")) s = s.Substring(0, s.Length - 4) + "l";
            else if (s.EndsWith("right")) s = s.Substring(0, s.Length - 5) + "r";
            return s;
        }

        public static string FindShape(IEnumerable<string> shapes, IEnumerable<string> candidates)
        {
            var list = shapes as IList<string> ?? shapes.ToList();
            foreach (var candidate in candidates)
            {
                var n = Norm(candidate);
                var hit = list.FirstOrDefault(s => s == candidate) ?? list.FirstOrDefault(s => Norm(s) == n);
                if (hit != null) return hit;
            }
            return null;
        }

        // ------------------------------------------------------------------ ARKit / Perfect Sync
        public static readonly string[] ArkitNames =
        {
            "eyeBlinkLeft", "eyeLookDownLeft", "eyeLookInLeft", "eyeLookOutLeft", "eyeLookUpLeft", "eyeSquintLeft", "eyeWideLeft",
            "eyeBlinkRight", "eyeLookDownRight", "eyeLookInRight", "eyeLookOutRight", "eyeLookUpRight", "eyeSquintRight", "eyeWideRight",
            "jawForward", "jawLeft", "jawRight", "jawOpen",
            "mouthClose", "mouthFunnel", "mouthPucker", "mouthLeft", "mouthRight",
            "mouthSmileLeft", "mouthSmileRight", "mouthFrownLeft", "mouthFrownRight",
            "mouthDimpleLeft", "mouthDimpleRight", "mouthStretchLeft", "mouthStretchRight",
            "mouthRollLower", "mouthRollUpper", "mouthShrugLower", "mouthShrugUpper",
            "mouthPressLeft", "mouthPressRight", "mouthLowerDownLeft", "mouthLowerDownRight",
            "mouthUpperUpLeft", "mouthUpperUpRight",
            "browDownLeft", "browDownRight", "browInnerUp", "browOuterUpLeft", "browOuterUpRight",
            "cheekPuff", "cheekSquintLeft", "cheekSquintRight", "noseSneerLeft", "noseSneerRight", "tongueOut",
        };

        // Unified Expressions (VRCFaceTracking) names that mean the same thing.
        private static readonly Dictionary<string, string[]> ArkitAliases = new Dictionary<string, string[]>
        {
            ["eyeBlinkLeft"] = new[] { "EyeClosedLeft", "Eye_Left_Blink" },
            ["eyeBlinkRight"] = new[] { "EyeClosedRight", "Eye_Right_Blink" },
            ["eyeWideLeft"] = new[] { "EyeWideLeft", "Eye_Left_Wide" },
            ["eyeWideRight"] = new[] { "EyeWideRight", "Eye_Right_Wide" },
            ["eyeSquintLeft"] = new[] { "EyeSquintLeft", "Eye_Left_Squeeze" },
            ["eyeSquintRight"] = new[] { "EyeSquintRight", "Eye_Right_Squeeze" },
            ["eyeLookUpLeft"] = new[] { "Eye_Left_Up" }, ["eyeLookUpRight"] = new[] { "Eye_Right_Up" },
            ["eyeLookDownLeft"] = new[] { "Eye_Left_Down" }, ["eyeLookDownRight"] = new[] { "Eye_Right_Down" },
            ["eyeLookInLeft"] = new[] { "Eye_Left_Right" }, ["eyeLookInRight"] = new[] { "Eye_Right_Left" },
            ["eyeLookOutLeft"] = new[] { "Eye_Left_Left" }, ["eyeLookOutRight"] = new[] { "Eye_Right_Right" },
            ["jawOpen"] = new[] { "Jaw_Open" }, ["jawLeft"] = new[] { "Jaw_Left" }, ["jawRight"] = new[] { "Jaw_Right" },
            ["jawForward"] = new[] { "Jaw_Forward" },
            ["mouthClose"] = new[] { "MouthClosed", "Mouth_Ape_Shape" },
            ["mouthFunnel"] = new[] { "LipFunnel", "Mouth_Upper_Overturn" },
            ["mouthPucker"] = new[] { "LipPucker", "Mouth_Pout" },
            ["mouthSmileLeft"] = new[] { "MouthCornerPullLeft", "Mouth_Smile_Left" },
            ["mouthSmileRight"] = new[] { "MouthCornerPullRight", "Mouth_Smile_Right" },
            ["mouthFrownLeft"] = new[] { "MouthFrownLeft", "Mouth_Sad_Left" },
            ["mouthFrownRight"] = new[] { "MouthFrownRight", "Mouth_Sad_Right" },
            ["mouthRollLower"] = new[] { "LipSuckLower", "Mouth_Lower_Inside" },
            ["mouthRollUpper"] = new[] { "LipSuckUpper", "Mouth_Upper_Inside" },
            ["cheekPuff"] = new[] { "CheekPuffLeft", "Cheek_Puff_Left" },
            ["tongueOut"] = new[] { "Tongue_LongStep1", "TongueOut" },
            ["browInnerUp"] = new[] { "BrowInnerUp" },
        };

        private static HashSet<string> arkitNorms;

        public static bool IsArkit(string shape)
        {
            if (arkitNorms == null)
                arkitNorms = new HashSet<string>(ArkitNames.SelectMany(ArkitCandidates).Select(Norm));
            return arkitNorms.Contains(Norm(shape));
        }

        public static IEnumerable<string> ArkitCandidates(string arkit)
        {
            yield return arkit;
            if (ArkitAliases.TryGetValue(arkit, out var aliases))
                foreach (var a in aliases) yield return a;
        }

        /// <summary>Perfect Sync clip names: ARKit names with a capital first letter (HANA Tool / VSeeFace style).</summary>
        public static string PerfectSyncName(string arkit) => char.ToUpperInvariant(arkit[0]) + arkit.Substring(1);

        // ------------------------------------------------------------------ candidates by name
        private static readonly string[][] VisemeCandidates =
        {
            new[] { "vrc.v_aa", "v_aa", "viseme_aa", "MTH_A", "mouth_a", "a", "あ" },
            new[] { "vrc.v_ih", "v_ih", "viseme_ih", "vrc.v_i", "MTH_I", "mouth_i", "i", "い" },
            new[] { "vrc.v_ou", "v_ou", "viseme_ou", "vrc.v_u", "MTH_U", "mouth_u", "u", "う" },
            new[] { "vrc.v_e", "v_e", "viseme_e", "MTH_E", "mouth_e", "e", "え" },
            new[] { "vrc.v_oh", "v_oh", "viseme_oh", "vrc.v_o", "MTH_O", "mouth_o", "o", "お" },
        };
        private static readonly string[] BlinkCandidates =
            { "vrc.blink", "blink", "Blink", "eye_blink", "eyes_closed", "eye_close", "eyeclose", "EYE_Close", "まばたき", "目閉じ", "瞬き" };
        private static readonly string[] BlinkLCandidates =
            { "vrc.blink_left", "blink_l", "blink_left", "blinkleft", "eye_blink_l", "wink_l", "wink_left", "eye_close_l", "ウィンク左", "まばたき左" };
        private static readonly string[] BlinkRCandidates =
            { "vrc.blink_right", "blink_r", "blink_right", "blinkright", "eye_blink_r", "wink_r", "wink_right", "eye_close_r", "ウィンク右", "まばたき右" };

        public static readonly Dictionary<string, string[]> EmotionKeywords = new Dictionary<string, string[]>
        {
            ["Joy"] = new[] { "smile", "happy", "joy", "laugh", "egao", "warai", "笑", "にこ", "ニコ", "喜" },
            ["Angry"] = new[] { "angry", "anger", "mad", "ikari", "okori", "怒" },
            ["Sorrow"] = new[] { "sad", "sorrow", "cry", "tear", "kanashi", "悲", "泣", "困" },
            ["Fun"] = new[] { "fun", "relax", "calm", "gentle", "tanoshi", "楽", "穏", "なごみ" },
            ["Surprised"] = new[] { "surprise", "shock", "bikkuri", "odoroki", "驚", "びっくり" },
        };

        private static readonly Dictionary<string, BlendShapePreset> EmotionPresets = new Dictionary<string, BlendShapePreset>
        {
            ["Joy"] = BlendShapePreset.Joy, ["Angry"] = BlendShapePreset.Angry, ["Sorrow"] = BlendShapePreset.Sorrow,
            ["Fun"] = BlendShapePreset.Fun, ["Surprised"] = BlendShapePreset.Unknown,
        };

        // ------------------------------------------------------------------ resolution
        public static List<H7Expression> Resolve(H7Analysis a, H7VrmProfile p)
        {
            var result = new List<H7Expression>();
            var shapes = a.AllShapes.ToList();

            // mouth
            var visemePresets = new[] { BlendShapePreset.A, BlendShapePreset.I, BlendShapePreset.U, BlendShapePreset.E, BlendShapePreset.O };
            var visemeNames = new[] { "A", "I", "U", "E", "O" };
            for (var i = 0; i < 5; i++)
            {
                var e = new H7Expression { name = visemeNames[i], preset = visemePresets[i] };
                var shape = a.descriptorVisemes[i];
                e.source = shape != null ? "VRC descriptor" : null;
                if (shape == null)
                {
                    shape = FindShape(shapes, VisemeCandidates[i]);
                    if (shape != null) e.source = "name";
                }
                if (shape != null) e.values.Add(Value(a, shape, 100f, true));
                else AddArkitViseme(a, shapes, i, e);
                result.Add(e);
            }

            // blink
            var arkitBlinkL = FindShape(shapes, ArkitCandidates("eyeBlinkLeft"));
            var arkitBlinkR = FindShape(shapes, ArkitCandidates("eyeBlinkRight"));
            var blink = new H7Expression { name = "Blink", preset = BlendShapePreset.Blink };
            var blinkShape = a.descriptorBlink ?? FindShape(shapes, BlinkCandidates);
            if (blinkShape != null)
            {
                blink.values.Add(Value(a, blinkShape, 100f, true));
                blink.source = a.descriptorBlink != null ? "VRC descriptor" : "name";
            }
            else if (arkitBlinkL != null && arkitBlinkR != null)
            {
                blink.values.Add(Value(a, arkitBlinkL, 100f, true));
                blink.values.Add(Value(a, arkitBlinkR, 100f, true));
                blink.source = "ARKit";
            }
            result.Add(blink);

            var blinkL = new H7Expression { name = "Blink_L", preset = BlendShapePreset.Blink_L };
            var bl = FindShape(shapes, BlinkLCandidates) ?? arkitBlinkL;
            if (bl != null) { blinkL.values.Add(Value(a, bl, 100f, true)); blinkL.source = "name"; }
            result.Add(blinkL);
            var blinkR = new H7Expression { name = "Blink_R", preset = BlendShapePreset.Blink_R };
            var br = FindShape(shapes, BlinkRCandidates) ?? arkitBlinkR;
            if (br != null) { blinkR.values.Add(Value(a, br, 100f, true)); blinkR.source = "name"; }
            result.Add(blinkR);

            // emotions
            foreach (var key in H7VrmProfile.EmotionPresets)
            {
                var e = new H7Expression { name = key, preset = EmotionPresets[key] };
                var choice = p != null ? p.GetEmotion(key) : "";
                if (choice != "-")
                {
                    var clip = string.IsNullOrEmpty(choice) ? AutoEmotionClip(a, key) : a.faceClips.FirstOrDefault(c => c.name == choice);
                    if (clip != null)
                    {
                        e.values.AddRange(clip.values);
                        e.source = clip.name;
                    }
                    else if (string.IsNullOrEmpty(choice))
                    {
                        var shape = shapes.Where(s => a.faceRenderer != null && a.shapesByRenderer.TryGetValue(a.faceRenderer, out var fs) && fs.Contains(s))
                            .Where(s => !IsArkit(s)) // "fun" must not pick mouthFunnel, "smile" must not pick mouthSmileLeft
                            .FirstOrDefault(s => EmotionKeywords[key].Any(k => s.ToLowerInvariant().Contains(k.ToLowerInvariant())));
                        if (shape != null)
                        {
                            e.values.Add(Value(a, shape, 100f, false));
                            e.source = shape;
                        }
                    }
                }
                result.Add(e);
            }

            // eyes driven by blendshapes when there are no eye bones
            if (!a.eyeBones)
            {
                AddLook(result, a, shapes, "LookUp", BlendShapePreset.LookUp, new[] { "eyeLookUpLeft", "eyeLookUpRight" }, new[] { "LookUp", "Look_Up", "eye_up" });
                AddLook(result, a, shapes, "LookDown", BlendShapePreset.LookDown, new[] { "eyeLookDownLeft", "eyeLookDownRight" }, new[] { "LookDown", "Look_Down", "eye_down" });
                AddLook(result, a, shapes, "LookLeft", BlendShapePreset.LookLeft, new[] { "eyeLookOutLeft", "eyeLookInRight" }, new[] { "LookLeft", "Look_Left", "eye_left" });
                AddLook(result, a, shapes, "LookRight", BlendShapePreset.LookRight, new[] { "eyeLookInLeft", "eyeLookOutRight" }, new[] { "LookRight", "Look_Right", "eye_right" });
            }
            return result;
        }

        public static H7FaceClip AutoEmotionClip(H7Analysis a, string key)
        {
            var words = EmotionKeywords[key];
            return a.faceClips
                .Where(c => words.Any(w => c.name.ToLowerInvariant().Contains(w.ToLowerInvariant())))
                .OrderByDescending(c => c.values.Count)
                .FirstOrDefault();
        }

        public static List<H7Expression> PerfectSync(H7Analysis a)
        {
            var shapes = a.AllShapes.ToList();
            var list = new List<H7Expression>();
            foreach (var arkit in ArkitNames)
            {
                var shape = FindShape(shapes, ArkitCandidates(arkit));
                if (shape == null) continue;
                var e = new H7Expression { name = PerfectSyncName(arkit), preset = BlendShapePreset.Unknown, source = shape };
                e.values.Add(Value(a, shape, 100f, true));
                list.Add(e);
            }
            return list;
        }

        public static List<H7Expression> FaceClipExpressions(H7Analysis a, ICollection<string> usedNames)
        {
            var list = new List<H7Expression>();
            var signatures = new HashSet<string>();
            foreach (var clip in a.faceClips)
            {
                var signature = string.Join("|", clip.values.OrderBy(v => v.shape).Select(v => v.shape + "=" + v.weight.ToString("0")));
                if (!signatures.Add(signature)) continue;
                var name = "Face_" + H7Util.Key(clip.name);
                for (var i = 2; usedNames.Contains(name); i++) name = "Face_" + H7Util.Key(clip.name) + i;
                usedNames.Add(name);
                var e = new H7Expression { name = name, preset = BlendShapePreset.Unknown, source = clip.name };
                e.values.AddRange(clip.values);
                list.Add(e);
                if (list.Count >= 40) break;
            }
            return list;
        }

        private static void AddLook(List<H7Expression> result, H7Analysis a, List<string> shapes, string name,
            BlendShapePreset preset, string[] arkit, string[] names)
        {
            var e = new H7Expression { name = name, preset = preset };
            var direct = FindShape(shapes, names);
            if (direct != null)
            {
                e.values.Add(Value(a, direct, 100f, true));
                e.source = "name";
            }
            else
            {
                foreach (var k in arkit)
                {
                    var s = FindShape(shapes, ArkitCandidates(k));
                    if (s != null) e.values.Add(Value(a, s, 100f, true));
                }
                if (e.values.Count > 0) e.source = "ARKit";
            }
            if (e.values.Count > 0) result.Add(e);
        }

        private static void AddArkitViseme(H7Analysis a, List<string> shapes, int index, H7Expression e)
        {
            // Avatars without visemes but with face tracking: approximate the vowels.
            (string arkit, float w)[][] recipes =
            {
                new[] { ("jawOpen", 70f), ("mouthFunnel", 10f) },                                  // A
                new[] { ("jawOpen", 20f), ("mouthStretchLeft", 60f), ("mouthStretchRight", 60f) },  // I
                new[] { ("jawOpen", 15f), ("mouthPucker", 80f) },                                  // U
                new[] { ("jawOpen", 40f), ("mouthStretchLeft", 35f), ("mouthStretchRight", 35f) },  // E
                new[] { ("jawOpen", 50f), ("mouthFunnel", 70f) },                                  // O
            };
            foreach (var (arkit, w) in recipes[index])
            {
                var s = FindShape(shapes, ArkitCandidates(arkit));
                if (s != null) e.values.Add(Value(a, s, w, true));
            }
            if (e.values.Count > 0) e.source = "ARKit (approx.)";
        }

        private static H7ShapeValue Value(H7Analysis a, string shape, float weight, bool anyMesh)
        {
            var renderer = a.faceRenderer != null && a.shapesByRenderer.TryGetValue(a.faceRenderer, out var fs) && fs.Contains(shape)
                ? a.faceRenderer
                : a.shapesByRenderer.FirstOrDefault(kv => kv.Value.Contains(shape)).Key;
            return new H7ShapeValue { renderer = renderer, shape = shape, weight = weight, anyMesh = anyMesh };
        }
    }
}
