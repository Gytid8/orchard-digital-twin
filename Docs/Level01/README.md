# 金橙智农 · 第一关

[Windows 64 位试玩包](https://github.com/Gytid8/orchard-digital-twin/archive/refs/heads/unity6/level01-win64.zip)　·　[完整 Unity 6 工程](https://github.com/Gytid8/orchard-digital-twin/archive/refs/heads/unity6/level01-citrus-tasks.zip)　·　[程序入口](../../Assets/OrchardGame/06_GameManager/Runtime/OrchardLevel.cs)

![Unity 内的橙枝任务卡](Screens/01.jpg)

## 第一次运行

- **只想试玩**　下载 Windows 版并完整解压，保留所有文件的相对位置。双击 `Orchard.exe`。Unity 编辑器无需安装。
- **要看源码或继续开发**　下载工程 ZIP 并解压。用 Unity Hub 的「添加本地项目」选择同时包含 `Assets`、`Packages`、`ProjectSettings` 的根目录。使用 **Unity 6000.3.25f1**，首次打开需要等待包解析和资源导入。打开 [PrologueScene](../../Assets/Scenes/PrologueScene.unity)，点击 Play。
- **只调试第一关**　直接双击 [OrchardLevel01](../../Assets/OrchardGame/06_GameManager/Scenes/OrchardLevel01.unity)，点击 Play。也可以从「金橙智农 → 第一关 → 打开任务卡关卡」进入。`Entrance.unity` 是旧的果园采摘测试场景。
- **团队协作**　交付分支是 `unity6/level01-citrus-tasks`，基于仓库 Unity 6 版本 `1e34004`。请单独克隆到新目录。主线包含其他 Unity 版本的设置，避免把这份工程直接覆盖进同学正在编辑的目录。

```bash
git clone --depth 1 --single-branch --branch unity6/level01-citrus-tasks https://github.com/Gytid8/orchard-digital-twin.git Orchard-Level01
```

## 怎么玩

首页点「进入体验」。按左右方向键查看三幕，也可以点「跳过剧情」。第三幕的「开启第一关」和跳过按钮都进入同一场景。

任务卡弹出时，点击绿色按钮才开始该步。左上角的小卡可以回看当前进度。回看会暂停人工计时、扫描及过场。点「继续任务」、右上角 ×、卡片外或按 Esc 返回。选树后镜头移动期间暂时锁定回看。

| 步骤 | 任务和操作 | Unity 画面 |
| --- | --- | --- |
| 01 选树 | 点「开始游戏」，点击入口右侧 T01 框内的橙树。相机自动拉近。 | [定位](Screens/orchard.jpg) |
| 02 标注 | 第一次点「开始标注」，第二次点「继续标注」。两张照片各 10 颗，每颗点一次。支持撤销，每张标齐后点「确认本图」。 | [首图卡](Screens/02-T01_A.jpg) · [次图卡](Screens/02-T01_B.jpg) · [标注](Screens/marked.jpg) |
| 03 分类 | 点「开始分类」。拖动果子到果篮，或直接点击篮子。按提示纠正后进入下一颗，20 颗归篮后确认。 | [发卡](Screens/03.jpg) · [分类](Screens/sort.jpg) |
| 04 AI 检测模拟 | 点「开始检测」，按两张原图的标注答案模拟扫描，显示类别和数量。 | [发卡](Screens/04.jpg) · [回放](Screens/detect.jpg) |
| 05 工厂分选 | 点「观看分选」，自动演示接收、剔除、加工和装箱。 | [发卡](Screens/05.jpg) · [分选](Screens/factory.jpg) |
| 06 收入结算 | 点「查看结算」，比较人工、模拟检测的用时、首次正确率和收入。点「再来一局」复位。 | [发卡](Screens/06.jpg) · [结算](Screens/result.jpg) |

共六步，第二步含两次任务卡，因此当前一局首次发卡 7 次。

## 数据和演示范围

本版只开放 T01。两次标注共 20 个不同果实 ID。五类为教学分级，AI 使用答案回放，工厂用项目分选中心画面叠加动画。没有真实模型推理或工业控制。

| 分级 | 判断线索 | 演示单价（元／颗） |
| --- | --- | ---: |
| 特级果 | 饱满圆整，表皮均匀 | 3.50 |
| 一级果 | 小范围浅擦痕 | 2.60 |
| 二级果 | 数处小斑点 | 1.80 |
| 加工果 | 明显擦伤、疤痕 | 0.80 |
| 不合格果 | 有腐坏迹象 | 0 |

人工计时从首图开始标注到分类确认，发卡及回看时间除外。AI 用时记录扫描动画时长，排除卡片暂停和图片间停留。首次分类正确率按第一次有效投篮计算。收入按最终归篮结果计算，出错重试不重复计费。示例批次每级各 4 颗，总收入 34.80 元。人工全部修正后和模拟收入相同。截图使用自动化输入，其中的人工耗时不代表实际操作速度。

## 交接给开发者

| 位置 | 改什么 |
| --- | --- |
| [OrchardLevel.cs](../../Assets/OrchardGame/06_GameManager/Runtime/OrchardLevel.cs) | `Enter` 按步骤发卡，`Issue` 的前 3 个参数是标题、说明、按钮。后面两个回调分别启动本步、提供回看文案。切换时销毁旧页并结束协程。 |
| [OrchardUI.cs](../../Assets/OrchardGame/05_UI/Runtime/OrchardUI.cs) · [预制体](../../Assets/OrchardGame/05_UI/Prefabs/OrchardUI.prefab) | UGUI 卡片、输入遮罩、按钮、页面插槽。橙枝底图无文字，标题和数字可修改。场景内的 Canvas 使用 Expand，设计尺寸 1920×1080。 |
| [OrchardContracts.cs](../../Assets/OrchardGame/00_Shared/Runtime/OrchardContracts.cs) | 公共类型与接口。选树使用 01 的 TreeStage，标注使用 02 的 AnnotationStage。 |
| [图库](../../Assets/OrchardGame/02_Annotation/Data/catalog.json) · [装配工具](../../Assets/OrchardGame/06_GameManager/Editor/OrchardLevelBuilder.cs) | `Data()` 选择同树两张照片并验证果实 ID 和标注框。更换图库后，选择「金橙智农 → 第一关 → 重新生成任务卡关卡」。这会重建场景和 UI 预制体，先保存自定义修改。正常试玩无需重建。 |
| [BatchSorter.cs](../../Assets/OrchardGame/06_GameManager/Runtime/BatchSorter.cs) | 目前使用内置五篮交互。独立 03、04 模块尚未接入。后续可在分类和 AI 的接受回调内分别替换分篮与回放逻辑。 |
| [导出工具](../../Assets/OrchardGame/06_GameManager/Editor/OrchardDelivery.cs) | 菜单「金橙智农 → 第一关」可导出资源包或构建 Windows x64。产物写到项目根目录 `Builds/`。 |

单价在场景 `OrchardLevel` 的 `Price Fen` 调整，单位为分。当前选择了内置中文字体子集。新增文案若有缺字，更新 05_UI/Fonts 字体并核对 [OFL 许可](../../Assets/OrchardGame/05_UI/Fonts/OFL.txt)。橙枝原稿在 [CitrusBranch.svg](CitrusBranch.svg)。

## 测试与排查

- 工程里的 [EditorBuildSettings](../../ProjectSettings/EditorBuildSettings.asset) 已包含序章和第一关。若同学在另一个工程中单独导入资源，请把 `PrologueScene` 放在构建场景第一项，把 `OrchardLevel01` 放在第二项，并确保序章控制器的 `Next Scene Name` 为 `OrchardLevel01`。
- 关卡按 Built-in 渲染管线制作。保持 3D 场景中原有的 `LevelOrchard` 根节点名，以免同时启动旧的采摘调试 UI。确保场景中只有一个启用的 EventSystem。
- [验证记录和复测方法](TESTING.md) 包含脚本、用例和运行范围。
