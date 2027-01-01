using System;
using System.Linq;
using nadena.dev.modular_avatar.core;
using nadena.dev.ndmf.animator;
using NUnit.Framework;
using Suu.MilfyFT.Editor;
using Triturbo.BlendShapeShare.BlendShapeData;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDKBase;
using Object = UnityEngine.Object;
using Avatar = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor;
using EyeRotations = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations;
using Tracking = VRC.SDKBase.VRC_AnimatorTrackingControl.TrackingType;
using Key = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.FaceTrackingKey;

namespace Suu.MilfyFT.Tests
{
    public sealed class NativeFaceTests
    {
        private Avatar avatar;
        private Mesh mesh;
        private VirtualAnimatorController fx;
        private string[] shapes;
        private static readonly string[] StockStretch = { "mouth_wide_L", "mouth_wide_R" };
        private static readonly string[] StockTongue = { "tongue_1", "tongue_2", "tongue_3", "tongue_position_up", "tongue_angle_up" };

        [SetUp]
        public void Setup()
        {
            avatar = new GameObject("Avatar").AddComponent<Avatar>();
            var body = new GameObject("Body").AddComponent<SkinnedMeshRenderer>();
            body.transform.SetParent(avatar.transform);
            avatar.VisemeSkinnedMesh = body;
            avatar.VisemeBlendShapes = Enumerable.Range(0, 15).Select(i => "vrc.v_" + i).ToArray();
            shapes = AssetDatabase.LoadAssetAtPath<BlendShapeDataSO>(MilfyFtSetupService.DataPath)
                .m_MeshDataList.Single().m_ShapeNames.ToArray();
            mesh = new Mesh { name = "Body", vertices = new[] { Vector3.zero } };
            foreach (string name in shapes.Concat(StockTongue).Concat(StockStretch).Concat(avatar.VisemeBlendShapes).Concat(new[] { "mouth_Λ", "mouth_a_1", "eyebrow_sad",
                "eye_wink_1_L", "eye_blink_2", "eye_blink_1", "eye_smile_1", "vrc.blink", "eyelid_down", "lower_eyelid_up_1", "ウィンク右",
                "eye_shiitake", "eye_heart", "highlight_1_star", "pupil_heart", "extra_tear_1", "TonguePiercing" }))
                mesh.AddBlendShapeFrame(name, 100, new[] { Vector3.up }, null, null);
            body.sharedMesh = mesh;
            body.SetBlendShapeWeight(mesh.GetBlendShapeIndex("mouth_Λ"), 70);
            NativeFace.Configure(avatar);
            fx = VirtualAnimatorController.Create(new CloneContext(GenericPlatformAnimatorBindings.Instance));
        }

        [TearDown]
        public void TearDown()
        {
            if (fx != null)
            {
                var nodes = fx.AllReachableNodes().ToList();
                var behaviors = nodes.OfType<VirtualState>().SelectMany(s => s.Behaviours)
                    .Concat(nodes.OfType<VirtualStateMachine>().SelectMany(m => m.Behaviours));
                foreach (var behavior in behaviors) Object.DestroyImmediate(behavior);
            }
            if (avatar) Object.DestroyImmediate(avatar.gameObject);
            if (mesh) Object.DestroyImmediate(mesh);
        }

        [Test]
        public void NativeSetsCoverDistributedShapesWithoutDoublingSharedBrow()
        {
            Assert.IsTrue(avatar.enableFaceTracking && avatar.useAllTrackingKeys);
            Assert.AreEqual(Avatar.EyelidType.FaceTracking, avatar.customEyeLookSettings.eyelidType);
            Assert.AreEqual(Avatar.CustomEyeLookSettings.EyeGazeMode.Both, avatar.customEyeLookSettings.eyeGazeMode);
            Assert.AreEqual(Avatar.VisemeDampenMode.DampenVisemes, avatar.visemeDampenMode);
            Assert.AreEqual(VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShapeFaceTracking, avatar.lipSync);
            var sets = avatar.faceTrackingBlendshapesSetList;
            var eyes = sets.Single(s => s.setName == NativeFace.EyesSet);
            var face = sets.Single(s => s.setName == NativeFace.FaceSet);
            var voice = sets.Single(s => s.setName == NativeFace.VoiceSet);
            Assert.AreEqual(0, eyes.setWeight);
            Assert.AreEqual("EyeClosedLeft", eyes.faceTrackingBlendshapeNames[(int)Key.EyeClosedLeft]);
            Assert.AreEqual("EyeWideRight", eyes.faceTrackingBlendshapeNames[(int)Key.EyeWideRight]);
            Assert.AreEqual("MouthSmileLeft", face.faceTrackingBlendshapeNames[(int)Key.MouthCornerPullLeft]);
            Assert.AreEqual("LipFunnel", face.faceTrackingBlendshapeNames[(int)Key.LipFunnelLowerRight]);
            CollectionAssert.AreEqual(avatar.VisemeBlendShapes, voice.visemeBlendshapeNames);
            Assert.IsTrue(eyes.faceTrackingBlendshapeNames.Where(s => s != "").All(s => s.StartsWith("Eye")));
            Assert.IsFalse(face.faceTrackingBlendshapeNames.Any(s => s.StartsWith("Eye")));
            foreach (var behavior in avatar.faceTrackingParameterBehaviors)
            {
                Assert.AreEqual(behavior.targetBlendshapeName.StartsWith("Eye") ? NativeFace.EyesSet : NativeFace.FaceSet,
                    behavior.weightBlendSetName);
                Assert.GreaterOrEqual(mesh.GetBlendShapeIndex(behavior.targetBlendshapeName), 0);
            }
            var outputs = sets.SelectMany(s => s.faceTrackingBlendshapeNames).Where(s => s != "")
                .Concat(avatar.faceTrackingParameterBehaviors
                    .Where(b => b.targetMode == Avatar.ParameterBehaviorTargetMode.ApplyToBlendshape)
                    .Select(b => b.targetBlendshapeName)).Distinct();
            CollectionAssert.AreEquivalent(shapes.Except(new[] { "BrowInnerUp" }).Concat(StockTongue).Concat(StockStretch), outputs);
        }

        [TestCase("Left")]
        [TestCase("Right")]
        public void VerticalLidOffsetsFadeWithTheSameEyeOnly(string side)
        {
            var eyes = avatar.faceTrackingBlendshapesSetList.Single(s => s.setName == NativeFace.EyesSet);
            foreach (string direction in new[] { "Up", "Down" })
            {
                string look = "EyeLook" + direction + side;
                CollectionAssert.Contains(eyes.faceTrackingBlendshapeNames, look);
                var limit = avatar.faceTrackingParameterBehaviors.Single(b => b.targetBlendshapeName == look);
                Assert.AreEqual(NativeFace.EyesSet, limit.weightBlendSetName);
                Assert.AreEqual(Avatar.ParameterBehaviorTargetMode.LimitBlendshapeMax, limit.targetMode);
                Assert.AreEqual($"{look} * clamp(4 * (1 - EyeClosed{side}), 0, 1)", limit.customExpression);
            }
        }

        [TestCase(Key.MouthStretchLeft, Key.MouthFrownLeft, "mouth_wide_L", "MouthSadLeft")]
        [TestCase(Key.MouthStretchRight, Key.MouthFrownRight, "mouth_wide_R", "MouthSadRight")]
        public void StretchWidensWithoutLoweringTheCorner(Key stretch, Key frown, string wide, string sad)
        {
            var face = avatar.faceTrackingBlendshapesSetList.Single(s => s.setName == NativeFace.FaceSet);
            Assert.AreEqual(wide, face.faceTrackingBlendshapeNames[(int)stretch]);
            Assert.AreEqual(0.6f, face.faceTrackingBlendshapeMultipliers[(int)stretch]);
            Assert.AreEqual(sad, face.faceTrackingBlendshapeNames[(int)frown]);
            Assert.AreEqual(1f, face.faceTrackingBlendshapeMultipliers[(int)frown]);
        }

        [Test]
        public void TongueClearsTeethBeforeProtrudingAndLimitsSpeechOnlyInFullMode()
        {
            var data = AssetDatabase.LoadAssetAtPath<BlendShapeDataSO>(MilfyFtSetupService.DataPath)
                .m_MeshDataList.Single().GetBlendShape("TongueOut");
            var frames = data.m_UnityBlendShapeData.m_Frames;
            Assert.AreEqual(4, frames.Length);
            Assert.AreEqual(4, data.m_FbxBlendShapeData.m_Frames.Length);
            for (int i = 0; i < frames.Length; i++)
            {
                Assert.AreEqual(100f * (i + 1) / 4, frames[i].m_FrameWeight, 0.001);
                Assert.AreEqual(frames[i].m_VertexIndices.Count, frames[i].m_DeltaVertices.Count);
            }
            // Milfy's mesh has +Z up and -Y forward.
            var rest = frames[0].m_DeltaVertices;
            Assert.IsTrue(rest.All(v => v.x == 0 && v.z == 0 && v.y > 0));
            Assert.AreEqual(0.0027f, rest.Max(v => v.y), 0.00001f);
            Assert.Greater(frames[1].m_DeltaVertices.Max(v => v.z), 0.003f);
            Assert.Greater(frames[1].m_DeltaVertices.Min(v => v.y), -0.003f);
            Assert.That(frames[3].m_DeltaVertices.Min(v => v.y), Is.InRange(-0.017f, -0.012f));

            var face = avatar.faceTrackingBlendshapesSetList.Single(s => s.setName == NativeFace.FaceSet);
            Assert.IsEmpty(face.faceTrackingBlendshapeNames[(int)Key.TongueOut]);
            var controls = avatar.faceTrackingParameterBehaviors.Where(b => b.weightBlendSetName == NativeFace.FaceSet);
            Assert.AreEqual(Avatar.ParameterBehaviorTargetMode.LimitBlendshapeMax,
                controls.Single(b => b.targetBlendshapeName == "JawOpen").targetMode);
            foreach (var name in avatar.VisemeBlendShapes.Concat(new[] { "MouthClosed", "LipFunnel", "LipPucker" }))
            {
                var limit = controls.Single(b => b.targetBlendshapeName == name);
                Assert.AreEqual(Avatar.ParameterBehaviorTargetMode.LimitBlendshapeMax, limit.targetMode);
                StringAssert.Contains("TongueOut", limit.customExpression);
            }
        }

        [Test]
        public void TongueStaysBroadAcrossTheLipLineAndTip()
        {
            var frames = AssetDatabase.LoadAssetAtPath<BlendShapeDataSO>(MilfyFtSetupService.DataPath)
                .m_MeshDataList.Single().GetBlendShape("TongueOut").m_UnityBlendShapeData.m_Frames;

            // Symmetric vertex pairs on Milfy v1.5.0. Check the width change before jaw and mouth_narrow.
            float WidthChange(int frame, int left, int right)
            {
                var f = frames[frame];
                return f.m_DeltaVertices[f.m_VertexIndices.IndexOf(right)].x -
                       f.m_DeltaVertices[f.m_VertexIndices.IndexOf(left)].x;
            }
            for (int frame = 1; frame <= 3; frame++)
            {
                Assert.That(WidthChange(frame, 4167, 4399), Is.InRange(-0.0025f, 0.001f));
                Assert.That(WidthChange(frame, 4176, 4408), Is.InRange(-0.0025f, 0.003f));
            }
            Assert.That(WidthChange(3, 4188, 4420), Is.InRange(0.001f, 0.0035f));
        }

        private const string ToNormal = "clamp((clamp(JawOpen - MouthClosed, 0, 1) - 0.15) / 0.30, 0, 1)";
        private const string ToWide = "clamp((clamp(JawOpen - MouthClosed, 0, 1) - 0.45) / 0.55, 0, 1)";
        private const string TongueOpening = "(0.25 * " + ToNormal + " + 0.75 * " + ToWide + ")";

        [Test]
        public void TongueStaysClosedUntilFifteenPercentAndReachesNormalAtFortyFive()
        {
            const string amount = "clamp((TongueOut - 0.1) / 0.9, 0, 1)";
            string Expression(string shape) => avatar.faceTrackingParameterBehaviors
                .Single(b => b.targetBlendshapeName == shape).customExpression;
            Assert.AreEqual($"{amount} * (1 - {ToNormal})", Expression("tongue_1"));
            Assert.AreEqual($"{amount} * ({ToNormal} - {ToWide})", Expression("tongue_2"));
            Assert.AreEqual($"{amount} * {ToWide}", Expression("tongue_3"));
            StringAssert.EndsWith($"(0.32 + 0.42 * {TongueOpening})", Expression("TongueUp"));
            Assert.AreEqual($"JawOpen * (1 - {amount})", Expression("JawOpen"));
            Assert.AreEqual($"min(MouthClosed, JawOpen) * (1 - {amount})", Expression("MouthClosed"));
            Assert.AreEqual($"0.25 * (1 - {amount})", Expression("TongueOut"));
        }

        [Test]
        public void TongueWidthOnlyOffsetsLipXOnTheBuildCopy()
        {
            var source = new Mesh { vertices = new[] { Vector3.left, Vector3.right, Vector3.zero, Vector3.down } };
            var body = avatar.VisemeSkinnedMesh;
            try
            {
                source.AddBlendShapeFrame("tongue_2", 100, new[] { Vector3.left, Vector3.one, Vector3.right, Vector3.left * 0.75f }, null, null);
                source.AddBlendShapeFrame("tongue_position_up", 100, new[] { Vector3.zero, Vector3.zero, Vector3.up, Vector3.zero }, null, null);
                body.sharedMesh = source;
                body.SetBlendShapeWeight(0, 15);
                NativeFacePlugin.AddTongueWidthCorrection(avatar);
                NativeFacePlugin.AddTongueWidthCorrection(avatar);
                Assert.AreNotSame(source, body.sharedMesh);
                Assert.AreEqual(2, source.blendShapeCount);
                Assert.AreEqual(3, body.sharedMesh.blendShapeCount);
                Assert.AreEqual(15, body.GetBlendShapeWeight(0));
                var correction = avatar.faceTrackingParameterBehaviors.Single(b => b.targetBlendshapeName == "MilfyFT_TongueMouthWidth");
                Assert.AreEqual(NativeFace.FaceSet, correction.weightBlendSetName);
                Assert.AreEqual(Avatar.ParameterBehaviorTargetMode.ApplyToBlendshape, correction.targetMode);
                Assert.AreEqual($"0.35 * clamp((TongueOut - 0.1) / 0.9, 0, 1) * clamp(({TongueOpening} - 0.1) / 0.45, 0, 1)",
                    correction.customExpression);
                var delta = new Vector3[4];
                body.sharedMesh.GetBlendShapeFrameVertices(body.sharedMesh.GetBlendShapeIndex(correction.targetBlendshapeName), 0, delta, null, null);
                CollectionAssert.AreEqual(new[] { Vector3.right, Vector3.left, Vector3.zero, Vector3.zero }, delta);
            }
            finally
            {
                if (body.sharedMesh != source && body.sharedMesh != mesh) Object.DestroyImmediate(body.sharedMesh);
                body.sharedMesh = mesh;
                Object.DestroyImmediate(source);
            }
        }

        [Test]
        public void SkipWidthCorrectionOnOlderAvatarsWithoutStockTongueTracking()
        {
            avatar.faceTrackingParameterBehaviors.RemoveAll(b => b.targetBlendshapeName == "tongue_2");
            NativeFacePlugin.AddTongueWidthCorrection(avatar);
            Assert.AreSame(mesh, avatar.VisemeSkinnedMesh.sharedMesh);
        }

        [Test]
        public void PuckerAndSpeechUseOnlyTheRoomLeftByTheStrongestFunnelInput()
        {
            const string strongest = "max(max(LipFunnelUpperLeft, LipFunnelUpperRight), max(LipFunnelLowerLeft, LipFunnelLowerRight))";
            string Limit(string target) => avatar.faceTrackingParameterBehaviors.Single(b =>
                b.targetBlendshapeName == target && b.targetMode == Avatar.ParameterBehaviorTargetMode.LimitBlendshapeMax)
                .customExpression;
            string rounded = $"min({strongest}, {Limit("LipFunnel")})";
            const string lipLimit = "(0.45 - TongueOut) / 0.35";
            Assert.AreEqual($"min(1 - 1.35 * {rounded}, {lipLimit})", Limit("LipPucker"));

            string ou = avatar.VisemeBlendShapes[(int)VRC_AvatarDescriptor.Viseme.ou];
            const string jaw = "clamp(JawOpen - MouthClosed, 0, 1)";
            const string pucker = "max(max(LipPuckerUpperLeft, LipPuckerUpperRight), max(LipPuckerLowerLeft, LipPuckerLowerRight))";
            Assert.AreEqual($"min(1 - max({jaw}, 0.5 * min({pucker}, {Limit("LipPucker")})) - {rounded}, {lipLimit})", Limit(ou));
            foreach (string shape in avatar.VisemeBlendShapes.Where(name => name != ou))
                Assert.AreEqual($"min(1 - {jaw} - {rounded}, {lipLimit})", Limit(shape));
        }

        [Test]
        public void TongueLiftIsConfinedToTheTransition()
        {
            foreach (var name in new[] { "tongue_position_up", "tongue_angle_up" })
            {
                var lift = avatar.faceTrackingParameterBehaviors.Single(b => b.targetBlendshapeName == name);
                Assert.AreEqual(Avatar.ParameterBehaviorTargetMode.ApplyToBlendshape, lift.targetMode);
                StringAssert.EndsWith("max(0, 1 - abs(TongueOut - 0.55) / 0.45)", lift.customExpression);
            }
        }

        [TestCase("Left")]
        [TestCase("Right")]
        public void TrackedLowerLipDoesNotPullAwayFromTheStockTongue(string side)
        {
            string name = "MouthLowerDown" + side;
            var face = avatar.faceTrackingBlendshapesSetList.Single(s => s.setName == NativeFace.FaceSet);
            CollectionAssert.Contains(face.faceTrackingBlendshapeNames, name);
            var limit = avatar.faceTrackingParameterBehaviors.Single(b => b.targetBlendshapeName == name);
            Assert.AreEqual(Avatar.ParameterBehaviorTargetMode.LimitBlendshapeMax, limit.targetMode);
            Assert.AreEqual("1 - 0.8 * clamp((TongueOut - 0.1) / 0.9, 0, 1)", limit.customExpression);
        }

        [TestCase("Left", "Right", 0, -1)]
        [TestCase("Right", "Left", 0, 1)]
        [TestCase("Up", "Down", 2, 1)]
        [TestCase("Down", "Up", 2, -1)]
        public void TongueDirectionsAffectOnlyTheExtendedTip(string direction, string opposite, int axis, int sign)
        {
            var shape = "Tongue" + direction;
            var face = avatar.faceTrackingBlendshapesSetList.Single(s => s.setName == NativeFace.FaceSet);
            CollectionAssert.DoesNotContain(face.faceTrackingBlendshapeNames, shape);
            var control = avatar.faceTrackingParameterBehaviors.Single(b => b.targetBlendshapeName == shape);
            Assert.AreEqual(NativeFace.FaceSet, control.weightBlendSetName);
            Assert.AreEqual(Avatar.ParameterBehaviorTargetMode.ApplyToBlendshape, control.targetMode);
            StringAssert.Contains(shape + " - Tongue" + opposite, control.customExpression);
            StringAssert.Contains("TongueOut", control.customExpression);

            var data = AssetDatabase.LoadAssetAtPath<BlendShapeDataSO>(MilfyFtSetupService.DataPath)
                .m_MeshDataList.Single();
            var frame = data.GetBlendShape(shape).m_UnityBlendShapeData.m_Frames.Single();
            Assert.IsNotEmpty(frame.m_DeltaVertices);
            Assert.IsTrue(frame.m_DeltaVertices.All(v => sign * v[axis] > 0 && v.magnitude < 0.011f));
            Assert.IsTrue(frame.m_VertexIndices.All(i => data.GetBlendShape("TongueOut")
                .m_UnityBlendShapeData.m_Frames.Last().m_VertexIndices.Contains(i)));
        }

        [Test]
        public void MixedGestureRetainsDecorationsAndOriginalMouthMotion()
        {
            var gesture = VirtualClip.Create("Wink with sparkle");
            var state = fx.AddLayer(LayerPriority.Default, "Hands").StateMachine.AddState("Gesture", gesture);
            var tracking = ScriptableObject.CreateInstance<VRCAnimatorTrackingControl>();
            tracking.trackingMouth = tracking.trackingEyes = Tracking.Animation;
            tracking.trackingLeftHand = Tracking.Tracking;
            state.Behaviours = state.Behaviours.Add(tracking);
            var eyes = new[] { "eye_wink_1_L", "eye_blink_2", "eye_smile_1", "vrc.blink", "eyelid_down", "lower_eyelid_up_1", "ウィンク右", "EyeClosedRight" };
            var decorations = new[] { "eye_shiitake", "eye_heart", "highlight_1_star", "pupil_heart", "extra_tear_1", "TonguePiercing" };
            var mouth = new[] { "mouth_a_1", "mouth_Λ", "tongue_2", "TongueOut", "TongueLeft", "TongueRight", "TongueUp", "TongueDown", "eyebrow_sad" };
            foreach (string name in eyes.Concat(decorations).Concat(mouth))
                gesture.SetFloatCurve("Body", typeof(SkinnedMeshRenderer), "blendShape." + name, AnimationCurve.Linear(0, 0, 1, 100));
            gesture.SetFloatCurve("Other", typeof(SkinnedMeshRenderer), "blendShape.eye_blink_2", AnimationCurve.Constant(0, 1, 50));

            NativeFacePlugin.Install(fx, new[] { fx }, avatar);
            Assert.AreEqual(Tracking.NoChange, tracking.trackingEyes);
            Assert.AreEqual(Tracking.NoChange, tracking.trackingMouth);
            Assert.AreEqual(Tracking.Tracking, tracking.trackingLeftHand);
            Assert.IsTrue(gesture.GetFloatCurveBindings().Any(b => b.path == "Other"));
            CollectionAssert.AreEquivalent(eyes.Concat(decorations).Concat(mouth).Select(s => "blendShape." + s),
                gesture.GetFloatCurveBindings().Where(b => b.path == "Body").Select(b => b.propertyName));
            var eyeClip = Mask("Eye");
            CollectionAssert.AreEquivalent(eyes.Append("eye_blink_1").Select(s => "blendShape." + s),
                eyeClip.GetFloatCurveBindings().Select(b => b.propertyName));
            var clip = Mask("Mouth");
            CollectionAssert.AreEquivalent(mouth.Select(s => "blendShape." + s), clip.GetFloatCurveBindings().Select(b => b.propertyName));
            Assert.IsTrue(clip.GetFloatCurveBindings().All(b => clip.GetFloatCurve(b).Evaluate(1) == 0));
            var rest = clip.GetFloatCurve("Body", typeof(SkinnedMeshRenderer), "blendShape.mouth_Λ");
            Assert.AreEqual(70, rest.Evaluate(0));
            Assert.AreEqual(35, rest.Evaluate(0.5f), 0.001f);
            Assert.AreEqual(100, gesture.GetFloatCurve("Body", typeof(SkinnedMeshRenderer), "blendShape.mouth_a_1").Evaluate(1));
        }

        [Test]
        public void CustomMouthFadesWithoutGesturesAndPreservesProportions()
        {
            var body = avatar.VisemeSkinnedMesh;
            body.SetBlendShapeWeight(mesh.GetBlendShapeIndex("mouth_Λ"), 27);
            body.SetBlendShapeWeight(mesh.GetBlendShapeIndex("mouth_a_1"), 15);
            body.SetBlendShapeWeight(mesh.GetBlendShapeIndex("mouth_wide_L"), 30);
            var gesture = VirtualClip.Create("Stretch");
            fx.AddLayer(LayerPriority.Default, "Hands").StateMachine.AddState("Stretch", gesture);
            gesture.SetFloatCurve("Body", typeof(SkinnedMeshRenderer), "blendShape.mouth_wide_L", AnimationCurve.Constant(0, 1, 95));
            NativeFacePlugin.Install(fx, new[] { fx }, avatar);
            AnimationCurve Curve(string name) => Mask("Mouth").GetFloatCurve("Body", typeof(SkinnedMeshRenderer), "blendShape." + name);
            Assert.AreEqual(27, Curve("mouth_Λ").Evaluate(0));
            Assert.AreEqual(15, Curve("mouth_a_1").Evaluate(0));
            Assert.AreEqual(0, Curve("mouth_a_1").Evaluate(1));
            Assert.AreEqual(30, Curve("mouth_wide_L").Evaluate(1));
            Assert.AreEqual(27, body.GetBlendShapeWeight(mesh.GetBlendShapeIndex("mouth_Λ")));
        }

        [Test]
        public void EmptyMouthDoesNotAddActivityParameters()
        {
            avatar.VisemeSkinnedMesh.SetBlendShapeWeight(mesh.GetBlendShapeIndex("mouth_Λ"), 0);
            int count = avatar.faceTrackingParameterBehaviors.Count;
            NativeFacePlugin.Install(fx, new[] { fx }, avatar);
            Assert.AreEqual(count, avatar.faceTrackingParameterBehaviors.Count);
            Assert.IsNull(fx.Layers.Single(l => l.Name == "Milfy FT Mouth Mask").StateMachine.DefaultState.TimeParameter);
        }

        private VirtualClip Mask(string part) => (VirtualClip)fx.Layers.Single(l => l.Name == "Milfy FT " + part + " Mask")
            .StateMachine.DefaultState.Motion;

        [Test]
        public void OnlyProcessMilfySetsAndTargetTheConfiguredBody()
        {
            Assert.IsTrue(NativeFacePlugin.IsConfigured(avatar));
            var extra = new GameObject("Extra").AddComponent<SkinnedMeshRenderer>();
            extra.transform.SetParent(avatar.transform);
            avatar.faceTrackingMeshes.Insert(0, extra);
            NativeFacePlugin.Install(fx, new[] { fx }, avatar);
            Assert.AreEqual("Body", Mask("Eye").GetFloatCurveBindings().Single().path);
            avatar.faceTrackingBlendshapesSetList.RemoveAll(s => s.setName != NativeFace.FaceSet);
            Assert.IsFalse(NativeFacePlugin.IsConfigured(avatar));
        }

        [Test]
        public void TongueGestureCanRestoreTrackingAfterANonFacialState()
        {
            var machine = fx.AddLayer(LayerPriority.Default, "Action").StateMachine;
            var pause = machine.AddState("Pause");
            var stop = ScriptableObject.CreateInstance<VRCAnimatorTrackingControl>();
            stop.trackingMouth = Tracking.Animation;
            pause.Behaviours = pause.Behaviours.Add(stop);

            var clip = VirtualClip.Create("Reset tongue");
            clip.SetFloatCurve("Body", typeof(SkinnedMeshRenderer), "blendShape.TongueLeft", AnimationCurve.Constant(0, 1, 0));
            var resume = machine.AddState("Resume", clip);
            var restore = ScriptableObject.CreateInstance<VRCAnimatorTrackingControl>();
            restore.trackingMouth = Tracking.Tracking;
            resume.Behaviours = resume.Behaviours.Add(restore);

            NativeFacePlugin.Install(fx, new[] { fx }, avatar);
            Assert.AreEqual(Tracking.Animation, stop.trackingMouth);
            Assert.AreEqual(Tracking.Tracking, restore.trackingMouth);
        }

        [Test]
        public void IdleAndAfkCannotOverrideModeButRetainBodyControls()
        {
            var machine = fx.AddLayer(LayerPriority.Default, "Original").StateMachine;
            var idle = machine.AddState("Idle");
            var restore = ScriptableObject.CreateInstance<VRCAnimatorTrackingControl>();
            restore.trackingEyes = restore.trackingHead = restore.trackingMouth = Tracking.Tracking;
            idle.Behaviours = idle.Behaviours.Add(restore);
            var afk = ScriptableObject.CreateInstance<VRCAnimatorTrackingControl>();
            afk.trackingEyes = afk.trackingHead = afk.trackingMouth = Tracking.Animation;
            machine.Behaviours = machine.Behaviours.Add(afk);
            NativeFacePlugin.Install(fx, new[] { fx }, avatar);
            Assert.AreEqual(Tracking.NoChange, restore.trackingEyes);
            Assert.AreEqual(Tracking.NoChange, afk.trackingEyes);
            Assert.AreEqual(Tracking.Tracking, restore.trackingHead);
            Assert.AreEqual(Tracking.Tracking, restore.trackingMouth);
            Assert.AreEqual(Tracking.Animation, afk.trackingHead);
            Assert.AreEqual(Tracking.Animation, afk.trackingMouth);
        }

        [Test]
        public void RejectInvalidVisemesBeforeMeshGeneration()
        {
            var original = avatar.VisemeBlendShapes;
            Assert.IsTrue(NativeFace.ValidVisemes(avatar));
            foreach (var invalid in new[] { null, original.Take(14).ToArray(), original.Append("extra").ToArray(),
                         original.Take(14).Append("").ToArray(), original.Take(14).Append("missing").ToArray() })
            {
                avatar.VisemeBlendShapes = invalid;
                Assert.IsFalse(NativeFace.ValidVisemes(avatar));
            }
        }

        [TestCase("eye_wink_2_L", true)]
        [TestCase("ウィンク２右", true)]
        [TestCase("ｳｨﾝｸ２右", true)]
        [TestCase("eye_〇〇", true)]
        [TestCase("はちゅ目", true)]
        [TestCase("眼鏡", false)]
        [TestCase("eye_shiitake", false)]
        [TestCase("highlight_1_star", false)]
        public void DistinguishEyeMovementFromDecoration(string name, bool movement)
        {
            Assert.AreEqual(movement, NativeFacePlugin.IsEyeMovement(name));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ExpandOnlyUnmodifiedMilfyGazeOnBuild(bool custom)
        {
            EyeRotations Pair(Quaternion q) => new EyeRotations { linked = true, left = q, right = q };
            var eyes = avatar.customEyeLookSettings;
            eyes.leftEye = new GameObject("LeftEye").transform;
            eyes.rightEye = new GameObject("RightEye").transform;
            eyes.leftEye.SetParent(avatar.transform);
            eyes.rightEye.SetParent(avatar.transform);
            eyes.eyesLookingStraight = Pair(Quaternion.identity);
            eyes.eyesLookingLeft = Pair(Quaternion.Euler(0, -11, 0));
            eyes.eyesLookingRight = Pair(Quaternion.Euler(0, 11, 0));
            eyes.eyesLookingUp = Pair(new Quaternion(-0.08215345f, 0, 0, 0.9966197f));
            eyes.eyesLookingDown = Pair(new Quaternion(0.084687054f, 0, 0, 0.9964076f));
            if (custom) eyes.eyesLookingUp.right = Quaternion.Euler(-15, 0, 0);
            avatar.customEyeLookSettings = eyes;

            NativeFacePlugin.Install(fx, new[] { fx }, avatar);
            var built = avatar.customEyeLookSettings;
            Assert.IsTrue(avatar.enableEyeLook);
            Assert.AreEqual(Avatar.CustomEyeLookSettings.EyeGazeMode.Both, built.eyeGazeMode);
            Assert.AreSame(eyes.eyesLookingStraight, built.eyesLookingStraight);
            Assert.AreEqual(11, Quaternion.Angle(eyes.eyesLookingRight.right, Quaternion.identity), 0.01f);
            if (custom)
            {
                Assert.AreSame(eyes.eyesLookingLeft, built.eyesLookingLeft);
                Assert.AreSame(eyes.eyesLookingRight, built.eyesLookingRight);
                Assert.AreSame(eyes.eyesLookingUp, built.eyesLookingUp);
                Assert.AreSame(eyes.eyesLookingDown, built.eyesLookingDown);
                return;
            }
            void Check(EyeRotations pair, Quaternion expected)
            {
                Assert.IsTrue(pair.linked);
                Assert.AreEqual(expected, pair.left);
                Assert.AreEqual(expected, pair.right);
            }
            Check(built.eyesLookingLeft, Quaternion.Euler(0, -32, 0));
            Check(built.eyesLookingRight, Quaternion.Euler(0, 32, 0));
            Check(built.eyesLookingUp, Quaternion.Euler(-27, 0, 0));
            Check(built.eyesLookingDown, Quaternion.Euler(24, 0, 0));
        }

        [Test]
        public void SetupUsesEnglishMenuNames()
        {
            MilfyFtSetupService.InstallMenu(avatar.transform);
            var root = avatar.transform.Find("Milfy FT");
            Assert.AreEqual("Face Tracking", root.GetComponent<ModularAvatarMenuItem>().label);
            CollectionAssert.AreEqual(new[] { "Full", "Eyes Only", "Off", "Voice Lip Sync", "Expression Lock" },
                root.Cast<Transform>().Select(item => item.name));
        }

        [Test]
        public void SetupAddsSavedExpressionSuppressionToggleEnabledByDefault()
        {
            MilfyFtSetupService.InstallMenu(avatar.transform);
            var menu = avatar.GetComponentInChildren<ModularAvatarParameters>();
            var parameter = menu.parameters.Single(p => p.nameOrPrefix == NativeFace.SuppressExpressions);
            Assert.AreEqual(ParameterSyncType.Bool, parameter.syncType);
            Assert.IsFalse(parameter.localOnly);
            Assert.IsTrue(parameter.saved && parameter.hasExplicitDefaultValue);
            Assert.AreEqual(1, parameter.defaultValue);
            var toggle = menu.transform.Find("Expression Lock").GetComponent<ModularAvatarMenuItem>();
            Assert.IsFalse(toggle.automaticValue);
            Assert.AreEqual(VRCExpressionsMenu.Control.ControlType.Toggle, toggle.Control.type);
            Assert.AreEqual(parameter.nameOrPrefix, toggle.Control.parameter.name);
            Assert.AreEqual(1, toggle.Control.value);
        }

        [Test]
        public void AllModesWithAndWithoutEyeDataVoiceAndExpressionSuppression()
        {
            NativeFacePlugin.Install(fx, new[] { fx }, avatar);
            Assert.AreEqual(AnimatorControllerParameterType.Int, fx.Parameters[NativeFace.Mode].type);
            Assert.AreEqual(AnimatorControllerParameterType.Bool, fx.Parameters[NativeFace.Voice].type);
            Assert.AreEqual(AnimatorControllerParameterType.Bool, fx.Parameters[NativeFace.SuppressExpressions].type);
            Assert.IsTrue(fx.Parameters[NativeFace.SuppressExpressions].defaultBool);
            Assert.IsTrue(fx.AllReachableNodes().OfType<VirtualState>().All(s => s.WriteDefaultValues),
                "Mixing Write Defaults leaves partial gesture values on Milfy after releasing the hand.");
            foreach (var t in fx.Layers.SelectMany(l => l.StateMachine.AnyStateTransitions))
            {
                Assert.AreEqual(0, t.Duration);
                Assert.IsNull(t.ExitTime);
                Assert.IsFalse(t.CanTransitionToSelf);
            }
            foreach (int mode in new[] { 0, 1, 2, 3 })
            foreach (bool input in new[] { false, true })
            foreach (bool voice in new[] { false, true })
            foreach (bool suppress in new[] { false, true })
            {
                bool Match(AnimatorCondition c)
                {
                    if (c.parameter == NativeFace.Mode)
                    {
                        Assert.That(c.mode, Is.EqualTo(AnimatorConditionMode.Equals).Or.EqualTo(AnimatorConditionMode.NotEqual));
                        return c.mode == AnimatorConditionMode.Equals ? mode == c.threshold : mode != c.threshold;
                    }
                    Assert.That(c.mode, Is.EqualTo(AnimatorConditionMode.If).Or.EqualTo(AnimatorConditionMode.IfNot));
                    bool flag = c.parameter switch
                    {
                        "UserEyeTracking" => input,
                        NativeFace.Voice => voice,
                        NativeFace.SuppressExpressions => suppress,
                        _ => throw new AssertionException("Unexpected condition " + c.parameter)
                    };
                    return c.mode == AnimatorConditionMode.If ? flag : !flag;
                }
                VirtualState Current(string layer) => fx.Layers.Single(l => l.Name == layer).StateMachine
                    .AnyStateTransitions.Single(t => t.Conditions.All(Match)).DestinationState;

                var mouth = Current("Milfy FT Mouth Mask");
                Assert.AreSame(Mask("Mouth"), mouth.Motion);
                Assert.AreEqual(AnimatorControllerParameterType.Float, fx.Parameters[mouth.TimeParameter].type);
                var activity = avatar.faceTrackingParameterBehaviors.Single(b => b.outputParameterName == mouth.TimeParameter);
                Assert.AreEqual(Avatar.ParameterBehaviorTargetMode.ForwardToAnimator, activity.targetMode);
                StringAssert.Contains("JawOpen - MouthClosed", activity.customExpression);
                StringAssert.Contains("MouthCornerPullRight", activity.customExpression);
                StringAssert.DoesNotContain("Viseme_sil", activity.customExpression);
                Assert.AreEqual(voice, activity.customExpression.Contains("Viseme_aa"));
                Assert.LessOrEqual(activity.customExpression.Length, 1024);

                var state = Current("Milfy FT Mode");
                bool active = mode == 1 || mode == 2;
                var tracking = state.Behaviours.OfType<VRCAnimatorTrackingControl>().Single();
                Assert.AreEqual(active ? Tracking.Tracking : Tracking.Animation, tracking.trackingEyes);
                Assert.AreEqual(Tracking.NoChange, tracking.trackingMouth);
                var sets = state.Behaviours.Concat(Current(NativeFace.VoiceSet).Behaviours)
                    .OfType<VRCAnimatorFaceTrackingBlendshapesSet>().SelectMany(s => s.blendSets)
                    .ToDictionary(s => s.blendshapesSetName, s => s.weight);
                Assert.AreEqual(active && input ? 1 : 0, sets[NativeFace.EyesSet]);
                Assert.AreEqual(mode == 1 ? 1 : 0, sets[NativeFace.FaceSet]);
                Assert.AreEqual(voice ? 1 : 0, sets[NativeFace.VoiceSet]);
                Assert.IsEmpty(state.Behaviours.OfType<VRCAnimatorLayerControl>());
                var masks = Current("Milfy FT Gesture Masks");
                Assert.IsTrue(masks.Behaviours.All(b => b is VRCAnimatorLayerControl));
                var weights = masks.Behaviours.Cast<VRCAnimatorLayerControl>()
                    .ToDictionary(c => fx.Layers.Single(l => l.VirtualLayerIndex == c.layer).Name, c => c.goalWeight);
                Assert.AreEqual(active && suppress ? 1 : 0, weights["Milfy FT Eye Mask"]);
                Assert.AreEqual(mode == 1 && suppress ? 1 : 0, weights["Milfy FT Mouth Mask"]);
            }
        }
    }
}
