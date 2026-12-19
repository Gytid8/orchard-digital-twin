#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JinChengZhiNong.Story.Editor
{
    /// <summary>
    /// 静默自动入口引导（无任何自定义菜单栏项）：
    /// 1. 自动将 Play 模式起始场景锁定为 Assets/Scenes/PrologueScene.unity，
    ///    确保在任意场景（哪怕是首次打开的空白 Untitled）下点击 Play 均直接启动「金橙智农」。
    /// 2. 自动确保 EditorBuildSettings 包含 PrologueScene (0) 与 Entrance (1)。
    /// 3. 首次打开工程处于未保存的空白场景时，自动切到 PrologueScene.unity。
    /// </summary>
    [InitializeOnLoad]
    internal static class OrchardAutoPlayBootstrap
    {
        private const string PrologueScenePath = "Assets/Scenes/PrologueScene.unity";
        private const string OrchardEntrancePath = "Assets/ZiguiOrchard/Entrance.unity";

        static OrchardAutoPlayBootstrap()
        {
            EditorApplication.delayCall += ConfigureProjectEntry;
        }

        private static void ConfigureProjectEntry()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            // 1. Lock Play Mode start scene to PrologueScene.unity
            var startScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(PrologueScenePath);
            if (startScene != null && EditorSceneManager.playModeStartScene != startScene)
            {
                EditorSceneManager.playModeStartScene = startScene;
            }

            // 2. Ensure Build Settings always include PrologueScene (index 0) and Entrance (index 1)
            EnsureBuildScenes();

            // 3. If Unity opened on an unsaved blank Untitled scene, open PrologueScene automatically
            Scene active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && !active.isDirty && File.Exists(PrologueScenePath))
            {
                EditorSceneManager.OpenScene(PrologueScenePath, OpenSceneMode.Single);
            }
        }

        private static void EnsureBuildScenes()
        {
            bool hasPrologue = File.Exists(PrologueScenePath);
            bool hasEntrance = File.Exists(OrchardEntrancePath);
            if (!hasPrologue) return;

            var existing = EditorBuildSettings.scenes;
            bool prologueAtZero = existing.Length > 0 && existing[0].path == PrologueScenePath && existing[0].enabled;
            bool entrancePresent = !hasEntrance;
            foreach (var s in existing)
            {
                if (s.path == OrchardEntrancePath && s.enabled)
                {
                    entrancePresent = true;
                    break;
                }
            }

            if (prologueAtZero && entrancePresent) return;

            var updated = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(PrologueScenePath, true)
            };
            if (hasEntrance)
            {
                updated.Add(new EditorBuildSettingsScene(OrchardEntrancePath, true));
            }
            foreach (var s in existing)
            {
                if (s.path != PrologueScenePath && s.path != OrchardEntrancePath)
                {
                    updated.Add(s);
                }
            }
            EditorBuildSettings.scenes = updated.ToArray();
        }
    }
}
#endif
