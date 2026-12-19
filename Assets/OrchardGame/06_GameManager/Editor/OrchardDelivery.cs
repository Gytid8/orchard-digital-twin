using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace JinChengZhiNong.Orchard.Flow.Editor
{
    public static class OrchardDelivery
    {
        const string Prologue = "Assets/Scenes/PrologueScene.unity";

        [MenuItem("金橙智农/第一关/导出两个 Unity 资源包")]
        public static void Packages()
        {
            Directory.CreateDirectory("Builds");
            AssetDatabase.ExportPackage(new[] { "Assets/OrchardGame", "Assets/ZiguiOrchard" },
                "Builds/OrchardLevel01.unitypackage", ExportPackageOptions.Recurse);
            AssetDatabase.ExportPackage(new[] { Prologue, "Assets/Scripts", "Assets/StreamingAssets" },
                "Builds/OrchardPrologue.unitypackage", ExportPackageOptions.Recurse);
            Debug.Log("Orchard packages exported to Builds");
        }

        [MenuItem("金橙智农/第一关/构建 Windows x64")]
        public static void Windows()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("请安装 Windows Build Support。");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { Prologue, OrchardLevelBuilder.ScenePath },
                target = BuildTarget.StandaloneWindows64,
                locationPathName = "Builds/Windows/Orchard.exe",
                options = BuildOptions.CompressWithLz4HC
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Orchard Windows build: " + report.summary.result);
            Debug.Log("Orchard Windows build OK " + report.summary.totalSize);
        }
    }
}
