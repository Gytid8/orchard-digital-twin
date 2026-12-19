**此目录仅为第一关历史包。两关联动版请使用[完整工程与构建说明](../README.md)。**

# 导入 Unity 资源包

已下载完整工程的同学，直接打开工程即可。以下两个包用于在新的 Unity 6 Built-in 3D 工程中单独导入。若已经有名称或 GUID 相同的文件，请在副本中测试，避免覆盖改动。

1. 使用 Unity 6000.3.25f1，确认已启用 Unity UI（UGUI）。[下载第一关和果园模型](./OrchardLevel01.unitypackage)（81.8 MiB），选择 Assets → Import Package → Custom Package，保留包内的目录与 .meta 关系。等编译完成，打开 `Assets/OrchardGame/06_GameManager/Scenes/OrchardLevel01.unity`，点击 Play 可以直接体验第一关。
2. 需要首页和剧情时，再[下载序章与视频](./OrchardPrologue.unitypackage)（42.8 MiB）并导入。打开 File → Build Profiles → Scene List，将 `Assets/Scenes/PrologueScene.unity` 和 `Assets/OrchardGame/06_GameManager/Scenes/OrchardLevel01.unity` 依次加入并启用。保存后打开序章，点击 Play。
3. 若只下载了两个资源包，部分编辑器校验菜单还会读取仓库根目录下的 [Orchard/Data](../Orchard/Data)。正常运行使用场景内的序列化引用，校验和重新生产素材请使用完整仓库。
4. [查看游戏操作、计分与接入文档](../Docs/Level01/README.md)。

## SHA-256

```text
B3E0D32FB7AA6037664AF5DA8C4AB17A02B51C0A19C69DED6CE832C54FA3C388  OrchardLevel01.unitypackage
0EB3A3189E63F4598B75F75AB4B03D0C079306C45CD086A1BB987168D472C999  OrchardPrologue.unitypackage
```

包已检查关卡入口、资源清单和源文件内容。全流程验证使用完整工程。
