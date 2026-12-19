# 01 果园交互 · TreeStage

玩家在入口点 T01 树冠、树干或果实后，镜头用约 1 秒靠近路边的橙子。镜头到位时，01 将树号交给 06。06 保存当前相机状态，停止 01，再打开 02 的同树第一张图。整套交付要保留本目录及配套的 .meta。

## 把组件放进第一关

1. 使用 Unity 6000.3.25f1。先确保 06 已提供 `Assets/OrchardGame/00_Shared/Runtime/OrchardContracts.cs`，签名见 [INTERFACE.md](../INTERFACE.md)。缺少接口时，这个模块不能单独编译。
2. 在第一关场景中复用一份 `Assets/ZiguiOrchard/ZiguiOrchard.prefab`。把实例根命名为 `LevelOrchard`，保留子层级不变。原脚本 `ZiguiOrchardRuntimeBridge` 会在场景名为 `Entrance` 或场内有名为 `ZiguiOrchard` 的对象时自动开启测试采摘和额外 HUD。请避免触发它。
3. 拖入 [TreeStage.prefab](Prefabs/TreeStage.prefab)，保持启用。将根节点的 TreeStage 拖给 06 的 MonoBehaviour 引用。预制体已有树表、着色器及推进时长，无需为橙树挂脚本或加碰撞体。
4. 06 准备相机、一个 EventSystem 和带 GraphicRaycaster 的 Canvas。打开 Orchard 页面，使用铺满画布的 slots.overlay 与 slots.setHint。装饰图、透明背景请关闭 Raycast Target，交互按钮保持开启。
5. 入口和重开时由 06 设定镜头。传入已实例化的果园根、相机、页面插槽，以及 02 图库中已验证有图片和有效果实的树号。首轮只传 T01。没有有效图时传空数组，01 会显示诊断提示。当前预制体支持 T01、T02。其他树未标定，不会开放。

```csharp
// 06 的调用示意，以下变量由主流程提供
var root = session.orchardRoot;
var cam = session.camera;
cam.transform.position = root.TransformPoint(new Vector3(14.02f, 3.27f, -6.08f));
cam.transform.LookAt(root.TransformPoint(new Vector3(15.28f, 2.86f, 17f)), root.up);
cam.fieldOfView = 36.85f;
cam.nearClipPlane = .05f;
cam.farClipPlane = 350f;
session.slots = ui.Open(Page.Orchard, "", "");
var stage = (ITreeStage)treeStageComponent;
stage.Begin(session, validTreeIds, treeId =>
{
    // 先按主流程的批次序号判断回调仍有效，保存机位和树号
    stage.Stop();
    ui.Close();
    // 由 06 启动 treeId 对应的第一轮标注
});
```

## 给 02、04 和 06 的机位

坐标单位为米，均在果园根节点的本地坐标系下。相机保持透视，竖直视角 36.85°。下面的目标是看向的点。

| 对象 | 层级 | 相机位置 | 看向目标 |
|---|---|---|---|
| 入口 | 果园根 | 14.02, 3.27, -6.08 | 15.28, 2.86, 17 |
| T01 | Citrus/T01 | 16.42, 2.65, 1.60 | 17.841175, 2.371771, 5.09 |
| T02 | Citrus/T02 | 12.60, 5.70, 6.65 | 10.462791, 2.809726, 11.032448 |

T01 对准 `Pick_T01_T01_Zigui_navel_06` 的球心。T02 对准该树独立果实的平均球心，机位抬高以避开更靠前的 T28。T02 从入口只露出少量枝叶，首轮建议先用 T01。02 最终图若换视角，请一起调整对应终点。

## 验证和维护

- 菜单 **Tools → 金橙智农 → 01 果园交互 → 校验树表与果实归属** 校验项目根下 Orchard/Data 的两份 CSV 与原始预制体。重建 TreeStage 会用编辑器脚本内的机位和时长默认值重写本模块预制体。原始果园不变。
- 选取时只为允许的树分配编号。用深度缓冲将果园根下可见 MeshRenderer 绘入屏幕坐标索引，地形、墙、其余树均写零。适用于现有静态不透明模型。相机、根节点或分辨率变化时重算，入口稳定时复用。额外遮挡物若放在果园根外，不参与这一判定。请避免在选树等待期间持续移动相机，GPU 读回有开销。
- 点击时先检测 UI。点中后即锁住本轮，清理标记及索引。Stop 可重复调用，中断时停在当前位置，不回传，不复位。相机只在推进期间由 01 控制。
- [验收和交接](../../../Docs/果园第一关/01_果园交互/交接记录.md) 记录实测分辨率、截图和剩余联调工作。
