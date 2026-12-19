# 第一关 · 共享接口 v1

这是六个窗口的接入约定，尚需 **06** 在 `00_Shared/Runtime/OrchardContracts.cs` 落地。只由 06 写共享代码。其他窗口先查该文件，未生成时可复制下列完整代码到个人测试副本。公共签名变更先交总负责人协调。下文所有文件位置均相对 `Assets/OrchardGame/`。

## 1. 代码边界

```csharp
using System;
using UnityEngine;
using UnityEngine.UI;

namespace JinChengZhiNong.Orchard.Shared
{
    public enum Grade { Premium = 0, First = 1, Second = 2, Processing = 3, Reject = 4 }
    public enum Page { Orchard, Annotation, Classification, AI, Factory, Settlement }

    [Serializable] public class Fruit
    {
        public string fruitId, treeId, imageId;
        public float x, y, w, h;
        public Grade grade;
        public int variant;
        public Sprite cutout;
    }
    [Serializable] public class Round
    {
        public string treeId, imageId;
        public Sprite photo;
        public Fruit[] fruits;
    }
    [Serializable] public class Choice
    {
        public string fruitId;
        public Grade firstGrade, finalGrade;
        public int attempts;
    }
    [Serializable] public class Result
    {
        public int[] counts;
        public int correct, total;
        public float seconds;
        public long revenueFen;
        public bool simulated;
    }
    [Serializable] public class Batch
    {
        public string batchId, treeId;
        public Round[] rounds;
        public Choice[] manual, ai;
        public Result manualResult, aiResult;
    }
    public class Slots
    {
        public RectTransform body, side, overlay;
        public Button primary, secondary;
        public Action<string> setTitle, setHint;
        public Action<int, int> setProgress;
    }
    public interface IOrchardUI
    {
        Slots Open(Page page, string primaryText, string secondaryText);
        void Close();
    }
    public class Session
    {
        public Transform orchardRoot;
        public Camera camera;
        public Slots slots;
    }
    public interface IStage { void Stop(); }
    public interface ITreeStage : IStage
    {
        void Begin(Session session, string[] allowedTreeIds, Action<string> onFocused);
    }
    public interface IAnnotationStage : IStage
    {
        void Begin(Session session, Round round, Action<string[]> onMarked);
    }
    public interface IClassificationStage : IStage
    {
        void Begin(Session session, Fruit[] fruits, Action<Choice[]> onSorted);
    }
    public interface IDetectionStage : IStage
    {
        void Begin(Session session, Round[] rounds, Action<Choice[]> onDetected);
    }
}
```

## 2. 数据和交付位置

| 所有者 | 稳定入口 | 约定 |
|---|---|---|
| 01 | `01_OrchardInteraction/Prefabs/TreeStage.prefab` | 根节点实现 ITreeStage |
| 02 | `02_Annotation/Prefabs/AnnotationStage.prefab` | 根节点实现 IAnnotationStage，另交付下方图库 |
| 03 | `03_Classification/Prefabs/ClassificationStage.prefab` | 根节点实现 IClassificationStage，提供果实和篮子 Sprite |
| 04 | `04_AIDetection/Prefabs/DetectionStage.prefab` | 根节点实现 IDetectionStage |
| 05 | `05_UI/Prefabs/OrchardUI.prefab` | 根节点实现 IOrchardUI，挂在 06 的 Canvas 下 |
| 06 | `06_GameManager/Scenes/OrchardLevel01.unity` | 第一关场景，装配并持有上述五个实例，负责工厂和结算 |

各模块命名空间前缀 `JinChengZhiNong.Orchard`，后缀按编号依次为 Interaction、Annotation、Classification、Detection、UI、Flow。06 用序列化的 GameObject 或 MonoBehaviour 引用取得接口并校验，不直接序列化接口。运行时避免 AssetDatabase、磁盘绝对路径、按对象显示名猜测任务归属。编辑器装配可按固定路径读取资源。

### 图库

02 交付 `02_Annotation/Data/catalog.json` 和 `02_Annotation/Images/<imageId>.png`，图片导入为单张 Sprite。03 交付 `03_Classification/Art/Fruit/G<grade>_V<variant>.png` 与 `03_Classification/Art/Baskets/B<grade>.png`。grade 取整数 0 到 4，variant 从 0 开始，先做 0，再扩展 1、2。同一 grade 的外观由 03 定义，02 负责将相符特征呈现在图中。分类可放大；不允许玩家只能靠猜。

06 在编辑器把以下 JSON 读为可序列化的目录包装类（字段 rounds），用 imageId 加载 photo，优先用 02 的可选 `02_Annotation/Images/Cutouts/<fruitId>.png`，否则按 grade、variant 取 03 的 Sprite 填入 cutout，保存运行时可用的序列化资源。JSON 不写 Sprite 引用。03 的篮子由自身预制体持有。下例 ID 来自 CSV，框和等级仅为接口样例，不能充当正式标注。

```json
{
  "rounds": [
    {
      "treeId": "T01",
      "imageId": "T01_A",
      "fruits": [
        { "fruitId": "Pick_T01_Orange_01", "treeId": "T01", "imageId": "T01_A", "x": 0.18, "y": 0.25, "w": 0.09, "h": 0.14, "grade": 0, "variant": 0 },
        { "fruitId": "Pick_T01_Orange_02", "treeId": "T01", "imageId": "T01_A", "x": 0.63, "y": 0.52, "w": 0.08, "h": 0.12, "grade": 3, "variant": 0 }
      ]
    }
  ]
}
```

- fruitId 精确等于 `Orchard/Data/Fruit.csv` 的 object，大小写不变。以 tree 字段校验 treeId。imageId 全库唯一。同一批次同树，按 rounds 顺序和每个 fruits 数组顺序展开，fruitId 批内唯一。不同视角重复拍到同一果实，只在一轮纳入任务，其他图裁去或遮挡该果。每张图中可见可点目标与标注匹配。
- x、y 为框左上角，w、h 为宽高，全部相对于原图归一化。范围在 [0,1]，宽高为正且框不越界。显示按等比适配后的实际图像矩形定位，排除留白。若 Unity 矩形左下角为 (L,B)，宽高 W、H，框中心为 `(L+(x+w/2)*W, B+(1-y-h/2)*H)`，尺寸为 `(w*W,h*H)`。点击反向转换使用相同矩形。02 和 04 用同一公式。

## 3. 调用顺序和所有权

1. 06 用图库中有有效轮次的树号初始化 01。调用 UI.Open，设置 Session.slots，再 Begin。01 镜头到位后触发一次 onFocused(treeId)，06 保存树号和相机状态，锁住本局图集。01 停止后保留已到达视角，重开时由 06 恢复入口。
2. 06 逐张启动 02。02 在每张图全部标完且确认后回传本图去重后的 ID 数组。06 校验完整性，按图库顺序汇总。最后一张后启动 03 一次。03 只在全部归篮后回传逐果 Choice。首次有效投放留在 firstGrade，改对时 finalGrade 更新，attempts 是有效投篮次数。
3. 06 打开 AI 等待页，绑定「开始 AI 检测」。仅按钮首次点击后进入 04。04 获得相同 rounds，独占相机直到结束；回放完成返回逐果 Choice，模拟时 firstGrade 与 finalGrade 都取演示预测，attempts 为 1。06 以 fruitId 对齐结果，拒绝未知、漏报、重复 ID 或越界类别。禁止用人工选择覆盖答案。
4. 06 将 Batch 交给自动工厂过场，再展示结算。counts 长度固定为 5，按 finalGrade 统计。correct 基于 firstGrade 对比 grade，total 为本批果数。收入以分为单位，计时以秒为单位。AI 回放标 simulated=true。存档或跨场景传递只导出纯数据，去掉 Sprite 等 Unity 引用。
5. 每一阶段只调用一次完成回调。06 切换时先让旧阶段 Stop，再 UI.Close，然后新开页面。Stop 可重复，清理监听和动画，不触发完成回调。06 用批次/阶段序号丢弃迟到回调。UI 仅提供空槽和按钮，Open 的空字符串表示隐藏相应按钮；重复 Open 先清理旧页。body 是主内容区，side 是辅助区，overlay 覆盖全页且默认不阻拦输入。setProgress 参数为已完成数和总数。01、02、03、04 各自管理激活期间的输入；AI 等待、工厂、结算由 06 绑定。

| 页面 | 主按钮 / 次按钮 | 绑定者 |
|---|---|---|
| Orchard | 均隐藏，直接点树 | 01 |
| Annotation | 确认本图 / 撤销 | 02 |
| Classification | 确认分类 / 隐藏 | 03 |
| AI 等待 | 开始 AI 检测 / 隐藏 | 06 |
| AI 回放 | 均隐藏 | 04 |
| Factory | 均隐藏，自动结束 | 06 |
| Settlement | 再来一局 / 隐藏，后续可接下一关 | 06 |

**最小联调案例**　用上面两果样例，第一颗首次投对，第二颗先投 1 再改 3。人工 correct=1、total=2、counts=[1,0,0,1,0]，第二颗 attempts=2。AI 按答案演示得到 correct=2、total=2。工厂仅处理一批，重玩清零，不重复触发。
