# 02 · 人工标注

## 接入

将 `Prefabs/AnnotationStage.prefab` 实例交给 06。根节点实现 `IAnnotationStage`，无需 Inspector 字段。宿主提供 Canvas、EventSystem、UI 输入模块、05 的页面和共享类型。最低依赖见 [接口约定](../INTERFACE.md)。运行时不查磁盘，不创建相机或全局 UI。

1. 06 在编辑器读取 `Data/catalog.json` 的 `rounds`，给每轮绑定 `Images/<imageId>.png` 的单张 Sprite，给每个 Fruit 绑定 `Images/Cutouts/<fruitId>.png`。数据按树号及 A、B 视角排序，按同树组成一批。
2. 06 调用 `session.slots = ui.Open(Page.Annotation, "确认本图", "撤销")`。body 提供可伸缩的内容矩形，避免由布局组强制改变子图尺寸。主次按钮分别交给确认和撤销，标题、提示、进度通过 Slots 委托更新。
3. 调用 `stage.Begin(session, round, onMarked)`。照片等比居中，框和编号按点击次序出现。坐标是相对原图左上角的 x、y、w、h。重叠框按各自半轴归一化后选择距中心更近者，重复点击不转移给其它目标。
4. 只有全部标完并确认才回调一次，返回本图按点击顺序排列的完整 ID。06 按目录顺序汇总，调用 `stage.Stop()`、`ui.Close()`，再打开下一轮。Stop 可重复调用。数据损坏时 Begin 禁用按钮、提示并抛出参数异常，宿主可捕获后重新加载。

## 检查和试玩

- 在独立副本的编辑模式下执行 **金橙智农 → 02 标注 → 校验图库与交互**。需要项目根下的 `Orchard/Data/Fruit.csv`。测试不写场景。
- 在仓库根运行 `python "Docs/果园第一关/02_二维标注/制作/catalog.py"`，核对源图、每个框、等级、对象遮罩与所有裁片像素。需要 Python 3、Pillow、NumPy。
- [交接记录](../../../Docs/果园第一关/02_二维标注/交接记录.md)列出独立试玩入口、取景规则、再生成方式和测试证据。仅在要重建时执行 **重建预制体与透明裁片**，该命令会更新本模块的预制体、裁片和图片导入设置。
- [编号预览](../../../Docs/果园第一关/02_二维标注/预览/T01_A_1280.jpg)采用目录顺序点选。正式图片无答案。五种外观均为模拟教学样例，不代表实测果品等级。
