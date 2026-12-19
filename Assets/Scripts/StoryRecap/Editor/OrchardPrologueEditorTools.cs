#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JinChengZhiNong.Story.Editor
{
    public static class OrchardPrologueEditorTools
    {
        private const string PrologueScenePath = "Assets/Scenes/PrologueScene.unity";
        private const string OrchardEntrancePath = "Assets/ZiguiOrchard/Entrance.unity";

        [MenuItem("金橙智农/1. 打开启动首页与前情提要 (PrologueScene)")]
        public static void OpenOrCreatePrologueScene()
        {
            if (File.Exists(PrologueScenePath))
            {
                EditorSceneManager.OpenScene(PrologueScenePath, OpenSceneMode.Single);
                Debug.Log("[金橙智农] 已打开启动首页与前情提要场景，点击 Play 即可完整体验「首页 → 三幕视频 → 秭归果园」。");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(36, 15, 4, 255);
            camObj.AddComponent<AudioListener>();

            var controllerObj = new GameObject("OrchardStoryRecap");
            var ctrl = controllerObj.AddComponent<OrchardStoryRecapController>();
            ctrl.showStartScreenFirst = true;
            ctrl.nextSceneName = "Entrance";

            Directory.CreateDirectory(Path.GetDirectoryName(PrologueScenePath));
            EditorSceneManager.SaveScene(scene, PrologueScenePath);
            AssetDatabase.Refresh();
        }

        [MenuItem("金橙智农/2. 打开秭归果园 3D 场景 (Entrance)")]
        public static void OpenOrchardEntranceScene()
        {
            if (!File.Exists(OrchardEntrancePath))
            {
                Debug.LogError("[金橙智农] 未找到 Assets/ZiguiOrchard/Entrance.unity，请确认已导入 ZiguiOrchard 资源。");
                return;
            }
            EditorSceneManager.OpenScene(OrchardEntrancePath, OpenSceneMode.Single);
            Debug.Log("[金橙智农] 已打开秭归果园 3D 场景。若工程使用 URP 呈现粉色材质，请点击菜单 Tools -> Zigui Orchard -> Use URP materials。");
        }

        [MenuItem("金橙智农/3. 校验合并工程全部资源")]
        public static void VerifyAllMergedAssets()
        {
            string storyDir = Path.Combine(Application.streamingAssetsPath, "StoryRecap");
            string dataDir = Path.Combine(Application.streamingAssetsPath, "OrchardData");
            string[] required =
            {
                Path.Combine(storyDir, "StartScreen.png"),
                Path.Combine(storyDir, "StartButtonHoverGlow.png"),
                Path.Combine(storyDir, "StoryRecapBackdrop.png"),
                Path.Combine(storyDir, "StoryVideoMask.png"),
                Path.Combine(storyDir, "StoryVideoVignette.png"),
                Path.Combine(storyDir, "StoryCtaButton.png"),
                Path.Combine(storyDir, "StoryPillWhite.png"),
                Path.Combine(storyDir, "StoryShot1.mp4"), Path.Combine(storyDir, "StoryShot1.jpg"),
                Path.Combine(storyDir, "StoryShot2.mp4"), Path.Combine(storyDir, "StoryShot2.jpg"),
                Path.Combine(storyDir, "StoryShot3.mp4"), Path.Combine(storyDir, "StoryShot3.jpg"),
                Path.Combine(dataDir, "Trees.csv"),
                Path.Combine(dataDir, "Fruit.csv"),
                "Assets/ZiguiOrchard/Entrance.unity",
                "Assets/ZiguiOrchard/ZiguiOrchard.prefab",
                "Assets/Scenes/PrologueScene.unity"
            };

            int missing = 0;
            foreach (var p in required)
            {
                if (!File.Exists(p))
                {
                    Debug.LogError($"[金橙智农] 缺少文件: {p}");
                    missing++;
                }
            }

            if (missing == 0)
                Debug.Log($"[金橙智农] 校验通过！首页、三幕视频前情提要与秭归果园 3D 资产共 {required.Length} 项全部就绪！");
        }
    }
}
#endif
