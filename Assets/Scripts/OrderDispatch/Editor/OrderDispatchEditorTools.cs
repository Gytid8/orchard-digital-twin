#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JinChengZhiNong.Dispatch.Editor
{
    /// <summary>
    /// 第二关「分拣与配送联合调度台」Unity 编辑器快捷工具（延续团队“金橙智农”顶部菜单规范）
    /// </summary>
    public static class OrderDispatchEditorTools
    {
        public const string Level2ScenePath = "Assets/Scenes/Level2_OrderDispatch.unity";

        [MenuItem("金橙智农/4. 打开或创建第二关调度场景 (Level2_OrderDispatch)")]
        public static void OpenOrCreateLevel2Scene()
        {
            if (File.Exists(Level2ScenePath))
            {
                EditorSceneManager.OpenScene(Level2ScenePath, OpenSceneMode.Single);
                EnsureSceneInBuildSettings(Level2ScenePath);
                Debug.Log("[金橙智农] 已打开第二关联合调度场景 (Level2_OrderDispatch)，点击 Play 即可体验。");
                return;
            }

            CreateAndSaveLevel2Scene();
        }

        /// <summary>
        /// 供菜单与命令行 BatchMode 调用：创建并保存干净的第二关场景
        /// </summary>
        public static void CreateAndSaveLevel2Scene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(243, 246, 240, 255);
            camObj.AddComponent<AudioListener>();

            var hostObj = new GameObject("OrderDispatchSystem");
            var ctrl = hostObj.AddComponent<OrderDispatchPanelController>();
            ctrl.showTaskCardOnStart = true;
            ctrl.allowDefaultFallbackInventory = true;

            string dir = Path.GetDirectoryName(Level2ScenePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            EditorSceneManager.SaveScene(scene, Level2ScenePath);
            EnsureSceneInBuildSettings(Level2ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[金橙智农] 已创建并保存第二关场景：{Level2ScenePath}（已加入 Build Settings）。");
        }

        [MenuItem("金橙智农/5. 在当前场景挂入第二关调度台")]
        public static void AttachToCurrentScene()
        {
            var existing = Object.FindFirstObjectByType<OrderDispatchPanelController>();
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                Debug.Log("[金橙智农] 当前场景已存在 OrderDispatchPanelController，已为你选中该对象。");
                return;
            }

            var hostObj = new GameObject("OrderDispatchSystem");
            hostObj.AddComponent<OrderDispatchPanelController>();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Selection.activeGameObject = hostObj;
            Debug.Log("[金橙智农] 已在当前场景挂入 OrderDispatchSystem，保存场景后点击 Play 即可运行。");
        }

        [MenuItem("金橙智农/6. 运行联合优化算法自检")]
        public static void RunJointOptimizerSelfTest()
        {
            var inv = Level1BatchResult.CreateDefaultDemo();
            var scenario = DispatchScenarioConfig.CreateDefault(inv);

            var humanPlan = OrchardJointOptimizer.CreateTypicalHumanPlan(scenario, inv);
            var humanEval = OrchardJointOptimizer.EvaluatePlan(scenario, inv, humanPlan);

            var optPlan = OrchardJointOptimizer.SolveJointOptimal(scenario, inv);
            var optEval = OrchardJointOptimizer.EvaluatePlan(scenario, inv, optPlan);

            Debug.Log(
                $"[金橙智农·自检] 默认批次 (A={inv.countA}, B={inv.countB}, C={inv.countC}, D={inv.countD})\n" +
                $"  人工经验方案 -> 净收益 ¥{humanEval.netProfit:F2} | 毛利 ¥{humanEval.grossMargin:F2} | 运费 ¥{humanEval.totalTransportCost:F2} ({humanEval.totalDistanceKm:F2}km, 晚点 {humanEval.totalLateMinutes:F1}m) | A降级 {humanEval.downgradedPremiumA}\n" +
                $"  联合最优方案 -> 净收益 ¥{optEval.netProfit:F2} | 毛利 ¥{optEval.grossMargin:F2} | 运费 ¥{optEval.totalTransportCost:F2} ({optEval.totalDistanceKm:F2}km, 晚点 {optEval.totalLateMinutes:F1}m) | A降级 {optEval.downgradedPremiumA}\n" +
                $"  利润差：+¥{(optEval.netProfit - humanEval.netProfit):0.00} | 节省运费：¥{(humanEval.totalTransportCost - optEval.totalTransportCost):0.00}");

            foreach (var r in optEval.vehicleRoutes)
            {
                var names = new List<string>();
                foreach (var s in r.stops)
                    names.Add($"{s.merchantName}({s.quantity}枚@{MerchantOrderConfig.FormatClock(s.arrivalMin)})");
                Debug.Log($"  [最优路线] {r.vehicleName}: 载重 {r.load}/{r.capacity} | 里程 {r.totalDistanceKm:F2}km | 运费 ¥{r.totalTransportCost:F2} | 站点: {string.Join(" -> ", names)}");
            }

            // 突发碰伤场景复测
            var bruisedInv = OrchardJointOptimizer.ApplyTransitBruiseEvent(inv, out string evtMsg);
            var bruisedScenario = DispatchScenarioConfig.CreateDefault(bruisedInv);
            var bruisedOpt = OrchardJointOptimizer.SolveJointOptimal(bruisedScenario, bruisedInv);
            var bruisedEval = OrchardJointOptimizer.EvaluatePlan(bruisedScenario, bruisedInv, bruisedOpt);
            Debug.Log($"[金橙智农·自检] {evtMsg}\n  重规划最优净收益 ¥{bruisedEval.netProfit:F2} | 运费 ¥{bruisedEval.totalTransportCost:F2} | 满足率 {bruisedEval.orderFulfillmentRate * 100f:F1}%");

            // 极限低 C 库存测试（验证算法会自动放弃运费高于毛利的不划算停靠）
            var tinyCInv = new Level1BatchResult { countA = 80, countB = 150, countC = 4, countD = 10, isFromLevel1 = true };
            var tinyCScenario = DispatchScenarioConfig.CreateDefault(tinyCInv);
            var tinyCOpt = OrchardJointOptimizer.SolveJointOptimal(tinyCScenario, tinyCInv);
            var tinyCEval = OrchardJointOptimizer.EvaluatePlan(tinyCScenario, tinyCInv, tinyCOpt);
            int plantAlloc = tinyCOpt.assignments[3].TotalAllocated;
            Debug.Log($"[金橙智农·自检] 极少量 C 级测试 (C=4枚, 毛利仅¥5.6): 算法对南苑加工厂分配={plantAlloc}枚（0表示算法自动放弃了不划算的绕路），净收益 ¥{tinyCEval.netProfit:0.00}");
        }

        /// <summary>
        /// BatchMode 一键校验入口：生成场景并运行算法自检
        /// </summary>
        public static void BatchBuildAndVerify()
        {
            CreateAndSaveLevel2Scene();
            RunJointOptimizerSelfTest();
        }

        [MenuItem("金橙智农/7. 一键整合 3D 发运实景到第二关场景")]
        public static void IntegrateCitrusDispatchIntoLevel2Scene()
        {
            const string demoScenePath = "Assets/CitrusDispatch/Demo.unity";
            if (!File.Exists(demoScenePath))
            {
                Debug.LogWarning(
                    "[金橙智农] 未检测到 Assets/CitrusDispatch/Demo.unity。" +
                    "请先导入 Factory/Dispatch/CitrusDispatch-2022.unitypackage（Unity 2022.3 主仓库）" +
                    "或 CitrusDispatch-Unity6.unitypackage（Unity 6 工程）后再执行本菜单。");
                return;
            }

            EditorSceneManager.OpenScene(demoScenePath, OpenSceneMode.Single);

            var existing = Object.FindFirstObjectByType<OrderDispatchPanelController>();
            if (existing == null)
            {
                var hostObj = new GameObject("OrderDispatchSystem");
                var ctrl = hostObj.AddComponent<OrderDispatchPanelController>();
                ctrl.showTaskCardOnStart = true;
                ctrl.allowDefaultFallbackInventory = true;
                ctrl.defaultDispatchPlaybackSpeed = 1.5f;
            }

            string dir = Path.GetDirectoryName(Level2ScenePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Level2ScenePath);
            EnsureSceneInBuildSettings(Level2ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[金橙智农] 已将 3D 发运实景 (CitrusDispatch/Demo.unity) 与第二关联合调度台整合保存为：{Level2ScenePath}（已加入 Build Settings）。点击 Play 即可体验！");
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].path, scenePath, System.StringComparison.OrdinalIgnoreCase))
                {
                    list[i].enabled = true;
                    EditorBuildSettings.scenes = list.ToArray();
                    return;
                }
            }
            list.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
#endif
