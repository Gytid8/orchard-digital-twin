using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace JinChengZhiNong.Orchard.Flow.Editor
{
    public static class OrchardDelivery
    {
        const string Dispatch = "Assets/Scenes/Level2_OrderDispatch.unity";
        const string Prologue = "Assets/Scenes/PrologueScene.unity";

        [MenuItem("金橙智农/两关演示/导出完整 Unity 资源包")]
        public static void Packages()
        {
            Directory.CreateDirectory("Builds");
            AssetDatabase.ExportPackage(new[] { "Assets/OrchardGame", "Assets/ZiguiOrchard",
                Prologue, Dispatch, "Assets/CitrusDispatch", "Assets/Scripts", "Assets/StreamingAssets" },
                "Builds/OrchardDemo.unitypackage", ExportPackageOptions.Recurse);
            Debug.Log("Orchard packages exported to Builds");
        }

        [MenuItem("金橙智农/两关演示/构建 Windows x64")]
        public static void Windows()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("请安装 Windows Build Support。");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { Prologue, OrchardLevelBuilder.ScenePath, Dispatch },
                target = BuildTarget.StandaloneWindows64,
                locationPathName = "Builds/Windows/OrchardDemo.exe",
                options = BuildOptions.CompressWithLz4HC
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Orchard Windows build: " + report.summary.result);
            Debug.Log("Orchard Windows build OK " + report.summary.totalSize);
        }
    }
}
