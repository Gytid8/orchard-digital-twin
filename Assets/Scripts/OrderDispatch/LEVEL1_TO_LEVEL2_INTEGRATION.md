# 第二关「分拣与配送联合调度台」接入与交接说明

本模块位于 `Assets/Scripts/OrderDispatch/`，命名空间为 `JinChengZhiNong.Dispatch`，与仓库 `Gytid8/orchard-digital-twin` 现有脚本（`JinChengZhiNong.Story`、`JinChengZhiNong.Orchard`）采用一致的纯代码 uGUI 风格和 `金橙智农` 菜单规范，可直接整体拷贝并入主仓库，零资源冲突。

---

## 一、核心文件清单

| 文件 | 职责 |
|---|---|
| `OrchardDispatchModels.cs` | 统一数据结构：果实等级 `FruitGrade` (`A/B/C/D`)、第一关交接包 `Level1BatchResult`、商户订单配置、双车配置、联合评估指标 |
| `OrchardLevelHandoff.cs` | **第一关 → 第二关交接总线**（静态内存交接 + 事件回调 + JSON 文件读取 + 默认兜底库存） |
| `OrchardJointOptimizer.cs` | **分拣分配 × 双车路径联合优化求解器**（11 节点整数最小费用流 + 精确双车路径/时间窗枚举 + 突发碰伤重规划） |
| `OrchardDispatchGraphics.cs` | 视觉色板、动态抗锯齿圆角 9-Slice Sprite、风格化果园配送底图与动态路线/车辆动画渲染 |
| `CitrusDispatchBridge.cs` | **队友 3D 发运包（`CitrusDispatch.DispatchCycle`）零耦合反射桥接**，自动检测场景中是否含 `DispatchLine`，支持待命/倍速/跳过/阶段文案 |
| `OrderDispatchPanelController.cs` | 第二关完整交互面板（前置任务卡、三栏调度台、人工/算法地图切换、费用规则弹窗、分阶段求解动画、联合对比结算弹窗、3D 实景发车覆盖 HUD、突发碰伤重算） |
| `Editor/OrderDispatchEditorTools.cs` | Unity 顶部菜单 `金橙智农/4~7`：一键建场景、挂入当前场景、运行算法自检、一键整合 3D 发运实景到第二关场景 |

---

## 二、第一关如何接入第二关（任选 1 种，仅需 1~3 行代码）

在第一关（或一二关过场动画结束时）引入命名空间：

```csharp
using JinChengZhiNong.Dispatch;
```

### 方式 1（最推荐）：传第一关抽样采摘数，自动按 `1:20` 映射至当日批次并跳转第二关

```csharp
// 假设第一关评委抽样摘了 15 颗（经 AI 复核为 A=5, B=6, C=3, D=1，其中纠偏 2 颗人工误判）
OrchardLevelHandoff.SubmitSampledPickingResult(
    sampleA: 5,
    sampleB: 6,
    sampleC: 3,
    sampleD: 1,
    scaleFactor: 20,                // 自动放大为 A=100, B=120, C=60, D=20
    humanMisclassifiedSamples: 2,   // 顶部会提示「AI 复核拦截 40 枚误判果」
    humanTimeSec: 38.5f,
    aiTimeSec: 9.2f,
    loadLevel2Scene: true           // 自动加载 Level2_OrderDispatch 场景
);
```

### 方式 2：直接传第一关逐颗判定的 `List<FruitGrade>`

```csharp
OrchardLevelHandoff.SubmitFromGradeList(
    aiVerifiedGrades: pickedGradeList,
    scaleFactor: 20,
    humanMisclassifiedSamples: miscount,
    loadLevel2Scene: true
);
```

### 方式 3：直接传第二关最终批次数量

```csharp
OrchardLevelHandoff.SubmitBatchAndLoadLevel2(countA: 100, countB: 150, countC: 80, countD: 20);
```

### 方式 4：外部 Python / AI 视觉脚本通过 JSON 文件对接

将检测结果写入 `Assets/StreamingAssets/OrchardData/level1_handoff.json`，第二关启动时自动优先读取：

```json
{
  "sourceLabel": "来源：第一关 YOLO 视觉分选复核入库",
  "isFromLevel1": true,
  "countA": 100,
  "countB": 150,
  "countC": 80,
  "countD": 20,
  "rawSampleCount": 17,
  "scaleFactor": 20,
  "humanMisclassifiedSamples": 2,
  "aiCorrectedCount": 40,
  "unitLabel": "枚"
}
```

### 方式 5：如果第一关与第二关在同一个场景内切换

直接调用场景中 `OrderDispatchPanelController` 的公开方法即可即时刷新整张面板：

```csharp
dispatchController.ApplyIncomingInventory(batchResult, showTaskCard: true);
```

---

## 三、分拣 × 配送融合优化数学模型

联合决策同时求解各等级分配量 $x_{ij} \in \mathbb{Z}_{\ge 0}$、每张订单的承运车辆 $v_j \in \{0, 1, 2\}$ 与车辆访问顺序 $\pi_v$：

$$\max Z = \sum_{i \in \{A,B,C\}} \sum_{j=1}^{4} (p_j - c_{ij}) x_{ij} - \sum_{v \in \{1,2\}} \Big( F_v \cdot \mathbb{I}(L_v > 0) + \alpha_v \cdot D(\pi_v) + \beta \cdot T_{\text{late}}(\pi_v) \Big)$$

- **分拣决定路径**：某商户若分配量为 `0`，则对应车辆自动不绕行该站点（不产生额外里程和超时）；当极少数低价果的毛利低于新增停靠运费时，算法会自动放弃不划算的绕路。
- **精确全局求解**：底层结合「双车路径/时间窗全排列最优子问题 + 11 节点整数最小费用流」，在 `< 1 ms` 内求得全局精确最优解。

---

## 四、在 Unity 中快速预览

1. 打开工程 `D:\Unity\My project (3)`（Unity `6000.3.25f1`）。
2. 点击顶部菜单 **`金橙智农 → 4. 打开或创建第二关调度场景 (Level2_OrderDispatch)`**（或 **`5. 在当前场景挂入第二关调度台`**）。
3. 点击 **Play** 即可完整体验：
   - 前置任务卡 → 手动拖动滑块分拣 + 切车/调序 → 实时看地图路线与运费变化 → 点击 **`提交并智能统筹`** 看利润差对比 → 点击 **`模拟第一关入库`** 或 **`突发模拟：运输碰伤重分级`** 验证动态重规划。
4. 如需一键将整个模块合入 `Gytid8/orchard-digital-twin`，只需复制 `Assets/Scripts/OrderDispatch/` 和 `Assets/Scenes/Level2_OrderDispatch.unity` 即可。
