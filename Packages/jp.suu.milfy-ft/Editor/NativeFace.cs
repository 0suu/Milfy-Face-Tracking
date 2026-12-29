using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDKBase;
using Avatar = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor;
using Key = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.FaceTrackingKey;
using Target = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.ParameterBehaviorTargetMode;
using Set = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.FaceTrackingBlendshapesSet;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Suu.MilfyFT.Editor.Tests")]

namespace Suu.MilfyFT.Editor
{
    internal static class NativeFace
    {
        internal const string Mode = "MilfyFT/Mode";
        internal const int Full = 1, EyesOnly = 2, Off = 3;
        internal const string Voice = "MilfyFT/Voice";
        internal const string EyesSet = "Milfy FT Eyes";
        internal const string FaceSet = "Milfy FT Full";
        internal const string VoiceSet = "Milfy FT Voice";

        internal static bool ValidVisemes(Avatar avatar)
        {
            var mesh = avatar.VisemeSkinnedMesh.sharedMesh;
            return avatar.VisemeBlendShapes?.Length == (int)VRC_AvatarDescriptor.Viseme.Count &&
                   avatar.VisemeBlendShapes.All(s => !string.IsNullOrEmpty(s) && mesh.GetBlendShapeIndex(s) >= 0);
        }

        internal static void Configure(Avatar avatar)
        {
            var body = avatar.VisemeSkinnedMesh;
            if (!ValidVisemes(avatar))
                throw new InvalidOperationException("Milfyの音声用口形15個を確認してください。");

            var eyes = NewSet(EyesSet, 0);
            var face = NewSet(FaceSet, 1);
            var voice = NewSet(VoiceSet, 1);
            voice.visemeBlendshapeNames = avatar.VisemeBlendShapes.ToArray();
            // The SDK takes the strongest contribution when several keys share a target.
            foreach (Key key in Enum.GetValues(typeof(Key)))
            {
                if (key is Key.Max or Key.TongueOut or Key.TongueLeft or Key.TongueRight or Key.TongueUp or Key.TongueDown)
                    continue;
                string shape = MilfyShape(key);
                if (body.sharedMesh.GetBlendShapeIndex(shape) < 0) continue;
                var set = shape.StartsWith("Eye", StringComparison.Ordinal) ? eyes : face;
                set.faceTrackingBlendshapeNames[(int)key] = shape;
            }
            // The left and right brow shapes already include the shared BrowInnerUp movement.
            avatar.enableFaceTracking = true;
            avatar.useAllTrackingKeys = true;
            avatar.faceTrackingMeshes = new List<SkinnedMeshRenderer> { body };
            avatar.faceTrackingBlendshapesSetList = new List<Set> { eyes, face, voice };
            avatar.faceTrackingParameterBehaviors = new List<Avatar.FaceTrackingParameterBehavior>();
            foreach (string side in new[] { "Left", "Right" })
                Behavior(EyesSet, Target.ApplyToBlendshape, "EyeClosedSquintCorrective" + side,
                    $"EyeClosed{side} * EyeSquint{side}");

            // Bend the tip only during the final third, after it has passed through the lips.
            const string tip = "clamp((TongueOut - 0.7) / 0.3, 0, 1)";
            const string lowerLip = "0.32 * clamp(1 - JawOpen + MouthClosed, 0, 1) * clamp((TongueOut - 0.4) / 0.6, 0, 1)";
            foreach (var (direction, opposite) in new[] { ("Left", "Right"), ("Right", "Left"), ("Up", "Down"), ("Down", "Up") })
            {
                string bend = $"(Tongue{direction} - Tongue{opposite}) * {tip}";
                Behavior(FaceSet, Target.ApplyToBlendshape, "Tongue" + direction, bend);
                // Make room on the same side without adding to an already lowered lip.
                if (direction is "Left" or "Right")
                    Behavior(FaceSet, Target.LimitBlendshapeMin, "MouthLowerDown" + direction,
                        $"{lowerLip} + 0.36 * max(0, {bend})");
            }

            // At 25% the tip rests just behind the lower teeth. The next frames lift, extend, then bend it.
            Behavior(FaceSet, Target.ApplyToBlendshape, "TongueOut", "0.25 + 0.75 * max(0, (TongueOut - 0.1) / 0.9)");
            // On Milfy, MouthClosed is the inverse of JawOpen. The SDK clamps both limits to [0, 1].
            // Share the ramp so a closing mouth cannot cancel the first part of the opening.
            const string opening = "clamp((TongueOut - 0.1) * 1.6, 0, 0.32)";
            Behavior(FaceSet, Target.LimitBlendshapeMin, "JawOpen", opening);
            Behavior(FaceSet, Target.LimitBlendshapeMax, "MouthClosed", $"JawOpen - {opening}");

            // Visemes and LipFunnel also lower the tongue. Leave only the opening the jaw hasn't used.
            const string lipLimit = "(0.45 - TongueOut) / 0.35";
            foreach (string shape in avatar.VisemeBlendShapes.Append("LipFunnel").Distinct())
                Behavior(FaceSet, Target.LimitBlendshapeMax, shape, $"min(1 - JawOpen + MouthClosed, {lipLimit})");
            Behavior(FaceSet, Target.LimitBlendshapeMax, "LipPucker", lipLimit);
            foreach (string shape in new[] { "MouthLeft", "MouthRight", "JawLeft", "JawRight", "JawForward" })
                Behavior(FaceSet, Target.LimitBlendshapeMax, shape, "max(0.35, 1.1 - TongueOut)");

            void Behavior(string set, Target target, string shape, string expression)
            {
                avatar.faceTrackingParameterBehaviors.Add(new Avatar.FaceTrackingParameterBehavior
                {
                    targetMode = target, targetBlendshapeName = shape, weightBlendSetName = set,
                    combineMode = Avatar.ParameterBehaviorCombineMode.Custom, customExpression = expression
                });
            }

            avatar.lipSync = VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShapeFaceTracking;
            avatar.visemeDampenMode = Avatar.VisemeDampenMode.DampenVisemes;
            avatar.visemeDampenAmount = 1;
            avatar.enableEyeLook = true;
            avatar.customEyeLookSettings.eyeGazeMode = Avatar.CustomEyeLookSettings.EyeGazeMode.Both;
            avatar.customEyeLookSettings.eyelidType = Avatar.EyelidType.FaceTracking;
        }

        private static Set NewSet(string name, float weight)
        {
            int keys = (int)Key.Max;
            int visemes = (int)VRC_AvatarDescriptor.Viseme.Count;
            return new Set
            {
                setName = name, setWeight = weight,
                faceTrackingBlendshapeNames = Enumerable.Repeat("", keys).ToArray(),
                faceTrackingBlendshapeMultipliers = Enumerable.Repeat(1f, keys).ToArray(),
                visemeBlendshapeNames = Enumerable.Repeat("", visemes).ToArray(),
                visemeBlendshapeMultipliers = Enumerable.Repeat(1f, visemes).ToArray()
            };
        }

        private static string MilfyShape(Key key) => key switch
        {
            Key.BrowLowererLeft or Key.BrowPinchLeft => "BrowDownLeft",
            Key.BrowLowererRight or Key.BrowPinchRight => "BrowDownRight",
            Key.MouthUpperLeft or Key.MouthLowerLeft => "MouthLeft",
            Key.MouthUpperRight or Key.MouthLowerRight => "MouthRight",
            Key.MouthCornerPullLeft or Key.MouthCornerSlantLeft => "MouthSmileLeft",
            Key.MouthCornerPullRight or Key.MouthCornerSlantRight => "MouthSmileRight",
            Key.MouthFrownLeft or Key.MouthStretchLeft => "MouthSadLeft",
            Key.MouthFrownRight or Key.MouthStretchRight => "MouthSadRight",
            Key.LipPuckerUpperLeft or Key.LipPuckerUpperRight or Key.LipPuckerLowerLeft or Key.LipPuckerLowerRight => "LipPucker",
            Key.LipFunnelUpperLeft or Key.LipFunnelUpperRight or Key.LipFunnelLowerLeft or Key.LipFunnelLowerRight => "LipFunnel",
            _ => key.ToString()
        };
    }
}
