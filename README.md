# orchard-digital-twin

**金橙智农** —— 融合AI视觉采摘与智能订单调度的果园数字孪生系统

## 金橙智农 · 前情提要（Unity 嵌入视频版）

本仓库根目录已配置为 Unity 工程（`Unity 6000.3.25f1`，同时兼容 `2022.3.x`，内置离线 `com.coplaydev.unity-mcp` 插件），拉取后可直接用 Unity Hub 打开根目录运行：

* **入口场景**：`Assets/Scenes/PrologueScene.unity`（已配置为 Build Settings 第 0 场景）
* **核心脚本**：
  * 运行时控制器：[OrchardStoryRecapController.cs](Assets/Scripts/StoryRecap/OrchardStoryRecapController.cs)（自动适配 16:9 画面、兼容新旧 Input System、`VideoPlayer` + `RenderTexture` 无缝切换三幕 MP4 与首帧防闪烁、键盘 `←`/`→`/`Space`/`Esc` 快捷键支持）
  * 编辑器菜单：[OrchardPrologueEditorTools.cs](Assets/Scripts/StoryRecap/Editor/OrchardPrologueEditorTools.cs)（顶部菜单 **`金橙智农`** 一键重建场景与资源校验）
* **嵌入视频与 UI 资源**：`Assets/StreamingAssets/StoryRecap/`
  * `StoryShot1.mp4` / `StoryShot2.mp4` / `StoryShot3.mp4`（三幕实拍 H.264 视频及 `.jpg` 首帧封面）
  * `StoryRecapBackdrop.png`（果园柔焦背景 + 暖杏磨砂玻璃卡片 + 果园淡橙水印）与圆角视频遮罩/按钮贴图
* **接入第一关**：在 `PrologueScene` 中选中 `OrchardStoryRecap`，在 Inspector 填写 **`nextSceneName`**（或代码监听 `OnPrologueCompleted` 事件），即可在点击「跳过剧情」或第三幕「开启第一关」后平滑切入第一关。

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
