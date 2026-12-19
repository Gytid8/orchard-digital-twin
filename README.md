# 金橙智农 · 两关联动 Demo

[下载 Windows 试玩版](https://github.com/Gytid8/orchard-digital-twin/archive/refs/heads/demo/orchard-two-level-win64.zip)　·　[下载 Unity 6 完整工程](https://github.com/Gytid8/orchard-digital-twin/archive/refs/heads/unity6/orchard-two-level-demo.zip)

解压整个试玩包，双击 `OrchardDemo.exe`。首次演示可跳过前情提要。第一关结算后点击 **前往第二关**，第二关可保留示例排单直接试运行。完成任务后可以返回首页。

![统筹优化实机界面](Docs/Demo/5.png)

## 从果园到配送

1. 选中 T01 号橙树。两张图各标 10 颗，逐张确认。把橙子分到五个果篮，放错后重试。看完 AI 检测模拟和自动分选，进入[第一关结算](Docs/Demo/first-result.png)。
2. 点击 **前往第二关**。在[装箱交接](Docs/Demo/1.png)核对“第一关入库”和可配送数量。每一步有独立的[橙枝任务卡](Docs/Demo/task.png)，可从左上角回看。
3. [配送订单](Docs/Demo/2.png)展示收货等级、单价和收货时间窗。08:00 两车从仓库出发，每笔订单由一辆车负责，一辆车可连续送多站。
4. [手动排单](Docs/Demo/3.png)中点“配果”调数量，点车号换车，拖商户插画或用箭头调序。未配货的商户会跳过。车辆超载时要先减量或换车。试试把 A 级果留给礼盒坊，再对比净收益。模拟碰伤会改变本批库存。
5. **发车试跑** 串起[抓箱](Docs/Demo/film1.png)、[装车](Docs/Demo/film19.png)和[驶离](Docs/Demo/film29.png)。可暂停、加速和查看[配送地图](Docs/Demo/map.png)。3D 展示一个 29 秒装车周期，默认 1.5 倍速。两车的预计到站时间由路线分别计算。
6. **智能调度** 比较同一批库存下的两套方案。时间轴包含行车、等候、卸货和返仓。可回放推荐方案或直接看[配送结算](Docs/Demo/6.png)。点击“重新排单”保留本批货，完成任务后可回到首页。

## 为什么有 320 枚可配送

采用第二关现有的抽样换算规则，每颗样果代表 20 枚。按第一关最终分级入库，首次分错记录用于评价，纠正后不重复扣减库存。

| 第一关 | 第二关 | T01 实测入库 |
|---|---|---:|
| 特级 4 颗 | A 精品 | 80 |
| 一级 4 颗、二级 4 颗 | B 普通 | 160 |
| 加工 4 颗 | C 加工 | 80 |
| 不合格 4 颗 | D 剔除 | 80 |

第一关是样果收入，第二关是放大批次的配送净收益，两个数值分别展示。第一关 AI 检测按样例答案回放。第二关使用仓库的 `OrchardJointOptimizer` 联合计算配果、车辆与站序。净收益等于销售收入减去分拣包装费、发车费、里程费和迟到罚金。示例价格与时长用于教学。

## Unity 开发与验证

- 基于第一关 `73c284e` 和主线第二关 `4c90d94`，使用 **Unity 6000.3.25f1**。打开项目根目录，双击 `Assets/Scenes/PrologueScene.unity` 后点 Play。直接打开 `Level2_OrderDispatch.unity` 将使用交接接口读取的批次或默认演示库存，默认可配送 330 枚。
- [第一关入口](Assets/OrchardGame/06_GameManager/Runtime/OrchardLevel.cs) 的 `DispatchBatch` 负责转级并调用 [交接接口](Assets/Scripts/OrderDispatch/OrchardLevelHandoff.cs)。第二关[页面](Assets/Scripts/OrderDispatch/DispatchBook.cs)、[布局](Assets/Scripts/OrderDispatch/DispatchBookView.cs)和[运镜](Assets/Scripts/OrderDispatch/DispatchCamera.cs)与原算法分开。场景已恢复仓库、发运预制体及材质引用。关闭 `followDispatchCamera` 可使用固定机位。
- 从菜单 **金橙智农 → 两关演示 → 构建 Windows x64** 生成 `Builds/Windows/OrchardDemo.exe`。如需迁移，可用同一菜单导出完整资源包。仓库 `Delivery` 目录中的两个旧包仅对应第一关。
- Unity Play Mode 已从首页跑到两关结算并返回首页。自动检查含错误分类重试、任务卡暂停、库存传递、拖动调序、超载拦截、推荐回放与碰伤重排。初始示例排单净收益 601.83 元，推荐方案 921.15 元，准时订单从 2 单升至 4 单。重新分配或模拟碰伤会改变结果。
- Unity 6 批处理重载时记录过一次 `UnityEditor.Search.SearchDatabase` 索引异常，关卡测试继续完成。自动点击截图里的操作用时仅供流程验证。

