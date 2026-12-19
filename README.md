# orchard-digital-twin

**金橙智农** —— 融合AI视觉采摘与智能订单调度的果园数字孪生系统

## 金橙智农 · Unity 一体化工程（打开即玩：启动首页 → 前情提要 → 秭归果园 3D 漫游）

本仓库根目录即为完整的 Unity 工程（`Unity 2022.3.62f3` Built-in 管线，与秭归果园原始打包版本一致，内置离线 `com.coplaydev.unity-mcp` 插件）。拉取后直接用 Unity Hub 打开根目录，**无需任何手动菜单配置，直接点击顶部 Play（▶）即可完整运行**：

* **完整体验链路（自动引导，Build Settings 已自动锁死）**：
  1. **启动首页**：打开工程点击 Play 自动从 `Assets/Scenes/PrologueScene.unity` 启动，展示「金橙智农」高清封面（`StartScreen.png`），点击 **「进入体验 →」**（或按 `Enter`/`Space`）平滑淡入前情提要。
  2. **三幕嵌入视频前情提要**：由 [OrchardStoryRecapController.cs](Assets/Scripts/StoryRecap/OrchardStoryRecapController.cs) 驱动，支持三幕 H.264 视频循环播放、圆角遮罩、高清 `<` / `>` 翻页箭头与键盘 `←`/`→`/`Space`/`Esc` 快捷键；第一二幕点 **「跳过剧情 »」**、第三幕点 **「立即体验 »」** 直接切入 3D 秭归果园场景。
  3. **秭归果园 3D 实景与自由漫游**：已无损整合 `Assets/ZiguiOrchard/`（完整保留原始 GUID 与 70 个 Built-in 材质）；进入 `Entrance.unity` 后，[ZiguiOrchardRuntimeBridge.cs](Assets/Scripts/Orchard/ZiguiOrchardRuntimeBridge.cs) 与 [ZiguiOrchardCameraController.cs](Assets/Scripts/Orchard/ZiguiOrchardCameraController.cs) 自动挂载运行：
     * **`WASD` / 方向键**：水平平滑漫游（自动贴合地形防穿地）；**`Shift`**：加速；**`Q / E`**：升降视角高度
     * **按住鼠标右键拖动**：自由转动视角
     * **左键点击橙子**：实时测试采摘（自动索引 90 棵橙树与 939 颗可采摘 `Pick_*` 果实）
     * **顶部「« 返回首页」**：一键回到首页循环演示
* **核心数据与多媒体路径**：
  * 首页与前情提要：`Assets/StreamingAssets/StoryRecap/`（`StartScreen.png`、`StoryRecapBackdrop.png`、`StoryArrowPrev/Next.png`、`StoryShot1~3.mp4/.jpg` 等）
  * 果园坐标数据：`Assets/StreamingAssets/OrchardData/`（`Trees.csv`、`Fruit.csv`）

## 第二关 · 封箱、装车与发车

**[下载主工程用的 Unity 2022.3 包](https://github.com/Gytid8/orchard-digital-twin/raw/refs/heads/main/Factory/Dispatch/CitrusDispatch-2022.unitypackage)**　·　[组装与订单按钮接入](Factory/Dispatch/README.md)　·　[29 秒实机录像](https://github.com/Gytid8/orchard-digital-twin/raw/refs/heads/main/Factory/Dispatch/CitrusDispatch.mp4)

导入后选择 **Tools → Citrus Dispatch → Preview Once**，可以单独预览发运镜头。停止后，普通 Play 仍从序章启动。整段演示已包含模型、动画脚本、相机和灯光，无需另下整厂分件。接入关卡时使用 `DispatchLine.prefab`，由订单界面触发播放。

<details><summary>查看装车画面</summary>

![发运镜头中的封箱线、升降搬运车与货车](Factory/Dispatch/Preview.jpg)

</details>

## 智能分选中心 · Unity 分件

**[下载工厂 Unity 包（约 52 MiB）](https://github.com/Gytid8/orchard-digital-twin/raw/refs/heads/main/Factory/Unity/ZiguiFactory.unitypackage)**　·　[工厂 AI 交接说明 Rmd](FACTORY_HANDOFF.Rmd)　·　[总装 Blender](Factory/Source/Citrus.blend)　·　[俯视图](Factory/Docs/A07.png)　·　[分件定位表](Factory/Data/Placement.csv)

使用 Unity 6000.3.25f1 验证。通过 **Assets → Import Package → Custom Package…** 导入，打开 `Assets/ZiguiFactory/` 查看六组资源。包内有 109 个 FBX 和 30 张贴图，导入后由同学在自己的场景里摆放。使用 URP 时请先阅读工厂 Rmd 的材质说明。

<details><summary>查看分选中心总装效果和内部布局</summary>

![分选中心正立面，Blender 渲染](Factory/Docs/A01.png)
![分选中心揭顶轴测，Blender 渲染](Factory/Docs/A04.png)

</details>

## 秭归果园 · Unity 接入

**[下载完整 Unity 包（约 53 MB）](https://github.com/Gytid8/orchard-digital-twin/raw/refs/heads/main/Orchard/Unity/ZiguiOrchard.unitypackage)**　·　[给 AI 的接入说明](AI_HANDOFF.Rmd)　·　[树号及地形图](Orchard/Docs/Plan.png)

已有 Unity 项目的同学只需下载上面的包，无需安装 Blender 或下载整个仓库。打包版本为 Unity 2022.3.62f2c1，默认使用 Built-in 渲染管线。

1. 在 Unity 里保存当前场景，选择 **Assets → Import Package → Custom Package…**，选中下载的文件，保留全部勾选并导入。
2. 等待编译完成，打开 `Assets/ZiguiOrchard/Entrance.unity` 预览。使用 URP 时在 **Tools → Zigui Orchard → Use URP materials** 切换果园材质。可用同菜单的 **Use Built-in materials** 切回。菜单只处理本包 Materials 目录，切换前先保存手工调整。HDRP 需另配材质。
3. 回到自己的场景，将 `Assets/ZiguiOrchard/ZiguiOrchard.prefab` 拖到层级面板。保持根节点位置和旋转为零、缩放为一，即可与坐标表对应。项目自己的相机和灯光可以继续用。

包内含 3 个 FBX、地面与远山贴图、70 个材质、果园预制体、示例场景和材质切换工具。使用预制体时无需再拖入 FBX。若同名目录下已有修改，请先提交或备份。

## 开发交接

| 内容 | 入口 | 用途 |
|---|---|---|
| 场地及建筑 | [Site.fbx](Orchard/FBX/Site.fbx) | 主地形、房屋、石墙、围栏、道具、江景等 |
| 橙树 | [Citrus.fbx](Orchard/FBX/Citrus.fbx) | 场内 60 棵、场外 30 棵、独立果实 |
| 周边植被 | [Landscape.fbx](Orchard/FBX/Landscape.fbx) | 边坡、灌木、草花和遮荫植被 |
| 数据 | [树位](Orchard/Data/Trees.csv) · [果梗坐标](Orchard/Data/Fruit.csv) | 90 个树根节点和 939 个可寻址果实节点 |
| 美术源文件 | [Blender 4.5 LTS](Orchard/Source/Zigui_Entrance.blend) · [贴图](Orchard/Textures/) | 继续精修或重新导出 |
| 离线地形 | [高度数据](Orchard/Data/height513_LE.raw) | 需要单独构建 Terrain 时再使用 |

主地形有 MeshCollider，939 个 `Pick_` 节点有 SphereCollider，果梗处为对象原点。其余成批果实仅用于显示。此包提供美术资产与基础碰撞，采摘脚本、视觉识别、订单调度、全场碰撞和性能优化由项目侧接入。

## 入口美术参考

下图是 Blender 渲染。Unity 版复用网格、简化树干与部分植被，并将程序材质转换为可绑定的基础材质，光影和细节会有差异。

![果园入口](Orchard/Docs/Entry.png)
