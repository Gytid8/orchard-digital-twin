# 第一关验证记录

在独立 Unity 6000.3.25f1 工程副本、Windows 11、Built-in 渲染管线下验证。

| 检查 | 结果 |
| --- | --- |
| 共享接口、场景和预制体编译 | 通过。场景由 OrchardLevelBuilder 生成，使用实际果园、图库和裁片。 |
| 首页进入序章，跳过剧情 | 首轮 Play Mode 验证进入 OrchardLevel01，完成六步并重玩。 |
| 序章依次播放到第三幕，进入第一关 | 第二轮 Play Mode 验证通过，依次检查 01、02A、02B、03、04、05、06 的确认与状态切换。 |
| 目标树选择 | 自动定位 T01 并传入屏幕坐标执行树的选取方法。回看卡片时点树不会触发镜头移动。 |
| 逐果标注 | 图内每个果心通过 UGUI 射线点击，检查撤销、重新标注和确认两轮。回看期间人工计时保持不变。 |
| 归篮 | 拖到错误篮位后数量不增加，通过点击篮位完成 20 颗。首次正确率为 95%，最终收入 34.80 元。 |
| AI 与工厂 | 回看时识别数量保持不变，继续后自动完成检测和工厂分选，再次发卡后查看结算。 |
| 重玩 | 再次出现选树卡，分类及检测计数归零。 |
| 画面 | [1920×1080](Screens/01.jpg)、[1280×720](Screens/wide.jpg)、[1600×1000](Screens/tall.jpg) 为 Play Mode 摄像机重渲染截图，采集时临时将 Overlay 画布切到 ScreenSpaceCamera，采集后恢复。 |
| Windows 64 位 | Unity BuildPipeline 构建成功，独立程序执行启动检查。全流程验证在编辑器播放模式进行，未在独立程序内人工通关。 |

批处理 Play Mode 日志在启动索引时出现 UnityEditor.Search.SearchDatabase 的 ArgumentOutOfRangeException。该堆栈来自编辑器检索服务，之后两条测试均正常完成并返回 0。分辨率截图校核布局，自动化输入使用编辑器默认游戏窗口。未覆盖移动触屏或真实 AI 推理。

## 复测

在工程副本中把 [TaskCardProbe.cs](Tools/TaskCardProbe.cs) 复制到 `Assets/Editor/`，关闭该副本的 Unity 窗口，再从工程根目录打开 PowerShell。把下面的 Unity 路径换成本机 Unity 6 编辑器。

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.25f1\Editor\Unity.exe'
& $unity -batchmode -projectPath "$PWD" -executeMethod TaskCardProbe.Test -logFile "$PWD\level-test.log"
```

脚本在播放模式结束时自动退出编辑器，不要添加 `-quit`。日志的 `PROBE PASSED` 表示通过，失败位置见 `PROBE FAILED`。加 `-skipStory` 可以单独复测跳过剧情。脚本按 T01 两图共 20 颗的当前数据断言，依赖 01 模块的选树方法名和 UGUI 控件名。截图写在工程根目录 `capture-*.png`。
