using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using nadena.dev.ndmf.fluent;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using Avatar = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor;
using EyeRotations = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations;
using Weight = VRC.SDKBase.VRC_AnimatorFaceTrackingBlendshapesSet;

[assembly: ExportsPlugin(typeof(Suu.MilfyFT.Editor.NativeFacePlugin))]

namespace Suu.MilfyFT.Editor
{
    internal sealed class NativeFacePlugin : Plugin<NativeFacePlugin>
    {
        public override string QualifiedName => "jp.suu.milfy-ft.native";
        public override string DisplayName => "Milfy FT";
        private const string EyeInput = "UserEyeTracking";

        protected override void Configure()
        {
            InPhase(BuildPhase.Transforming)
                .WithRequiredExtension(typeof(AnimatorServicesContext), sequence => sequence
                    .AfterPlugin("nadena.dev.modular-avatar")
                    .Run("Separate tracked features from gestures", context =>
                    {
                        var avatar = context.AvatarRootObject.GetComponent<Avatar>();
                        if (!IsConfigured(avatar)) return;
                        var controllers = context.Extension<AnimatorServicesContext>().ControllerContext;
                        var fx = controllers.Controllers[Avatar.AnimLayerType.FX];
                        Install(fx, controllers.GetAllControllers(), avatar);
                        AddTongueWidthCorrection(avatar);
                    }));
        }

        internal static bool IsConfigured(Avatar avatar)
        {
            if (!avatar || !avatar.enableFaceTracking) return false;
            var sets = avatar.faceTrackingBlendshapesSetList.Select(s => s.setName).ToHashSet();
            return sets.Contains(NativeFace.EyesSet) && sets.Contains(NativeFace.FaceSet) && sets.Contains(NativeFace.VoiceSet);
        }

        internal static void Install(VirtualAnimatorController fx, IEnumerable<VirtualAnimatorController> controllers, Avatar avatar)
        {
            var body = avatar.VisemeSkinnedMesh;
            if (!body || !body.sharedMesh || !avatar.faceTrackingMeshes.Contains(body))
                throw new InvalidOperationException("Milfy FTのFace TrackingとVisemeに同じBodyを指定してください。");
            AdjustStockGaze(avatar);
            string path = AnimationUtility.CalculateTransformPath(body.transform, avatar.transform);
            var eyes = VirtualClip.Create("Milfy FT Eye Mask");
            var mouth = VirtualClip.Create("Milfy FT Mouth Mask");
            var shapes = new HashSet<string> { "eye_blink_1" };
            // A customized resting pose may never appear in any gesture clip.
            for (int i = 0; i < body.sharedMesh.blendShapeCount; i++)
            {
                string name = body.sharedMesh.GetBlendShapeName(i);
                if (IsMouthPose(name) && body.GetBlendShapeWeight(i) != 0) shapes.Add(name);
            }
            foreach (var controller in controllers)
            foreach (var node in controller.AllReachableNodes())
            {
                var behaviors = node switch
                {
                    VirtualState state => state.Behaviours,
                    VirtualStateMachine machine => machine.Behaviours,
                    _ => null
                };
                if (behaviors == null) continue;
                bool facial = node is VirtualState { Motion: { } motion } && CollectShapes(motion, path, shapes);
                foreach (var control in behaviors.OfType<VRCAnimatorTrackingControl>())
                {
                    // Only the mode layer owns gaze, including after idle and AFK transitions.
                    control.trackingEyes = VRC_AnimatorTrackingControl.TrackingType.NoChange;
                    // A different state may have stopped the mouth. Keep explicit restores even on facial clips.
                    if (facial && control.trackingHead == VRC_AnimatorTrackingControl.TrackingType.NoChange &&
                        control.trackingMouth == VRC_AnimatorTrackingControl.TrackingType.Animation)
                        control.trackingMouth = VRC_AnimatorTrackingControl.TrackingType.NoChange;
                }
            }
            // Never strip original motions. At weight zero the gesture layers work normally.
            bool hasRestPose = false;
            foreach (string name in shapes)
            {
                int index = body.sharedMesh.GetBlendShapeIndex(name);
                if (index < 0) continue;
                float value = body.GetBlendShapeWeight(index);
                bool fade = value != 0 && IsMouthPose(name);
                hasRestPose |= fade;
                var clip = IsEyeMovement(name) ? eyes : mouth;
                clip.SetFloatCurve(path, typeof(SkinnedMeshRenderer), "blendShape." + name,
                    fade ? AnimationCurve.Linear(0, value, 1, 0) : AnimationCurve.Constant(0, 1, value));
            }

            // Match Milfy's Write Defaults setting so releasing a gesture restores the original face.
            var eyeMask = Mask(fx, eyes);
            fx.SetParameter(NativeFace.Mode, new AnimatorControllerParameter
            {
                name = NativeFace.Mode, type = AnimatorControllerParameterType.Int, defaultInt = NativeFace.Full
            });
            foreach (string parameter in new[] { NativeFace.Voice, NativeFace.SuppressExpressions })
            {
                fx.SetParameter(parameter, new AnimatorControllerParameter
                {
                    name = parameter, type = AnimatorControllerParameterType.Bool, defaultBool = true
                });
            }
            var mouthMask = hasRestPose ? RestingMouth(fx, mouth, avatar) : Mask(fx, mouth);
            fx.SetParameter(EyeInput, new AnimatorControllerParameter { name = EyeInput, type = AnimatorControllerParameterType.Bool });
            var modes = fx.AddLayer(LayerPriority.Default, "Milfy FT Mode").StateMachine;
            // Changing gesture masks must not restart eye tracking or the native blendshape sets.
            var masks = fx.AddLayer(LayerPriority.Default, "Milfy FT Gesture Masks").StateMachine;
            var suppress = Flag(NativeFace.SuppressExpressions, true);
            foreach (int mode in new[] { NativeFace.Full, NativeFace.EyesOnly })
            {
                bool full = mode == NativeFace.Full;
                string name = full ? "Full" : "Eyes";
                var selected = Mode(AnimatorConditionMode.Equals, mode);
                SetMasks(State(masks, name, selected, suppress), true, full);
                foreach (bool input in new[] { false, true })
                {
                    var state = State(modes, name + (input ? "" : " (no eye data)"), selected, Flag(EyeInput, input));
                    Tracking(state, true, full, input);
                }
            }
            // Pressing a selected toggle again writes zero. Treat that like Off.
            var notFull = Mode(AnimatorConditionMode.NotEqual, NativeFace.Full);
            var notEyes = Mode(AnimatorConditionMode.NotEqual, NativeFace.EyesOnly);
            Tracking(State(modes, "Off", notFull, notEyes), false, false, false);
            SetMasks(State(masks, "Off", notFull, notEyes, suppress), false, false);
            SetMasks(State(masks, "Allow expressions", Flag(NativeFace.SuppressExpressions, false)), false, false);

            void SetMasks(VirtualState state, bool maskEyes, bool maskMouth)
            {
                LayerWeight(state, eyeMask, maskEyes);
                LayerWeight(state, mouthMask, maskMouth);
            }

            var voice = fx.AddLayer(LayerPriority.Default, NativeFace.VoiceSet).StateMachine;
            foreach (bool enabled in new[] { true, false })
            {
                var state = State(voice, enabled ? "On" : "Off", Flag(NativeFace.Voice, enabled));
                SetWeights(state, WeightFor(NativeFace.VoiceSet, enabled));
            }
        }

        // Native /tracking/face/v1 scales gaze by the descriptor's eye angles. Milfy's
        // stock range is for automatic glances. Preserve the whole set if customized.
        private static void AdjustStockGaze(Avatar avatar)
        {
            var eyes = avatar.customEyeLookSettings;
            if (!avatar.enableEyeLook || !eyes.leftEye || !eyes.rightEye ||
                eyes.eyeGazeMode != Avatar.CustomEyeLookSettings.EyeGazeMode.Both) return;

            bool Matches(EyeRotations pair, Quaternion expected) =>
                pair != null && pair.linked && Quaternion.Angle(pair.left, expected) < 0.05f &&
                Quaternion.Angle(pair.right, expected) < 0.05f;

            if (!Matches(eyes.eyesLookingStraight, Quaternion.identity) ||
                !Matches(eyes.eyesLookingLeft, Quaternion.Euler(0, -11, 0)) ||
                !Matches(eyes.eyesLookingRight, Quaternion.Euler(0, 11, 0)) ||
                !Matches(eyes.eyesLookingUp, Quaternion.Euler(-9.425f, 0, 0)) ||
                !Matches(eyes.eyesLookingDown, Quaternion.Euler(9.716f, 0, 0))) return;

            EyeRotations Linked(Quaternion q) => new EyeRotations { linked = true, left = q, right = q };
            eyes.eyesLookingLeft = Linked(Quaternion.Euler(0, -32, 0));
            eyes.eyesLookingRight = Linked(Quaternion.Euler(0, 32, 0));
            eyes.eyesLookingUp = Linked(Quaternion.Euler(-27, 0, 0));
            eyes.eyesLookingDown = Linked(Quaternion.Euler(24, 0, 0));
            avatar.customEyeLookSettings = eyes;
        }

        internal static void AddTongueWidthCorrection(Avatar avatar)
        {
            const string correction = "MilfyFT_TongueMouthWidth";
            var body = avatar.VisemeSkinnedMesh;
            var source = body.sharedMesh;
            if (!avatar.faceTrackingParameterBehaviors.Any(b => b.weightBlendSetName == NativeFace.FaceSet &&
                    b.targetMode == Avatar.ParameterBehaviorTargetMode.ApplyToBlendshape && b.targetBlendshapeName == "tongue_2") ||
                source.GetBlendShapeIndex(correction) >= 0) return;

            int pose = source.GetBlendShapeIndex("tongue_2");
            int lift = source.GetBlendShapeIndex("tongue_position_up");
            if (pose < 0 || lift < 0) return;

            // Milfy's tongue lift isolates the tongue. Undo only the lateral spread of the lips.
            var delta = new Vector3[source.vertexCount];
            var tongue = new Vector3[source.vertexCount];
            source.GetBlendShapeFrameVertices(pose, 0, delta, null, null);
            source.GetBlendShapeFrameVertices(lift, 0, tongue, null, null);
            // Only the outer quarter of the spread is at the corners. Keep the inner lip clear.
            float peak = delta.Max(v => Mathf.Abs(v.x));
            for (int i = 0; i < delta.Length; i++)
            {
                float x = delta[i].x;
                float corner = Mathf.InverseLerp(0.75f * peak, peak, Mathf.Abs(x));
                delta[i] = tongue[i].sqrMagnitude > 0 ? Vector3.zero : Vector3.left * (Mathf.Sign(x) * peak * corner);
            }

            var mesh = UnityEngine.Object.Instantiate(source);
            mesh.name = source.name;
            mesh.AddBlendShapeFrame(correction, 100, delta, null, null);
            ObjectRegistry.RegisterReplacedObject(source, mesh);
            body.sharedMesh = mesh;
            avatar.faceTrackingParameterBehaviors.Add(new Avatar.FaceTrackingParameterBehavior
            {
                targetMode = Avatar.ParameterBehaviorTargetMode.ApplyToBlendshape,
                targetBlendshapeName = correction, weightBlendSetName = NativeFace.FaceSet,
                combineMode = Avatar.ParameterBehaviorCombineMode.Custom,
                customExpression = $"0.35 * {NativeFace.TongueAmount} * clamp(({NativeFace.TongueOpening} - 0.1) / 0.45, 0, 1)"
            });
        }

        private static bool CollectShapes(VirtualMotion motion, string path, HashSet<string> shapes)
        {
            bool facial = false;
            foreach (var clip in motion.AllReachableNodes().OfType<VirtualClip>())
            foreach (var binding in clip.GetFloatCurveBindings())
            {
                if (binding.type != typeof(SkinnedMeshRenderer) || binding.path != path ||
                    !binding.propertyName.StartsWith("blendShape.", StringComparison.Ordinal)) continue;
                string name = binding.propertyName.Substring("blendShape.".Length);
                if (!IsEyeMovement(name) && !IsFullFaceMovement(name)) continue;
                shapes.Add(name);
                facial = true;
            }
            return facial;
        }

        private static bool IsMouthPose(string name) =>
            name.StartsWith("mouth_", StringComparison.Ordinal) &&
            !name.StartsWith("mouth_wide", StringComparison.Ordinal) &&
            !name.StartsWith("mouth_narrow", StringComparison.Ordinal) &&
            !name.StartsWith("mouth_yaeba", StringComparison.Ordinal) &&
            !name.StartsWith("mouth_yodare", StringComparison.Ordinal);

        private static VirtualLayer RestingMouth(VirtualAnimatorController fx, VirtualClip clip, Avatar avatar)
        {
            string Peak(IEnumerable<string> inputs) => inputs.Aggregate((a, b) => $"max({a}, {b})");
            string tracking = Peak(new[]
            {
                NativeFace.JawOpening, NativeFace.TongueAmount,
                "MouthCornerPullLeft", "MouthCornerPullRight", "MouthCornerSlantLeft", "MouthCornerSlantRight",
                "MouthFrownLeft", "MouthFrownRight", "MouthStretchLeft", "MouthStretchRight",
                "MouthLowerDownLeft", "MouthLowerDownRight",
                "LipFunnelUpperLeft", "LipFunnelUpperRight", "LipFunnelLowerLeft", "LipFunnelLowerRight",
                "LipPuckerUpperLeft", "LipPuckerUpperRight", "LipPuckerLowerLeft", "LipPuckerLowerRight"
            });
            // Exclude silence. A muted viseme layer must not erase a customized resting pose.
            string speech = Peak(Enumerable.Range(1, (int)VRC_AvatarDescriptor.Viseme.Count - 1)
                .Select(i => Avatar.GetFaceTrackingVisemeInputName((VRC_AvatarDescriptor.Viseme)i)));
            var layer = fx.AddLayer(new LayerPriority(2000), clip.Name);
            foreach (bool voice in new[] { true, false })
            {
                string output = voice ? "MilfyFT/MouthWithVoice" : "MilfyFT/MouthActivity";
                string activity = voice ? $"max({tracking}, {speech})" : tracking;
                avatar.faceTrackingParameterBehaviors.Add(new Avatar.FaceTrackingParameterBehavior
                {
                    targetMode = Avatar.ParameterBehaviorTargetMode.ForwardToAnimator,
                    outputParameterName = output, combineMode = Avatar.ParameterBehaviorCombineMode.Custom,
                    customExpression = $"clamp(({activity} - 0.05) / 0.45, 0, 1)"
                });
                fx.SetParameter(output, new AnimatorControllerParameter { name = output, type = AnimatorControllerParameterType.Float });
                var state = State(layer.StateMachine, voice ? "With voice" : "Tracking only", Flag(NativeFace.Voice, voice));
                state.Motion = clip;
                state.TimeParameter = output;
            }
            return layer;
        }

        private static VirtualLayer Mask(VirtualAnimatorController fx, VirtualClip clip)
        {
            var layer = fx.AddLayer(new LayerPriority(2000), clip.Name);
            var state = layer.StateMachine.AddState("Neutral", clip);
            state.WriteDefaultValues = true;
            layer.StateMachine.DefaultState = state;
            return layer;
        }

        private static AnimatorCondition Mode(AnimatorConditionMode comparison, int mode) =>
            new AnimatorCondition { parameter = NativeFace.Mode, mode = comparison, threshold = mode };

        private static AnimatorCondition Flag(string name, bool value) => new AnimatorCondition
        {
            parameter = name, mode = value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot
        };

        private static VirtualState State(VirtualStateMachine machine, string name, params AnimatorCondition[] conditions)
        {
            var state = machine.AddState(name);
            state.WriteDefaultValues = true;
            machine.DefaultState ??= state;
            var transition = VirtualStateTransition.Create();
            transition.SetDestination(state);
            transition.CanTransitionToSelf = false;
            transition.Duration = 0;
            transition.ExitTime = null;
            transition.Conditions = transition.Conditions.AddRange(conditions);
            machine.AnyStateTransitions = machine.AnyStateTransitions.Add(transition);
            return state;
        }

        private static void Tracking(VirtualState state, bool active, bool full, bool eyeInput)
        {
            SetWeights(state, WeightFor(NativeFace.EyesSet, eyeInput), WeightFor(NativeFace.FaceSet, full));
            var tracking = ScriptableObject.CreateInstance<VRCAnimatorTrackingControl>();
            tracking.trackingEyes = active ? VRC_AnimatorTrackingControl.TrackingType.Tracking
                                           : VRC_AnimatorTrackingControl.TrackingType.Animation;
            state.Behaviours = state.Behaviours.Add(tracking);
        }

        private static void LayerWeight(VirtualState state, VirtualLayer layer, bool enabled)
        {
            var control = ScriptableObject.CreateInstance<VRCAnimatorLayerControl>();
            control.playable = VRC_AnimatorLayerControl.BlendableLayer.FX;
            control.layer = layer.VirtualLayerIndex;
            control.goalWeight = enabled ? 1 : 0;
            control.blendDuration = 0;
            state.Behaviours = state.Behaviours.Add(control);
        }

        private static Weight.BlendSet WeightFor(string name, bool enabled) => new Weight.BlendSet
        {
            type = Weight.SourceType.Value, blendshapesSetName = name, weight = enabled ? 1 : 0, lerpSpeed = 0
        };

        private static void SetWeights(VirtualState state, params Weight.BlendSet[] weights)
        {
            var set = ScriptableObject.CreateInstance<VRCAnimatorFaceTrackingBlendshapesSet>();
            set.blendSets = weights.ToList();
            state.Behaviours = state.Behaviours.Add(set);
        }

        internal static bool IsEyeMovement(string s) => s switch
        {
            "eye_shiitake" or "eye_uruuru" or "eye_heart" or "eye_guruguru" or "eye_white" or "eye_deadeye" => false,
            "はちゅ目" or "eye_op_type_1_zito" or "pupil_up" or "pupil_down" or "vrc.blink" or "vrc.looking_up" or "vrc.looking_down" or "まばたき" or "なごみ" or "笑い" or "はぅ" or "びっくり" or "じと目" or "ｷﾘｯ" => true,
            _ => s.StartsWith("ウィンク", StringComparison.Ordinal) || s.StartsWith("ｳｨﾝｸ", StringComparison.Ordinal) ||
                 (s.StartsWith("eye_", StringComparison.Ordinal) && !s.StartsWith("eye_op_", StringComparison.Ordinal)) ||
                 s.StartsWith("eyelid_", StringComparison.Ordinal) || s.StartsWith("lower_eyelid_", StringComparison.Ordinal) ||
                 s.StartsWith("Eye", StringComparison.Ordinal)
        };

        private static bool IsFullFaceMovement(string s) => s switch
        {
            "あ" or "い" or "う" or "え" or "お" or "Λ" or "▲" or "ワ" or "ω" or "ω□" or "□" or "はんっ！" or "ん" or
            "ぺろっ" or "にやり" or "にっこり" or "口角上げ" or "口角下げ" or "口横広げ" or "真面目" or "困る" or
            "にこり" or "怒り" or "上" or "下" or
            "TongueOut" or "TongueLeft" or "TongueRight" or "TongueUp" or "TongueDown" => true,
            _ => s.StartsWith("mouth_", StringComparison.Ordinal) || s.StartsWith("tongue_", StringComparison.Ordinal) ||
                 s.StartsWith("eyebrow_", StringComparison.Ordinal) || s.StartsWith("face_cheek_puku", StringComparison.Ordinal) ||
                 s.StartsWith("vrc.v_", StringComparison.Ordinal) || s.StartsWith("Jaw", StringComparison.Ordinal) ||
                 s.StartsWith("Mouth", StringComparison.Ordinal) || s.StartsWith("Lip", StringComparison.Ordinal) ||
                 s.StartsWith("Brow", StringComparison.Ordinal) || s.StartsWith("Cheek", StringComparison.Ordinal)
        };
    }
}
