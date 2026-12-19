# 最后一托货怎么发走

**主工程同学只需下载 [Unity 2022.3 发运包](https://github.com/Gytid8/orchard-digital-twin/raw/refs/heads/main/Factory/Dispatch/CitrusDispatch-2022.unitypackage)。** 包内含示例场景、预制体、模型、贴图和动画脚本。仅查看镜头可直接[下载 29 秒录像](https://github.com/Gytid8/orchard-digital-twin/raw/refs/heads/main/Factory/Dispatch/CitrusDispatch.mp4)（1080p，30 fps）。

![左侧码垛，搬运车把最后一托送往右侧货车](Preview.jpg)

## 先看效果

1. 保存正在编辑的场景。在 Unity 选择 **Assets → Import Package → Custom Package…**，选中 `CitrusDispatch-2022.unitypackage`，保留完整勾选并导入。已克隆仓库的同学可以直接选 `Factory/Dispatch/` 里的包。
2. 等待编译完成，在 **Game** 视窗选 **16:9**。本仓库的普通 Play 由 [OrchardAutoPlayBootstrap](../../Assets/Scripts/StoryRecap/Editor/OrchardAutoPlayBootstrap.cs) 指向序章。选择 **Tools → Citrus Dispatch → Preview Once** 可临时播放发运镜头，停止后恢复原启动场景。该菜单不会把演示场景加进构建列表。
3. 在没有启动场景锁定的空白工程中，也可以打开 `Assets/CitrusDispatch/Demo.unity` 后点 Play。开场时托盘已有两层货，最后两排码好后，搬运车接货、升高并送入车厢。卷帘门关闭，信号转绿，货车约在第 21.55 秒起步，第 29 秒镜头结束。

主仓库标记为 `2022.3.62f3`。2022 版使用本机 `2022.3.62f2c1` 的 Built-in 管线打包和验证。使用独立 Unity 6 工程的同学可以改用 [Unity 6 版](https://github.com/Gytid8/orchard-digital-twin/raw/refs/heads/main/Factory/Dispatch/CitrusDispatch-Unity6.unitypackage)，该版在 `6000.3.25f1` 验证，通过 `Demo.unity` 预览。**两个包共用同一资源目录，只导入其中一个。** 已编辑过 `Assets/CitrusDispatch/` 时，先保存现有改动。

## 在第二关使用

| 目标 | 操作 |
| --- | --- |
| 保留录像中的固定构图 | 以 `Demo.unity` 为模板，另存为关卡场景。保留仓库、灯光和固定相机。需要在运行时切换到它时，将另存的场景加入 Build Settings，并在确认发运后加载。 |
| 接到自己搭好的工厂 | 拖入 `Assets/CitrusDispatch/DispatchLine.prefab` 一次。沿用自己的相机和灯光。移除或隐藏重叠的静态货车、货箱和旧版 `PackingLine`。示例场景已经包含一份预制体。 |
| 只做视频过场 | 把 MP4 复制到项目的 `Assets` 下，交给 VideoPlayer 播放。视频已经包含完整的装车和驶离动作。 |

**摆放基准**　根节点在码垛区地面中心，单位为米，建议保持等比缩放。货车起点的局部坐标为 `(8.45, 0, 7.65)`，车头朝局部 +Z。厂门约在 Z = 10.7，驶出后向 +X 转弯，车身中心最终约在 `(21.04, 0, 22.33)`。留出车身、转弯和搬运车退让的空间。若工厂朝向不同，整体旋转预制体。

### 点击“确认发运”后开始

1. 在根节点的 **Dispatch Cycle** 组件上取消 **Autoplay** 和 **Loop**，保持 **Start Seconds = 0**、**Speed = 1**。
2. 在订单控制器中引用该组件，将以下成员放入现有类中。把按钮的 `OnClick` 绑定到 `ConfirmDispatch`，确认订单后只触发一次。

```csharp
[UnityEngine.SerializeField] private CitrusDispatch.DispatchCycle dispatch;

public void ConfirmDispatch()
{
    dispatch.Restart();
    dispatch.autoplay = true;
}
```

3. 在 Inspector 中把场景内的 `DispatchLine` 根节点拖入该字段。用 `dispatch.Finished` 判断是否结束，结束后只执行一次结算或切场。开启 **Loop** 会循环重播。

这里播放固定的发运过程。订单数量、优先级和车辆分配仍由第二关负责。演示中的货物数量固定，尚未绑定真实订单数据。使用 URP 时包内会尝试在运行时适配材质，正式演示前请在目标项目复核灯光和贴图。

[返回项目首页](../../README.md) · [整厂静态分件与定位表](../../FACTORY_HANDOFF.Rmd)
