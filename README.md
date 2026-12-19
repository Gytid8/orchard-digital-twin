# orchard-digital-twin

**金橙智农** —— 融合AI视觉采摘与智能订单调度的果园数字孪生系统

## 金橙智农 · Unity 一体化工程（启动首页 → 前情提要 → 秭归果园 3D 实景）

本仓库根目录已整合为完整 Unity 工程（`Unity 6000.3.25f1`，同时兼容 `2022.3.x`，内置离线 `com.coplaydev.unity-mcp` 插件），队友拉取后可直接用 Unity Hub 打开根目录运行：

* **一键体验链路（Build Settings 已配好）**：
  1. **启动首页**：`Assets/Scenes/PrologueScene.unity` 自动加载 Codex 制作的「金橙智农」启动封面（`StartScreen.png`），悬停发光点击 **「进入体验 →」**（或按 `Enter`/`Space`）平滑淡入前情提要。
  2. **三幕嵌入视频前情提要**：由 [OrchardStoryRecapController.cs](Assets/Scripts/StoryRecap/OrchardStoryRecapController.cs) 驱动，支持三幕 H.264 视频循环播放、圆角遮罩、首帧防闪烁、键盘 `←`/`→`/`Space`/`Esc` 快捷键，点击「跳过剧情 »」或第三幕「开启第一关 »」平滑切换至果园 3D 场景。
  3. **秭归果园 3D 实景**：已无损解包 `Orchard/Unity/ZiguiOrchard.unitypackage` 至 `Assets/ZiguiOrchard/`（完整保留原始 GUID 与 `Entrance.unity`、`ZiguiOrchard.prefab`、70 个材质及 `ZiguiMaterials.cs`）；进入 `Entrance.unity` 时 [ZiguiOrchardRuntimeBridge.cs](Assets/Scripts/Orchard/ZiguiOrchardRuntimeBridge.cs) 自动索引 90 棵橙树与 939 颗可采摘 `Pick_*` 果实，支持左键测试采摘与一键返回首页。
* **URP 材质提示**：若工程运行在 URP 下看到果园材质偏粉，打开 Unity 顶部菜单 **`Tools → Zigui Orchard → Use URP materials`** 即可一键切换；顶部 **`金橙智农`** 菜单也提供一键切场景与全量资源校验。
* **核心数据与多媒体路径**：
  * 首页与前情提要：`Assets/StreamingAssets/StoryRecap/`（`StartScreen.png`、`StoryRecapBackdrop.png`、`StoryShot1~3.mp4/.jpg` 等）
  * 果园坐标数据：`Assets/StreamingAssets/OrchardData/`（`Trees.csv`、`Fruit.csv`）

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
