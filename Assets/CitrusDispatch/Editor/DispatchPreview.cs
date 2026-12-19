using UnityEditor;
using UnityEditor.SceneManagement;

namespace CitrusDispatch.Editor
{
    [InitializeOnLoad]
    public static class DispatchPreview
    {
        const string Demo = "Assets/CitrusDispatch/Demo.unity";
        const string Previous = "CitrusDispatch.Preview.Previous";
        const string Running = "CitrusDispatch.Preview.Running";
        const string Menu = "Tools/Citrus Dispatch/Preview Once";

        static DispatchPreview()
        {
            EditorApplication.playModeStateChanged += OnState;
            EditorApplication.delayCall += RestoreWhenIdle;
        }

        [MenuItem(Menu, true)]
        static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        [MenuItem(Menu)]
        public static void Run()
        {
            if (!CanRun()) return;
            var demo = AssetDatabase.LoadAssetAtPath<SceneAsset>(Demo);
            if (!demo) { UnityEngine.Debug.LogError("Missing scene: " + Demo); return; }
            var prior = EditorSceneManager.playModeStartScene;
            SessionState.SetString(Previous, prior ? AssetDatabase.GetAssetPath(prior) : "");
            SessionState.SetBool(Running, true);
            EditorSceneManager.playModeStartScene = demo;
            EditorApplication.EnterPlaymode();
            EditorApplication.delayCall += RestoreWhenIdle;
        }

        static void OnState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode) RestoreWhenIdle();
        }

        static void RestoreWhenIdle()
        {
            if (!SessionState.GetBool(Running, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            var path = SessionState.GetString(Previous, "");
            if (AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) == Demo)
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            SessionState.EraseBool(Running);
            SessionState.EraseString(Previous);
        }
    }
}
