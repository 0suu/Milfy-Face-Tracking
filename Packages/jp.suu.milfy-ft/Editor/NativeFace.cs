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
        internal const string SuppressExpressions = "MilfyFT/SuppressExpressions";
        internal const string EyesSet = "Milfy FT Eyes";
        internal const string FaceSet = "Milfy FT Full";
        internal const string VoiceSet = "Milfy FT Voice";

        internal const string TongueAmount = "clamp((TongueOut - 0.1) / 0.9, 0, 1)";
        internal const string JawOpening = "clamp(JawOpen - MouthClosed, 0, 1)";

        // Hold tongue_1 through 15%, reach tongue_2 at 45%, then blend toward tongue_3.
        private const string ToNormal = "clamp((" + JawOpening + " - 0.15) / 0.30, 0, 1)";
        private const string ToWide = "clamp((" + JawOpening + " - 0.45) / 0.55, 0, 1)";
        // The stock poses correspond to 0%, 25% and 100% opening for lip width and tip clearance.
        internal const string TongueOpening = "(0.25 * " + ToNormal + " + 0.75 * " + ToWide + ")";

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
                if (key is Key.MouthStretchLeft or Key.MouthStretchRight)
                    set.faceTrackingBlendshapeMultipliers[(int)key] = 0.6f;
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

            // The stock poses include teeth, jaw and lips. Crossfade the tracked jaw out once,
            // even if the tracker is sending both JawOpen and MouthClosed.
            const string amount = TongueAmount;
            const string jaw = JawOpening;
            Behavior(FaceSet, Target.LimitBlendshapeMax, "JawOpen", $"JawOpen * (1 - {amount})");
            Behavior(FaceSet, Target.LimitBlendshapeMax, "MouthClosed", $"min(MouthClosed, JawOpen) * (1 - {amount})");
            Behavior(FaceSet, Target.ApplyToBlendshape, "tongue_1", $"{amount} * (1 - {ToNormal})");
            Behavior(FaceSet, Target.ApplyToBlendshape, "tongue_2", $"{amount} * ({ToNormal} - {ToWide})");
            Behavior(FaceSet, Target.ApplyToBlendshape, "tongue_3", $"{amount} * {ToWide}");

            // Keep only the tucked rest frame of TongueOut. Lift the tip over the lower lip
            // in transit, with no extra translation or rotation at either endpoint.
            const string lift = "max(0, 1 - abs(TongueOut - 0.55) / 0.45)";
            Behavior(FaceSet, Target.ApplyToBlendshape, "TongueOut", $"0.25 * (1 - {amount})");
            Behavior(FaceSet, Target.ApplyToBlendshape, "tongue_position_up", $"0.35 * {lift}");
            Behavior(FaceSet, Target.ApplyToBlendshape, "tongue_angle_up", $"0.4 * {lift}");

            const string tip = "clamp((TongueOut - 0.7) / 0.3, 0, 1)";
            foreach (string side in new[] { "Left", "Right" })
            {
                string opposite = side == "Left" ? "Right" : "Left";
                string bend = $"(Tongue{side} - Tongue{opposite}) * {tip}";
                Behavior(FaceSet, Target.ApplyToBlendshape, "Tongue" + side, $"0.8 * {bend}");
                Behavior(FaceSet, Target.LimitBlendshapeMax, "MouthLowerDown" + side, $"1 - 0.8 * {amount}");
            }
            Behavior(FaceSet, Target.ApplyToBlendshape, "TongueUp", $"(TongueUp - TongueDown) * {tip} * (0.32 + 0.42 * {TongueOpening})");
            Behavior(FaceSet, Target.ApplyToBlendshape, "TongueDown", $"(TongueDown - TongueUp) * {tip}");

            // All four funnel keys share one shape. Reserve its actual contribution before
            // allowing the visemes and pucker to narrow the same lip corners.
            const string lipLimit = "(0.45 - TongueOut) / 0.35";
            const string funnel = "max(max(LipFunnelUpperLeft, LipFunnelUpperRight), max(LipFunnelLowerLeft, LipFunnelLowerRight))";
            const string funnelLimit = "min(1 - " + jaw + ", " + lipLimit + ")";
            const string rounded = "min(" + funnel + ", " + funnelLimit + ")";
            Behavior(FaceSet, Target.LimitBlendshapeMax, "LipFunnel", funnelLimit);
            // Keep some clearance in the upper lip as both funnel and pucker pull it inward.
            const string puckerLimit = "min(1 - 1.35 * " + rounded + ", " + lipLimit + ")";
            Behavior(FaceSet, Target.LimitBlendshapeMax, "LipPucker", puckerLimit);

            // The stock ou also narrows the mouth. Keep the tighter of the jaw and pucker limits.
            const string pucker = "max(max(LipPuckerUpperLeft, LipPuckerUpperRight), max(LipPuckerLowerLeft, LipPuckerLowerRight))";
            string ou = avatar.VisemeBlendShapes[(int)VRC_AvatarDescriptor.Viseme.ou];
            foreach (string shape in avatar.VisemeBlendShapes.Distinct())
            {
                string reserve = shape == ou ? $"max({jaw}, 0.5 * min({pucker}, {puckerLimit}))" : jaw;
                Behavior(FaceSet, Target.LimitBlendshapeMax, shape, $"min(1 - {reserve} - {rounded}, {lipLimit})");
            }
            foreach (string shape in new[] { "MouthLeft", "MouthRight", "JawLeft", "JawRight", "JawForward" })
                Behavior(FaceSet, Target.LimitBlendshapeMax, shape, "max(0.35, 1.1 - TongueOut)");

            // Fade only the lid offsets near full closure. Eye rotation stays with Eye Look.
            foreach (string side in new[] { "Left", "Right" })
            foreach (string direction in new[] { "Up", "Down" })
            {
                string look = "EyeLook" + direction + side;
                Behavior(EyesSet, Target.LimitBlendshapeMax, look, $"{look} * clamp(4 * (1 - EyeClosed{side}), 0, 1)");
            }

            void Behavior(string set, Target target, string shape, string expression)
            {
                if (body.sharedMesh.GetBlendShapeIndex(shape) < 0)
                    throw new InvalidOperationException($"MilfyのBodyに必要な形状 {shape} がありません。");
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
            Key.MouthFrownLeft => "MouthSadLeft",
            Key.MouthFrownRight => "MouthSadRight",
            Key.MouthStretchLeft => "mouth_wide_L",
            Key.MouthStretchRight => "mouth_wide_R",
            Key.LipPuckerUpperLeft or Key.LipPuckerUpperRight or Key.LipPuckerLowerLeft or Key.LipPuckerLowerRight => "LipPucker",
            Key.LipFunnelUpperLeft or Key.LipFunnelUpperRight or Key.LipFunnelLowerLeft or Key.LipFunnelLowerRight => "LipFunnel",
            _ => key.ToString()
        };
    }
}
