金橙智农 | 装车发运 29 秒
Unity 2022.3 Built-in。导入后选择 Tools > Citrus Dispatch > Preview Once 预览，停止播放后恢复原启动场景。独立工程可直接打开 Assets/CitrusDispatch/Demo.unity。使用 Game 视窗的 16:9 比例。
已有工厂可用 DispatchLine.prefab。只需放置一次，使用自己的相机、灯光和建筑。保留厂门和车辆转弯的空间。接入订单按钮时取消 Autoplay，确认发运后调用 DispatchCycle.Restart() 并设置 autoplay = true。播放结束后 Finished 为 true，Loop 应关闭。详细说明见仓库 Factory/Dispatch/README.md。
