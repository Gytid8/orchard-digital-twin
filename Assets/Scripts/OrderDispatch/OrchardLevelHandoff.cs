using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JinChengZhiNong.Dispatch
{
    /// <summary>
    /// 第一关 -> 第二关 标准数据交接总线（无场景依赖、零耦合）。
    ///
    /// 【第一关队友只需 1 行代码即可接入】：
    /// 方式 A（直接传批次库存）：
    ///     OrchardLevelHandoff.SubmitBatchAndLoadLevel2(countA, countB, countC, countD);
    ///
    /// 方式 B（传第一关抽样摘果结果，自动按 1:20 映射到合作社批次）：
    ///     OrchardLevelHandoff.SubmitSampledPickingResult(sampleA, sampleB, sampleC, sampleD,
    ///         scaleFactor: 20, humanMisclassified: 2, humanTimeSec: 38.4f, aiTimeSec: 9.6f);
    ///
    /// 方式 C（传第一关逐颗打标的 FruitGrade 列表）：
    ///     OrchardLevelHandoff.SubmitFromGradeList(pickedGrades, scaleFactor: 20);
    ///
    /// 方式 D（跨进程/离线 JSON 文件，适合 Python AI 检测脚本直接输出）：
    ///     写入 Assets/StreamingAssets/OrchardData/level1_handoff.json，第二关启动时自动读取。
    /// </summary>
    public static class OrchardLevelHandoff
    {
        public const string DefaultLevel2SceneName = "Level2_OrderDispatch";
        public const string DefaultHandoffJsonRelativePath = "OrchardData/level1_handoff.json";

        private static Level1BatchResult pendingBatch;

        /// <summary>当第一关提交新库存时触发（若第二关与第一关在同一场景中切换，可直接监听此事件）</summary>
        public static event Action<Level1BatchResult> OnBatchSubmitted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            pendingBatch = null;
            OnBatchSubmitted = null;
        }

        public static bool HasPendingLevel1Data => pendingBatch != null && pendingBatch.isFromLevel1;

        /// <summary>
        /// 方式 A：直接提交第二关批次库存（不切场景）
        /// </summary>
        public static void SubmitBatch(Level1BatchResult batch)
        {
            if (batch == null) return;
            pendingBatch = batch.Clone();
            pendingBatch.isFromLevel1 = true;
            if (string.IsNullOrWhiteSpace(pendingBatch.sourceLabel))
                pendingBatch.sourceLabel = "来源：第一关 AI 复核入库";

            Debug.Log($"[金橙智农·交接] 已接收第一关库存：A={pendingBatch.countA}, B={pendingBatch.countB}, C={pendingBatch.countC}, D={pendingBatch.countD} ({pendingBatch.unitLabel})");
            OnBatchSubmitted?.Invoke(pendingBatch.Clone());
        }

        /// <summary>
        /// 方式 A 快捷版：提交第一关库存并切换到第二关场景
        /// </summary>
        public static void SubmitBatchAndLoadLevel2(
            int countA, int countB, int countC, int countD,
            int humanMisclassified = 0,
            string level2SceneName = DefaultLevel2SceneName)
        {
            SubmitBatch(new Level1BatchResult
            {
                sourceLabel = "来源：第一关采摘复核入库",
                isFromLevel1 = true,
                countA = Mathf.Max(0, countA),
                countB = Mathf.Max(0, countB),
                countC = Mathf.Max(0, countC),
                countD = Mathf.Max(0, countD),
                rawSampleCount = Mathf.Max(0, countA + countB + countC + countD),
                scaleFactor = 1,
                humanMisclassifiedSamples = Mathf.Max(0, humanMisclassified),
                aiCorrectedCount = Mathf.Max(0, humanMisclassified),
                unitLabel = "枚"
            });

            if (!string.IsNullOrEmpty(level2SceneName) && Application.CanStreamedLevelBeLoaded(level2SceneName))
            {
                SceneManager.LoadScene(level2SceneName);
            }
        }

        /// <summary>
        /// 方式 B：提交第一关抽样采摘数（例如摘了 10~15 颗），按 scaleFactor（默认 1:20）放大为合作社当日总批次
        /// </summary>
        public static Level1BatchResult SubmitSampledPickingResult(
            int sampleA, int sampleB, int sampleC, int sampleD,
            int scaleFactor = 20,
            int humanMisclassifiedSamples = 0,
            float humanTimeSec = 0f,
            float aiTimeSec = 0f,
            float humanRevenue = 0f,
            float aiRevenue = 0f,
            bool loadLevel2Scene = false,
            string level2SceneName = DefaultLevel2SceneName)
        {
            int mult = Mathf.Max(1, scaleFactor);
            int totalSamples = Mathf.Max(0, sampleA) + Mathf.Max(0, sampleB) + Mathf.Max(0, sampleC) + Mathf.Max(0, sampleD);

            var payload = new Level1BatchResult
            {
                sourceLabel = mult > 1
                    ? $"来源：第一关抽样 {totalSamples} 颗（按 1:{mult} 映射至当日批次）"
                    : $"来源：第一关实采 {totalSamples} 颗",
                isFromLevel1 = true,
                countA = Mathf.Max(0, sampleA) * mult,
                countB = Mathf.Max(0, sampleB) * mult,
                countC = Mathf.Max(0, sampleC) * mult,
                countD = Mathf.Max(0, sampleD) * mult,
                rawSampleCount = totalSamples,
                scaleFactor = mult,
                humanMisclassifiedSamples = Mathf.Max(0, humanMisclassifiedSamples),
                aiCorrectedCount = Mathf.Max(0, humanMisclassifiedSamples) * mult,
                level1HumanTimeSeconds = humanTimeSec,
                level1AiTimeSeconds = aiTimeSec,
                level1HumanRevenue = humanRevenue,
                level1AiRevenue = aiRevenue,
                unitLabel = "枚"
            };

            SubmitBatch(payload);

            if (loadLevel2Scene && !string.IsNullOrEmpty(level2SceneName) && Application.CanStreamedLevelBeLoaded(level2SceneName))
            {
                SceneManager.LoadScene(level2SceneName);
            }

            return payload;
        }

        /// <summary>
        /// 方式 C：直接传入第一关逐颗判定的品质列表（例如 List&lt;FruitGrade&gt;）
        /// </summary>
        public static Level1BatchResult SubmitFromGradeList(
            IReadOnlyList<FruitGrade> aiVerifiedGrades,
            int scaleFactor = 20,
            int humanMisclassifiedSamples = 0,
            bool loadLevel2Scene = false,
            string level2SceneName = DefaultLevel2SceneName)
        {
            int a = 0, b = 0, c = 0, d = 0;
            if (aiVerifiedGrades != null)
            {
                for (int i = 0; i < aiVerifiedGrades.Count; i++)
                {
                    switch (aiVerifiedGrades[i])
                    {
                        case FruitGrade.A: a++; break;
                        case FruitGrade.B: b++; break;
                        case FruitGrade.C: c++; break;
                        case FruitGrade.D: d++; break;
                    }
                }
            }
            return SubmitSampledPickingResult(a, b, c, d, scaleFactor, humanMisclassifiedSamples,
                loadLevel2Scene: loadLevel2Scene, level2SceneName: level2SceneName);
        }

        /// <summary>
        /// 第二关启动时调用：优先级 内存交接数据 > StreamingAssets JSON > 默认演示库存
        /// </summary>
        public static Level1BatchResult GetActiveBatchOrDefault()
        {
            if (pendingBatch != null)
                return pendingBatch.Clone();

            if (TryLoadFromStreamingAssetsJson(out var jsonBatch))
                return jsonBatch;

            return Level1BatchResult.CreateDefaultDemo();
        }

        /// <summary>
        /// 清空暂存数据（重置演示时可用）
        /// </summary>
        public static void Clear()
        {
            pendingBatch = null;
        }

        /// <summary>
        /// 方式 D：尝试从 Assets/StreamingAssets/OrchardData/level1_handoff.json 读取外部 AI/第一关输出
        /// </summary>
        public static bool TryLoadFromStreamingAssetsJson(out Level1BatchResult result)
        {
            result = null;
            string fullPath = Path.Combine(Application.streamingAssetsPath, DefaultHandoffJsonRelativePath);
            if (!File.Exists(fullPath)) return false;

            try
            {
                string json = File.ReadAllText(fullPath);
                var parsed = JsonUtility.FromJson<Level1BatchResult>(json);
                if (parsed != null && parsed.TotalAll > 0)
                {
                    parsed.isFromLevel1 = true;
                    if (string.IsNullOrWhiteSpace(parsed.sourceLabel))
                        parsed.sourceLabel = "来源：外部 JSON 交接文件 (level1_handoff.json)";
                    result = parsed;
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[金橙智农·交接] 读取 level1_handoff.json 失败: " + ex.Message);
            }
            return false;
        }

        /// <summary>
        /// 导出当前批次为标准 JSON 字符串（方便与第一关/Python AI 联调）
        /// </summary>
        public static string ExportToJson(Level1BatchResult batch)
        {
            return JsonUtility.ToJson(batch ?? Level1BatchResult.CreateDefaultDemo(), true);
        }
    }
}
