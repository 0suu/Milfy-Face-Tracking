using System;
using System.Linq;
using nadena.dev.modular_avatar.core;
using Triturbo.BlendShapeShare.BlendShapeData;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDKBase;
using Object = UnityEngine.Object;

namespace Suu.MilfyFT.Editor
{
    internal sealed class MilfyFtSetupWindow : EditorWindow
    {
        [SerializeField] private GameObject avatar;

        [MenuItem("Tools/Milfy Face Tracking/Setup")]
        private static void Open()
        {
            var window = GetWindow<MilfyFtSetupWindow>("Milfy FT 2.0");
            window.minSize = new Vector2(360, 225);
            window.avatar = Selection.activeGameObject;
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Milfy ネイティブ顔トラ", EditorStyles.boldLabel);
            avatar = (GameObject)EditorGUILayout.ObjectField("アバター", avatar, typeof(GameObject), true);
            EditorGUILayout.HelpBox("元のアバターとFBXは変更せず、複製に設定します。\n" +
                "元と同じ位置に複製します。表情を確認するときは元を非表示にしてください。", MessageType.Info);
            bool ready = MilfyFtSetupService.TryValidate(avatar, out string message);
            if (!ready) EditorGUILayout.HelpBox(message, MessageType.Warning);
            using (new EditorGUI.DisabledScope(!ready))
            {
                if (!GUILayout.Button("複製してセットアップ", GUILayout.Height(32))) return;
                try
                {
                    var result = MilfyFtSetupService.Setup(avatar);
                    Selection.activeGameObject = result;
                    EditorGUIUtility.PingObject(result);
                    Close();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    EditorUtility.DisplayDialog("Milfy FT", e.Message, "閉じる");
                }
            }
        }
    }

    public static class MilfyFtSetupService
    {
        internal const string DataPath = "Packages/jp.suu.milfy-ft/Runtime/BlendShare/Milfy_FT_BlendShapes.asset";
        private const string Output = "Assets/suu_MilfyFT/Generated";

        public static bool TryValidate(GameObject avatar, out string message)
        {
            message = "Hierarchyから未設定のMilfyのルートを選択してください。";
            if (!avatar || EditorUtility.IsPersistent(avatar) || !avatar.scene.isLoaded ||
                !avatar.TryGetComponent(out VRCAvatarDescriptor descriptor)) return false;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorSceneManager.IsPreviewScene(avatar.scene)
                || PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                message = "プレイモードとPrefabモードを終了し、通常のシーンで実行してください。";
                return false;
            }

            var body = descriptor.VisemeSkinnedMesh;
            if (descriptor.enableFaceTracking || descriptor.lipSync != VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShape ||
                !body || body.transform != avatar.transform.Find("Body") || !body.sharedMesh ||
                body.sharedMesh.name != "Body" || !AssetDatabase.GetAssetPath(body.sharedMesh).EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
            {
                message = "元のFBXと音声リップシンクが設定された未導入のMilfyを指定してください。";
                return false;
            }
            if (!NativeFace.ValidVisemes(descriptor))
            {
                message = "Milfyの音声用口形15個を確認してください。";
                return false;
            }
            var data = AssetDatabase.LoadAssetAtPath<BlendShapeDataSO>(DataPath);
            if (!data || data.m_MeshDataList.Count != 1 ||
                data.m_MeshDataList[0].m_ShapeNames.Distinct().Count() != 45 ||
                !BlendShapeAppender.IsAllMeshesValid(new[] { data }, new[] { body.sharedMesh }))
            {
                message = "Milfy v1.5.0のBodyと配布BlendShareデータを確認してください。";
                return false;
            }
            message = null;
            return true;
        }

        public static GameObject Setup(GameObject source)
        {
            if (!TryValidate(source, out string reason)) throw new InvalidOperationException(reason);
            var original = source.GetComponent<VRCAvatarDescriptor>().VisemeSkinnedMesh.sharedMesh;
            var data = AssetDatabase.LoadAssetAtPath<BlendShapeDataSO>(DataPath);
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(original));
            if (!AssetDatabase.IsValidFolder("Assets/suu_MilfyFT"))
                AssetDatabase.CreateFolder("Assets", "suu_MilfyFT");
            if (!AssetDatabase.IsValidFolder(Output))
                AssetDatabase.CreateFolder("Assets/suu_MilfyFT", "Generated");
            string path = AssetDatabase.GenerateUniqueAssetPath(Output + "/Milfy_FT_Mesh.asset");
            var selection = Selection.objects;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Milfy FT");
            try
            {
                if (!BlendShapeAppender.CreateMeshAsset(fbx, new[] { data }, path))
                    throw new InvalidOperationException("BlendShareでFT用Meshを生成できませんでした。");
                var mesh = AssetDatabase.LoadAllAssetRepresentationsAtPath(path).OfType<Mesh>()
                    .Single(m => m.name == "Body");
                if (mesh.vertexCount != original.vertexCount || mesh.bindposes.Length != original.bindposes.Length ||
                    mesh.subMeshCount != original.subMeshCount ||
                    data.m_MeshDataList[0].m_ShapeNames.Any(s => mesh.GetBlendShapeIndex(s) < 0))
                    throw new InvalidOperationException("生成したBodyの構成または顔トラ形状が不正です。");

                // Unity's hierarchy duplication preserves prefab links and internal object references.
                Selection.objects = new Object[] { source };
                Unsupported.DuplicateGameObjectsUsingPasteboard();
                var clone = Selection.activeGameObject;
                if (!clone || clone == source || clone.scene != source.scene || clone.transform.parent != source.transform.parent ||
                    (PrefabUtility.IsPartOfPrefabInstance(source) && !PrefabUtility.IsPartOfPrefabInstance(clone)))
                    throw new InvalidOperationException("アバターを複製できませんでした。");

                Undo.RecordObject(clone, "Name Milfy FT avatar");
                clone.name = source.name + "_FT";
                GameObjectUtility.EnsureUniqueNameForSibling(clone);
                PrefabUtility.RecordPrefabInstancePropertyModifications(clone);
                var avatar = clone.GetComponent<VRCAvatarDescriptor>();
                var body = avatar.VisemeSkinnedMesh;
                if (!body || body.transform != clone.transform.Find("Body"))
                    throw new InvalidOperationException("複製先のBodyを確認できませんでした。");
                Undo.RecordObjects(new Object[] { avatar, body }, "Configure native face tracking");
                body.sharedMesh = mesh;
                NativeFace.Configure(avatar);
                PrefabUtility.RecordPrefabInstancePropertyModifications(body);
                PrefabUtility.RecordPrefabInstancePropertyModifications(avatar);
                InstallMenu(clone.transform);
                Undo.CollapseUndoOperations(group);
                return clone;
            }
            catch (Exception setupError)
            {
                try { Undo.RevertAllDownToGroup(group); }
                catch (Exception rollbackError)
                {
                    throw new AggregateException($"複製の取り消しに失敗したためMeshを保持しました。{path}", setupError, rollbackError);
                }
                finally { Selection.objects = selection; }
                if (System.IO.File.Exists(path) && !AssetDatabase.DeleteAsset(path))
                    Debug.LogWarning($"Milfy FT用Meshを削除できませんでした。{path}");
                throw;
            }
        }

        internal static void InstallMenu(Transform avatar)
        {
            var menu = new GameObject("Milfy FT");
            menu.transform.SetParent(avatar, false);
            var root = menu.AddComponent<ModularAvatarMenuItem>();
            root.Control = new VRCExpressionsMenu.Control { type = VRCExpressionsMenu.Control.ControlType.SubMenu };
            root.label = "Face Tracking";
            root.MenuSource = SubmenuSource.Children;
            menu.AddComponent<ModularAvatarMenuInstaller>();
            var parameters = menu.AddComponent<ModularAvatarParameters>();
            parameters.parameters.Add(new ParameterConfig
            {
                nameOrPrefix = NativeFace.Mode, syncType = ParameterSyncType.Int, bitWidth = 2,
                representation = ParameterRepresentation.Unsigned, saved = true,
                defaultValue = NativeFace.Full, hasExplicitDefaultValue = true
            });
            foreach (string parameter in new[] { NativeFace.Voice, NativeFace.SuppressExpressions })
            {
                parameters.parameters.Add(new ParameterConfig
                {
                    nameOrPrefix = parameter, syncType = ParameterSyncType.Bool, saved = true,
                    defaultValue = 1, hasExplicitDefaultValue = true
                });
            }
            Toggle("Full", NativeFace.Mode, NativeFace.Full);
            Toggle("Eyes Only", NativeFace.Mode, NativeFace.EyesOnly);
            Toggle("Off", NativeFace.Mode, NativeFace.Off);
            Toggle("Voice Lip Sync", NativeFace.Voice, 1);
            Toggle("Expression Lock", NativeFace.SuppressExpressions, 1);
            Undo.RegisterCreatedObjectUndo(menu, "Add Milfy FT menu");

            void Toggle(string label, string parameter, int value)
            {
                var item = new GameObject(label);
                item.transform.SetParent(menu.transform, false);
                var toggle = item.AddComponent<ModularAvatarMenuItem>();
                toggle.automaticValue = false;
                toggle.Control = new VRCExpressionsMenu.Control
                {
                    type = VRCExpressionsMenu.Control.ControlType.Toggle,
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = parameter }, value = value
                };
            }
        }
    }
}
