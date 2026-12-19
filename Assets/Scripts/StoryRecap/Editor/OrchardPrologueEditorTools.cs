#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JinChengZhiNong.Story.Editor
{
    public static class OrchardPrologueEditorTools
    {
        private const string ScenePath = "Assets/Scenes/PrologueScene.unity";

        [MenuItem("金橙智农/1. 创建并打开前情提要场景 (PrologueScene)")]
        public static void CreateAndOpenPrologueScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(36, 15, 4, 255);
            camObj.AddComponent<AudioListener>();

            var controllerObj = new GameObject("OrchardStoryRecap");
            controllerObj.AddComponent<OrchardStoryRecapController>();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Debug.Log($"[金橙智农] 已生成并打开前情提要场景：{ScenePath}，直接按 Play 即可体验三幕视频前情提要！");
        }

        [MenuItem("金橙智农/2. 校验前情提要视频与贴图资源")]
        public static void VerifyPrologueAssets()
        {
            string dir = Path.Combine(Application.streamingAssetsPath, "StoryRecap");
            string[] required =
            {
                "StoryRecapBackdrop.png",
                "StoryVideoMask.png",
                "StoryVideoVignette.png",
                "StoryCtaButton.png",
                "StoryPillWhite.png",
                "StoryShot1.mp4", "StoryShot1.jpg",
                "StoryShot2.mp4", "StoryShot2.jpg",
                "StoryShot3.mp4", "StoryShot3.jpg"
            };

            int missing = 0;
            foreach (var file in required)
            {
                string full = Path.Combine(dir, file);
                if (!File.Exists(full))
                {
                    Debug.LogError($"[金橙智农] 缺少资源文件: {full}");
                    missing++;
                }
            }

            if (missing == 0)
                Debug.Log($"[金橙智农] 前情提要全部 {required.Length} 个视频与 UI 资源均完整就绪！");
        }
    }
}
#endif
