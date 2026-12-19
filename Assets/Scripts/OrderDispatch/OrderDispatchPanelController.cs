using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace JinChengZhiNong.Dispatch
{
    /// <summary>
    /// 第二关主控制器：分拣分配 × 配送路径联合调度台。
    ///
    /// - 风格对齐：融合团队“配送调度台”青绿卡片 + 地图路线风格 与 仓库“金橙智农”秭归暖橙主调。
    /// - 零侵入设计：纯代码构建高清 1920x1080 响应式 uGUI Canvas，挂到任意场景即可一键运行，无 Prefab 冲突。
    /// - 第一关对接：启动时自动从 OrchardLevelHandoff 读取第一关结果；亦可随时调用 ApplyIncomingInventory() 动态注入。
    /// </summary>
    public sealed partial class OrderDispatchPanelController : MonoBehaviour
    {
        [Header("启动与演示设置")]
        [Tooltip("使用六步统筹界面，取消勾选可回到原三栏调度台")]
        public bool useCitrusPages = true;
        public bool followDispatchCamera = true;
        [Tooltip("进入第二关时是否先弹出前置任务卡")]
        public bool showTaskCardOnStart = true;

        [Tooltip("若未从第一关传入库存，是否使用默认演示库存（A=100, B=150, C=80, D=20）")]
        public bool allowDefaultFallbackInventory = true;

        [Tooltip("Canvas 渲染层级")]
        public int canvasSortingOrder = 60;

        [Tooltip("点击智能统筹时的运算动画时长（秒），设为 0 可立即出结果")]
        public float optimizeAnimationDuration = 1.65f;

        [Tooltip("3D 发运演出默认倍速（完整发运原长 29 秒，1.5x 约 19 秒）")]
        public float defaultDispatchPlaybackSpeed = 1.5f;

        [Header("音效占位回调（可直接在 Inspector 绑定 AudioSource.PlayOneShot）")]
        public UnityEvent onButtonClickSfx;
        public UnityEvent onOptimizeSuccessSfx;
        public UnityEvent onAlertSfx;

        // 核心运行时数据
        private Level1BatchResult activeInventory;
        private DispatchScenarioConfig scenario;
        private DispatchPlan manualPlan;
        private DispatchPlan optimalPlan;
        private PlanEvaluation manualEval;
        private PlanEvaluation optimalEval;
        private ComparisonSummary latestComparison;

        private bool isViewingAlgorithm;
        private bool hasSubmittedComparison;
        private bool suppressSliderEvents;
        private bool isOptimizing;
        private Coroutine optimizeCoroutine;
        private readonly CitrusDispatchBridge dispatchBridge = new CitrusDispatchBridge();
        private bool isPlaying3DDispatch;
        private bool dispatchFastForward;
        private float displayedNetProfit;
        private float targetNetProfit;
        private int mockLevel1PresetIndex;

        // 字体与根画布
        private Font regularFont;
        private Font boldFont;
        private Canvas rootCanvas;

        // 顶栏引用
        private UnityEngine.UI.Text headerVeh1Text;
        private UnityEngine.UI.Text headerVeh2Text;

        // 左栏：库存与车辆装载
        private UnityEngine.UI.Text sourceBannerText;
        private UnityEngine.UI.Image sourceBannerBg;
        private UnityEngine.UI.Text aiRecheckNoteText;
        private readonly UnityEngine.UI.Text[] gradeValueTexts = new UnityEngine.UI.Text[4];
        private readonly UnityEngine.UI.Image[] gradeBarFills = new UnityEngine.UI.Image[4];
        private readonly UnityEngine.UI.Text[] gradeStatusBadges = new UnityEngine.UI.Text[4];
        private UnityEngine.UI.Text veh1LoadText;
        private UnityEngine.UI.Image veh1LoadFill;
        private UnityEngine.UI.Text veh2LoadText;
        private UnityEngine.UI.Image veh2LoadFill;

        // 中栏：4张订单卡片控件
        private UnityEngine.UI.Text middleTitleText;
        private UnityEngine.UI.Text middleSummaryText;
        private UnityEngine.UI.Text middleModeHintText;
        private readonly List<OrderCardWidgets> orderCardWidgets = new List<OrderCardWidgets>();

        // 右栏：地图 + 时刻表 + 实时收益
        private OrchardDeliveryMapGraphic mapGraphic;
        private RectTransform mapOverlayRoot;
        private readonly List<MapPinWidgets> mapPinWidgets = new List<MapPinWidgets>();
        private UnityEngine.UI.Button toggleHumanBtn;
        private UnityEngine.UI.Image toggleHumanBg;
        private UnityEngine.UI.Text toggleHumanLabel;
        private UnityEngine.UI.Button toggleAlgoBtn;
        private UnityEngine.UI.Image toggleAlgoBg;
        private UnityEngine.UI.Text toggleAlgoLabel;
        private UnityEngine.UI.Text routeLine1Text;
        private UnityEngine.UI.Text routeLine2Text;
        private UnityEngine.UI.Text heroNetProfitText;
        private UnityEngine.UI.Text heroProfitSubtitleText;
        private UnityEngine.UI.Text heroFulfillmentText;
        private UnityEngine.UI.Image heroFulfillmentFill;
        private UnityEngine.UI.Text metricGrossMarginText;
        private UnityEngine.UI.Text metricTransportCostText;
        private UnityEngine.UI.Text metricWasteText;
        private GameObject warningBannerObj;
        private UnityEngine.UI.Text warningBannerText;
        private UnityEngine.UI.Button secondaryActionBtn;
        private UnityEngine.UI.Text secondaryActionLabel;

        // 三个模态弹窗
        private GameObject taskCardModal;
        private UnityEngine.UI.Text taskCardInventorySummaryText;
        private GameObject feeRulesModal;
        private GameObject compareModal;
        private UnityEngine.UI.Text compareHeroDeltaText;
        private UnityEngine.UI.Text compareHeroSubText;
        private UnityEngine.UI.Text compareTableLeftText;
        private UnityEngine.UI.Text compareTableRightText;
        private UnityEngine.UI.Text compareInsightsText;
        private RectTransform compareHumanTrackRoot;
        private UnityEngine.UI.Text compareHumanTrackSummaryText;
        private RectTransform compareAlgoTrackRoot;
        private UnityEngine.UI.Text compareAlgoTrackSummaryText;

        // 智能运算进度动画弹窗
        private GameObject computeModal;
        private UnityEngine.UI.Image computeProgressFill;
        private UnityEngine.UI.Text computePercentText;
        private UnityEngine.UI.Text computeStageTitleText;
        private readonly UnityEngine.UI.Text[] computeStepTexts = new UnityEngine.UI.Text[3];
        private UnityEngine.UI.Text computeLiveProfitText;
        private readonly RectTransform[] computePulseDots = new RectTransform[3];

        // 3D 实景发运演出 HUD 与主面板根节点
        private GameObject dashboardRootObj;
        private GameObject dispatchHudObj;
        private UnityEngine.UI.Text dispatchHudSummaryText;
        private UnityEngine.UI.Text dispatchHudPhaseText;
        private UnityEngine.UI.Image dispatchHudProgressFill;
        private UnityEngine.UI.Text dispatchHudTimeText;
        private UnityEngine.UI.Text dispatchSpeedBtnLabel;

        // 顶部临时通知条（如突发碰伤或模拟第一关入库提示）
        private GameObject toastObj;
        private UnityEngine.UI.Text toastText;
        private float toastTimer;

        private sealed class GradeRowWidgets
        {
            public FruitGrade grade;
            public UnityEngine.UI.Slider slider;
            public UnityEngine.UI.Image sliderFill;
            public UnityEngine.UI.Text countText;
            public UnityEngine.UI.Button minusBtn;
            public UnityEngine.UI.Button plusBtn;
            public UnityEngine.UI.Button maxBtn;
            public GameObject downgradeTagObj;
        }

        private sealed class OrderCardWidgets
        {
            public int orderIndex;
            public UnityEngine.UI.Image cardBorder;
            public UnityEngine.UI.Text allocatedBadgeText;
            public UnityEngine.UI.Image allocatedBadgeBg;
            public UnityEngine.UI.Button vehicleBtn;
            public UnityEngine.UI.Image vehicleBtnBg;
            public UnityEngine.UI.Text vehicleBtnText;
            public UnityEngine.UI.Button stopOrderBtn;
            public UnityEngine.UI.Text stopOrderBtnText;
            public readonly List<GradeRowWidgets> gradeRows = new List<GradeRowWidgets>();
        }

        private sealed class MapPinWidgets
        {
            public int orderIndex;
            public RectTransform container;
            public UnityEngine.UI.Image pillBg;
            public UnityEngine.UI.Text pillText;
        }

        public Level1BatchResult CurrentInventory => activeInventory;
        public DispatchScenarioConfig CurrentScenario => scenario;
        public PlanEvaluation CurrentEvaluation => isViewingAlgorithm ? optimalEval : manualEval;

        private void Awake()
        {
            InitFonts();
            EnsureEventSystem();
            OrchardLevelHandoff.OnBatchSubmitted += HandleExternalLevel1Batch;

            var initialBatch = OrchardLevelHandoff.GetActiveBatchOrDefault();
            if (!initialBatch.isFromLevel1 && !allowDefaultFallbackInventory)
            {
                initialBatch = new Level1BatchResult { countA = 0, countB = 0, countC = 0, countD = 0 };
            }

            InitializeScenarioData(initialBatch);
            dispatchBridge.TryBindSceneDispatch(defaultDispatchPlaybackSpeed);
            if (useCitrusPages) { OpenDispatchBook(showTaskCardOnStart); return; }
            BuildDashboardUi();
            RefreshAllUi(immediateProfitText: true);

            ShowTaskCard(showTaskCardOnStart);
            ShowFeeRules(false);
            ShowCompareModal(false);
            if (computeModal) computeModal.SetActive(false);
            if (dispatchHudObj) dispatchHudObj.SetActive(false);
        }

        private void OnDestroy()
        {
            if (optimizeCoroutine != null)
            {
                StopCoroutine(optimizeCoroutine);
                optimizeCoroutine = null;
            }
            isOptimizing = false;
            filmCamera?.Restore();
            book?.Dispose();
            if (backdrop) Destroy(backdrop);
            OrchardLevelHandoff.OnBatchSubmitted -= HandleExternalLevel1Batch;
        }

        private void Update()
        {
            if (useCitrusPages) { TickFilm(); return; }
            if (isPlaying3DDispatch)
            {
                float elapsed = dispatchBridge.ElapsedSeconds;
                float total = dispatchBridge.TotalSeconds;
                if (dispatchHudProgressFill)
                    dispatchHudProgressFill.rectTransform.anchorMax = new Vector2(dispatchBridge.NormalizedProgress, 1f);
                if (dispatchHudTimeText)
                    dispatchHudTimeText.text = $"00:{Mathf.FloorToInt(elapsed):00} / 00:{Mathf.RoundToInt(total):00}";
                if (dispatchHudPhaseText)
                    dispatchHudPhaseText.text = dispatchBridge.GetCurrentPhaseLabel();

                if (dispatchBridge.IsFinished)
                {
                    Exit3DDispatchShow(completed: true);
                }
            }

            // 净收益数字平滑滚动反馈
            if (heroNetProfitText != null && Mathf.Abs(displayedNetProfit - targetNetProfit) > 0.05f)
            {
                displayedNetProfit = Mathf.Lerp(displayedNetProfit, targetNetProfit, Time.unscaledDeltaTime * 9f);
                if (Mathf.Abs(displayedNetProfit - targetNetProfit) <= 0.1f)
                    displayedNetProfit = targetNetProfit;
                heroNetProfitText.text = FormatCurrency(displayedNetProfit);
            }

            if (toastObj != null && toastObj.activeSelf)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastTimer <= 0f)
                    toastObj.SetActive(false);
            }
        }

        private void HandleExternalLevel1Batch(Level1BatchResult incoming)
        {
            ApplyIncomingInventory(incoming, showTaskCard: true);
        }

        /// <summary>
        /// 【公开接口】外部（如第一关或过场动画）随时注入新的库存批次并刷新整张第二关面板
        /// </summary>
        public void ApplyIncomingInventory(Level1BatchResult batch, bool showTaskCard = false)
        {
            if (batch == null) return;
            InitializeScenarioData(batch.Clone());
            if (useCitrusPages) { OpenDispatchBook(showTaskCard); return; }
            RebuildDynamicCardsAndPins();
            RefreshAllUi(immediateProfitText: true);
            if (showTaskCard) ShowTaskCard(true);
            ShowToast($"已接入新批次库存：A={activeInventory.countA}  B={activeInventory.countB}  C={activeInventory.countC}  D={activeInventory.countD}");
        }

        private void InitializeScenarioData(Level1BatchResult batch)
        {
            activeInventory = batch.Clone();
            scenario = DispatchScenarioConfig.CreateDefault(activeInventory);
            manualPlan = OrchardJointOptimizer.CreateEmptyPlan(scenario);
            optimalPlan = OrchardJointOptimizer.SolveJointOptimal(scenario, activeInventory);
            manualEval = OrchardJointOptimizer.EvaluatePlan(scenario, activeInventory, manualPlan);
            optimalEval = OrchardJointOptimizer.EvaluatePlan(scenario, activeInventory, optimalPlan);
            latestComparison = null;
            isViewingAlgorithm = false;
            hasSubmittedComparison = false;
        }

        private void InitFonts()
        {
            regularFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "PingFang SC", "SimHei", "Arial" }, 32);
            boldFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei Bold", "Microsoft YaHei", "SimHei", "Arial" }, 32);
            if (!boldFont) boldFont = regularFont;
        }

        private void EnsureEventSystem()
        {
            var existing = FindFirstObjectByType<EventSystem>();
            if (existing != null)
            {
#if ENABLE_INPUT_SYSTEM
                if (existing.GetComponent<InputSystemUIInputModule>() == null)
                {
                    var legacy = existing.GetComponent<StandaloneInputModule>();
                    if (legacy) Destroy(legacy);
                    existing.gameObject.AddComponent<InputSystemUIInputModule>();
                }
#endif
                return;
            }

            var esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esObj.AddComponent<InputSystemUIInputModule>();
#else
            esObj.AddComponent<StandaloneInputModule>();
#endif
        }

        // =========================================================================
        // UI 搭建（1920x1080 响应式三栏调度台 + 模态弹窗）
        // =========================================================================

        private void BuildDashboardUi()
        {
            var canvasObj = new GameObject("OrderDispatchCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObj.transform.SetParent(transform, false);

            rootCanvas = canvasObj.GetComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = canvasSortingOrder;

            var scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var rootRt = canvasObj.GetComponent<RectTransform>();

            // 主调度台容器（播放 3D 实景发运时整体隐藏，露出底层工厂与货车镜头）
            var dashRt = new GameObject("DashboardRoot", typeof(RectTransform)).GetComponent<RectTransform>();
            dashRt.SetParent(rootRt, false);
            StretchFull(dashRt);
            dashboardRootObj = dashRt.gameObject;

            // 页面底板
            var bg = CreatePanel(dashRt, "PageBackground", OrchardDispatchPalette.PageBg, 0, null);
            StretchFull(bg);

            // 顶部极细装饰绿条（呼应团队截图顶部线条感）
            var topLine = CreatePanel(dashRt, "TopAccentLine", OrchardDispatchPalette.GreenPrimary, 0, null);
            topLine.anchorMin = new Vector2(0f, 1f);
            topLine.anchorMax = new Vector2(1f, 1f);
            topLine.pivot = new Vector2(0.5f, 1f);
            topLine.anchoredPosition = Vector2.zero;
            topLine.sizeDelta = new Vector2(0f, 4f);

            BuildTopHeader(dashRt);

            // 三栏主体区域（左库存 368px，中订单 748px，右地图+收益 720px，间距 16px，外边距 26px）
            var body = new GameObject("MainBody", typeof(RectTransform)).GetComponent<RectTransform>();
            body.SetParent(dashRt, false);
            body.anchorMin = new Vector2(0f, 0f);
            body.anchorMax = new Vector2(1f, 1f);
            body.offsetMin = new Vector2(26f, 22f);
            body.offsetMax = new Vector2(-26f, -96f);

            // 左栏：库存与车辆装载
            var leftCol = CreateCard(body, "LeftInventoryCard");
            leftCol.anchorMin = new Vector2(0f, 0f);
            leftCol.anchorMax = new Vector2(0.197f, 1f);
            leftCol.offsetMin = Vector2.zero;
            leftCol.offsetMax = new Vector2(-8f, 0f);
            BuildLeftInventoryColumn(leftCol);

            // 中栏：分拣分配与派单
            var midCol = CreateCard(body, "MiddleOrdersCard");
            midCol.anchorMin = new Vector2(0.197f, 0f);
            midCol.anchorMax = new Vector2(0.602f, 1f);
            midCol.offsetMin = new Vector2(8f, 0f);
            midCol.offsetMax = new Vector2(-8f, 0f);
            BuildMiddleOrdersColumn(midCol);

            // 右栏：上地图 + 下实时收益表
            var rightCol = new GameObject("RightColumn", typeof(RectTransform)).GetComponent<RectTransform>();
            rightCol.SetParent(body, false);
            rightCol.anchorMin = new Vector2(0.602f, 0f);
            rightCol.anchorMax = new Vector2(1f, 1f);
            rightCol.offsetMin = new Vector2(8f, 0f);
            rightCol.offsetMax = Vector2.zero;
            BuildRightMapAndProfitColumn(rightCol);

            // 弹窗、3D 实景发运覆盖 HUD 与提示条
            BuildDispatchCinematicsHud(rootRt);
            BuildTaskCardModal(rootRt);
            BuildFeeRulesModal(rootRt);
            BuildCompareModal(rootRt);
            BuildComputeProgressModal(rootRt);
            BuildToastBanner(rootRt);
        }

        private void BuildTopHeader(RectTransform root)
        {
            var header = new GameObject("TopHeader", typeof(RectTransform)).GetComponent<RectTransform>();
            header.SetParent(root, false);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -10f);
            header.sizeDelta = new Vector2(-52f, 78f);

            // 左侧眉毛 + 主标题（对齐团队截图“第二关 / 任务卡 02”排版）
            CreateLabel(header, "Eyebrow", "第二关  /  任务卡 02  ·  金橙智农",
                new Vector2(0f, 1f), new Vector2(0.45f, 1f), new Vector2(0f, -24f), new Vector2(0f, -2f),
                boldFont, 15, OrchardDispatchPalette.GreenPrimary, TextAnchor.MiddleLeft);

            CreateLabel(header, "MainTitle", "分拣与配送联合调度台",
                new Vector2(0f, 0f), new Vector2(0.45f, 0.72f), Vector2.zero, Vector2.zero,
                boldFont, 32, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);

            // 右侧车辆信息条 + 快捷按钮
            var rightRow = new GameObject("HeaderRight", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            rightRow.SetParent(header, false);
            rightRow.anchorMin = new Vector2(0.42f, 0f);
            rightRow.anchorMax = new Vector2(1f, 1f);
            rightRow.offsetMin = Vector2.zero;
            rightRow.offsetMax = Vector2.zero;

            var hlg = rightRow.GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.spacing = 12f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            float chipWidth = dispatchBridge.HasDispatchScene ? 186f : 215f;
            headerVeh1Text = CreateHeaderChip(rightRow, "Veh1Chip", "一号车", OrchardDispatchPalette.GreenSoftBg, OrchardDispatchPalette.GreenPrimary, chipWidth);
            headerVeh2Text = CreateHeaderChip(rightRow, "Veh2Chip", "二号车", OrchardDispatchPalette.OrangeSoftBg, OrchardDispatchPalette.OrangePrimary, chipWidth);

            CreateActionButton(rightRow, "TaskCardBtn", "任务卡", 90f, 38f,
                OrchardDispatchPalette.CardBg, OrchardDispatchPalette.InkPrimary, OrchardDispatchPalette.CardBorder,
                () => { PlayClickSfx(); ShowTaskCard(true); });

            CreateActionButton(rightRow, "FeeRulesBtn", "费用规则", 102f, 38f,
                OrchardDispatchPalette.CardBg, OrchardDispatchPalette.InkPrimary, OrchardDispatchPalette.CardBorder,
                () => { PlayClickSfx(); ShowFeeRules(true); });

            CreateActionButton(rightRow, "MockL1Btn", "模拟第一关入库", 148f, 38f,
                OrchardDispatchPalette.OrangeSoftBg, OrchardDispatchPalette.OrangePrimary, OrchardDispatchPalette.OrangePrimary,
                () => { PlayClickSfx(); CycleMockLevel1Input(); });

            if (dispatchBridge.HasDispatchScene)
            {
                CreateActionButton(rightRow, "Dispatch3DBtn", "3D 实景发车", 132f, 38f,
                    OrchardDispatchPalette.GreenPrimary, Color.white, null,
                    () => { PlayClickSfx(); Start3DDispatchShow(useOptimalPlan: isViewingAlgorithm || hasSubmittedComparison); });
            }
        }

        private UnityEngine.UI.Text CreateHeaderChip(RectTransform parent, string name, string initial, Color32 bgCol, Color32 txtCol, float width)
        {
            var chip = CreatePanel(parent, name, bgCol, 10, null);
            chip.sizeDelta = new Vector2(width, 38f);
            var txt = CreateLabel(chip, "Text", initial, Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f),
                boldFont, 15, txtCol, TextAnchor.MiddleCenter);
            return txt;
        }

        private void BuildLeftInventoryColumn(RectTransform parent)
        {
            var pad = CreatePaddedContainer(parent, "LeftInner", 20f);

            // 标题
            CreateLabel(pad, "Title", "当前库存", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -34f), new Vector2(0f, 0f), boldFont, 22, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);

            // 第一关来源标签卡片
            var srcBox = CreatePanel(pad, "SourceBanner", OrchardDispatchPalette.GreenSoftBg, 10, null);
            srcBox.anchorMin = new Vector2(0f, 1f);
            srcBox.anchorMax = new Vector2(1f, 1f);
            srcBox.pivot = new Vector2(0.5f, 1f);
            srcBox.anchoredPosition = new Vector2(0f, -44f);
            srcBox.sizeDelta = new Vector2(0f, 44f);
            sourceBannerBg = srcBox.GetComponent<UnityEngine.UI.Image>();
            sourceBannerText = CreateLabel(srcBox, "SourceText", "", Vector2.zero, Vector2.one,
                new Vector2(10f, 4f), new Vector2(-10f, -4f), regularFont, 13, OrchardDispatchPalette.GreenPrimary, TextAnchor.MiddleLeft);
            sourceBannerText.horizontalOverflow = HorizontalWrapMode.Wrap;

            // AI 复核拦截提示
            aiRecheckNoteText = CreateLabel(pad, "AiRecheckNote", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(2f, -124f), new Vector2(-2f, -94f),
                regularFont, 13, OrchardDispatchPalette.InkSecondary, TextAnchor.MiddleLeft);
            aiRecheckNoteText.horizontalOverflow = HorizontalWrapMode.Wrap;

            // A/B/C/D 四个库存行
            string[] titles = { "精品果 A 级", "普通果 B 级", "加工果 C 级", "不合格果 D 级" };
            string[] subs = { "礼盒 / 商超 / 集市 / 加工", "商超 / 集市 / 加工", "仅果汁加工渠道", "不可售 · 剔除" };
            Color32[] dotColors =
            {
                OrchardDispatchPalette.GradeAColor,
                OrchardDispatchPalette.GradeBColor,
                OrchardDispatchPalette.GradeCColor,
                OrchardDispatchPalette.GradeDColor
            };

            float rowTop = -138f;
            float rowHeight = 96f;
            float rowGap = 10f;

            for (int g = 0; g < 4; g++)
            {
                var row = CreatePanel(pad, $"GradeRow_{(FruitGrade)g}", OrchardDispatchPalette.CardSubtleBg, 12, OrchardDispatchPalette.CardBorder);
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = new Vector2(1f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, rowTop - g * (rowHeight + rowGap));
                row.sizeDelta = new Vector2(0f, rowHeight);

                // 色点
                var dot = new GameObject("Dot", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
                dot.SetParent(row, false);
                dot.anchorMin = new Vector2(0f, 1f);
                dot.anchorMax = new Vector2(0f, 1f);
                dot.pivot = new Vector2(0f, 1f);
                dot.anchoredPosition = new Vector2(14f, -17f);
                dot.sizeDelta = new Vector2(12f, 12f);
                var dotImg = dot.GetComponent<UnityEngine.UI.Image>();
                dotImg.sprite = OrchardUiSprites.GetCircle();
                dotImg.color = dotColors[g];
                dotImg.raycastTarget = false;

                CreateLabel(row, "Name", titles[g], new Vector2(0f, 1f), new Vector2(0.60f, 1f),
                    new Vector2(32f, -34f), new Vector2(0f, -10f), boldFont, 16, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);

                gradeValueTexts[g] = CreateLabel(row, "Qty", "0 / 0", new Vector2(0.54f, 1f), new Vector2(1f, 1f),
                    new Vector2(0f, -34f), new Vector2(-14f, -10f), boldFont, 16, dotColors[g], TextAnchor.MiddleRight);

                CreateLabel(row, "Sub", subs[g], new Vector2(0f, 1f), new Vector2(0.68f, 1f),
                    new Vector2(14f, -58f), new Vector2(0f, -36f), regularFont, 13, OrchardDispatchPalette.InkSecondary, TextAnchor.MiddleLeft);

                gradeStatusBadges[g] = CreateLabel(row, "Badge", "", new Vector2(0.66f, 1f), new Vector2(1f, 1f),
                    new Vector2(0f, -58f), new Vector2(-14f, -36f), boldFont, 12, OrchardDispatchPalette.InkMuted, TextAnchor.MiddleRight);

                // 剩余进度条
                var barTrack = CreatePanel(row, "Track", OrchardDispatchPalette.TrackBg, 4, null);
                barTrack.anchorMin = new Vector2(0f, 0f);
                barTrack.anchorMax = new Vector2(1f, 0f);
                barTrack.pivot = new Vector2(0.5f, 0f);
                barTrack.anchoredPosition = new Vector2(0f, 14f);
                barTrack.sizeDelta = new Vector2(-28f, 10f);

                var barFill = CreatePanel(barTrack, "Fill", dotColors[g], 4, null);
                barFill.anchorMin = new Vector2(0f, 0f);
                barFill.anchorMax = new Vector2(1f, 1f);
                barFill.offsetMin = Vector2.zero;
                barFill.offsetMax = Vector2.zero;
                gradeBarFills[g] = barFill.GetComponent<UnityEngine.UI.Image>();
            }

            // 分隔线
            var div = CreatePanel(pad, "Divider", OrchardDispatchPalette.CardBorder, 0, null);
            div.anchorMin = new Vector2(0f, 0f);
            div.anchorMax = new Vector2(1f, 0f);
            div.pivot = new Vector2(0.5f, 0f);
            div.anchoredPosition = new Vector2(0f, 244f);
            div.sizeDelta = new Vector2(0f, 1.5f);

            // 车辆实时装载条（呼应截图左下角的一号车/二号车双条）
            CreateLabel(pad, "VehTitle", "车辆实时载重（分拣即同步装车）",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 208f), new Vector2(0f, 236f),
                boldFont, 15, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);

            BuildVehicleLoadBar(pad, "Veh1Bar", 160f, OrchardDispatchPalette.GreenPrimary, out veh1LoadText, out veh1LoadFill);
            BuildVehicleLoadBar(pad, "Veh2Bar", 112f, OrchardDispatchPalette.OrangePrimary, out veh2LoadText, out veh2LoadFill);

            // 左栏底部两个实用快捷按钮
            CreateActionButtonAnchored(pad, "FillTypicalBtn", "填入人工经验方案（快速试玩）",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 52f), new Vector2(0f, 94f),
                OrchardDispatchPalette.CardSubtleBg, OrchardDispatchPalette.InkPrimary, OrchardDispatchPalette.CardBorder,
                () => { PlayClickSfx(); FillTypicalHumanPlan(); });

            CreateActionButtonAnchored(pad, "BruiseEventBtn", "突发模拟：运输碰伤重分级",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 42f),
                OrchardDispatchPalette.AmberSoftBg, OrchardDispatchPalette.AmberWarn, OrchardDispatchPalette.AmberWarn,
                () => { TriggerTransitBruiseEvent(); });
        }

        private void BuildVehicleLoadBar(RectTransform parent, string name, float yOffset, Color32 barColor,
            out UnityEngine.UI.Text labelText, out UnityEngine.UI.Image fillImg)
        {
            var holder = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            holder.anchorMin = new Vector2(0f, 0f);
            holder.anchorMax = new Vector2(1f, 0f);
            holder.pivot = new Vector2(0.5f, 0f);
            holder.anchoredPosition = new Vector2(0f, yOffset);
            holder.sizeDelta = new Vector2(0f, 40f);

            labelText = CreateLabel(holder, "Label", "", new Vector2(0f, 0.45f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, boldFont, 14, barColor, TextAnchor.MiddleLeft);

            var track = CreatePanel(holder, "Track", OrchardDispatchPalette.TrackBg, 5, null);
            track.anchorMin = new Vector2(0f, 0f);
            track.anchorMax = new Vector2(1f, 0f);
            track.pivot = new Vector2(0.5f, 0f);
            track.anchoredPosition = new Vector2(0f, 2f);
            track.sizeDelta = new Vector2(0f, 10f);

            var fill = CreatePanel(track, "Fill", barColor, 5, null);
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            fillImg = fill.GetComponent<UnityEngine.UI.Image>();
        }

        private RectTransform ordersListContainer;

        private void BuildMiddleOrdersColumn(RectTransform parent)
        {
            var pad = CreatePaddedContainer(parent, "MiddleInner", 22f);

            // 头部
            middleTitleText = CreateLabel(pad, "Title", "人工分拣与派单",
                new Vector2(0f, 1f), new Vector2(0.45f, 1f), new Vector2(0f, -34f), Vector2.zero,
                boldFont, 22, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);

            middleSummaryText = CreateLabel(pad, "Summary", "",
                new Vector2(0.42f, 1f), new Vector2(1f, 1f), new Vector2(0f, -34f), Vector2.zero,
                boldFont, 15, OrchardDispatchPalette.InkSecondary, TextAnchor.MiddleRight);

            middleModeHintText = CreateLabel(pad, "ModeHint",
                "拖动滑块为每张订单分拣等级果，并选择承运车辆与配送顺序；右侧路线与运费实时联动。",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -62f), new Vector2(0f, -38f),
                regularFont, 13, OrchardDispatchPalette.InkSecondary, TextAnchor.MiddleLeft);

            // 4 张订单卡片容器
            ordersListContainer = new GameObject("OrdersList", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            ordersListContainer.SetParent(pad, false);
            ordersListContainer.anchorMin = new Vector2(0f, 0f);
            ordersListContainer.anchorMax = new Vector2(1f, 1f);
            ordersListContainer.offsetMin = new Vector2(0f, 0f);
            ordersListContainer.offsetMax = new Vector2(0f, -72f);

            var vlg = ordersListContainer.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            BuildOrderCards();
        }

        private void BuildOrderCards()
        {
            orderCardWidgets.Clear();
            for (int i = ordersListContainer.childCount - 1; i >= 0; i--)
                Destroy(ordersListContainer.GetChild(i).gameObject);

            for (int j = 0; j < scenario.orders.Count; j++)
            {
                int orderIdx = j;
                var ord = scenario.orders[j];

                int eligibleCount = (ord.acceptA ? 1 : 0) + (ord.acceptB ? 1 : 0) + (ord.acceptC ? 1 : 0);
                float cardHeight = 76f + eligibleCount * 48f;

                var card = CreatePanel(ordersListContainer, $"OrderCard_{ord.code}", OrchardDispatchPalette.CardSubtleBg, 14, OrchardDispatchPalette.CardBorder);
                var le = card.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = cardHeight;
                le.flexibleHeight = eligibleCount;

                var widgets = new OrderCardWidgets
                {
                    orderIndex = orderIdx,
                    cardBorder = card.Find("Border")?.GetComponent<UnityEngine.UI.Image>()
                };

                // 卡片上半部：商户名、时间窗、单价、承运车与顺序
                var topRow = new GameObject("TopRow", typeof(RectTransform)).GetComponent<RectTransform>();
                topRow.SetParent(card, false);
                topRow.anchorMin = new Vector2(0f, 1f);
                topRow.anchorMax = new Vector2(1f, 1f);
                topRow.pivot = new Vector2(0.5f, 1f);
                topRow.anchoredPosition = new Vector2(0f, -10f);
                topRow.sizeDelta = new Vector2(-28f, 54f);

                // 编号胶囊
                var codePill = CreatePanel(topRow, "CodePill", OrchardDispatchPalette.DepotDark, 8, null);
                codePill.anchorMin = new Vector2(0f, 0.5f);
                codePill.anchorMax = new Vector2(0f, 0.5f);
                codePill.pivot = new Vector2(0f, 0.5f);
                codePill.anchoredPosition = Vector2.zero;
                codePill.sizeDelta = new Vector2(36f, 28f);
                CreateLabel(codePill, "CodeTxt", ord.code, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    boldFont, 14, Color.white, TextAnchor.MiddleCenter);

                // 商户名 + 渠道与等级要求
                CreateLabel(topRow, "MerchantName", $"{ord.merchantName}  ·  {ord.channelTag}",
                    new Vector2(0f, 0.52f), new Vector2(0.58f, 1f), new Vector2(44f, 0f), Vector2.zero,
                    boldFont, 17, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);

                string subLine = $"{ord.GetAcceptedGradesText()}  |  单价 ¥{ord.unitPrice:0.0}（分拣¥{ord.sortingCostA:0.0}） |  窗 {ord.GetTimeWindowText()}";
                CreateLabel(topRow, "MetaInfo", subLine,
                    new Vector2(0f, 0f), new Vector2(0.62f, 0.50f), new Vector2(44f, 0f), Vector2.zero,
                    regularFont, 13, OrchardDispatchPalette.InkSecondary, TextAnchor.MiddleLeft);

                // 已分配/需求徽章
                var allocBg = CreatePanel(topRow, "AllocBadge", OrchardDispatchPalette.PillIdleBg, 8, null);
                allocBg.anchorMin = new Vector2(1f, 0.5f);
                allocBg.anchorMax = new Vector2(1f, 0.5f);
                allocBg.pivot = new Vector2(1f, 0.5f);
                allocBg.anchoredPosition = new Vector2(-186f, 0f);
                allocBg.sizeDelta = new Vector2(92f, 34f);
                widgets.allocatedBadgeBg = allocBg.GetComponent<UnityEngine.UI.Image>();
                widgets.allocatedBadgeText = CreateLabel(allocBg, "Txt", $"0/{ord.demand}",
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    boldFont, 14, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleCenter);

                // 承运车辆切换按钮（点击在 一号车 -> 二号车 -> 不派送 循环）
                widgets.vehicleBtn = CreateActionButtonAnchored(topRow, "VehSelectBtn", "一号车",
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-178f, -17f), new Vector2(-78f, 17f),
                    OrchardDispatchPalette.GreenSoftBg, OrchardDispatchPalette.GreenPrimary, OrchardDispatchPalette.GreenPrimary,
                    () => { PlayClickSfx(); CycleOrderVehicle(orderIdx); });
                widgets.vehicleBtnBg = widgets.vehicleBtn.GetComponent<UnityEngine.UI.Image>();
                widgets.vehicleBtnText = widgets.vehicleBtn.GetComponentInChildren<UnityEngine.UI.Text>();

                // 站序按钮（1..4 循环）
                widgets.stopOrderBtn = CreateActionButtonAnchored(topRow, "OrderSelectBtn", "序 1",
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-70f, -17f), new Vector2(0f, 17f),
                    OrchardDispatchPalette.CardBg, OrchardDispatchPalette.InkPrimary, OrchardDispatchPalette.CardBorder,
                    () => { PlayClickSfx(); CycleOrderStopRank(orderIdx); });
                widgets.stopOrderBtnText = widgets.stopOrderBtn.GetComponentInChildren<UnityEngine.UI.Text>();

                // 卡片下半部：各合规等级的滑块 + 快捷步进按钮
                int rowIdx = 0;
                for (int g = 0; g < 3; g++)
                {
                    var grade = (FruitGrade)g;
                    if (!ord.Accepts(grade)) continue;

                    var rowWidgets = BuildOrderGradeSliderRow(card, orderIdx, grade, rowIdx, ord);
                    widgets.gradeRows.Add(rowWidgets);
                    rowIdx++;
                }

                orderCardWidgets.Add(widgets);
            }
        }

        private GradeRowWidgets BuildOrderGradeSliderRow(
            RectTransform card, int orderIndex, FruitGrade grade, int visualRowIndex, MerchantOrderConfig ord)
        {
            Color32 gradeColor = grade == FruitGrade.A ? OrchardDispatchPalette.GradeAColor
                : grade == FruitGrade.B ? OrchardDispatchPalette.GradeBColor
                : OrchardDispatchPalette.GradeCColor;

            float yTop = -68f - visualRowIndex * 46f;
            var row = new GameObject($"GradeSlider_{grade}", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(card, false);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, yTop);
            row.sizeDelta = new Vector2(-28f, 38f);

            // 等级徽章
            var tag = CreatePanel(row, "Tag", gradeColor, 7, null);
            tag.anchorMin = new Vector2(0f, 0.5f);
            tag.anchorMax = new Vector2(0f, 0.5f);
            tag.pivot = new Vector2(0f, 0.5f);
            tag.anchoredPosition = Vector2.zero;
            tag.sizeDelta = new Vector2(46f, 26f);
            CreateLabel(tag, "T", $"{grade}级", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                boldFont, 13, Color.white, TextAnchor.MiddleCenter);

            // 降级警示小徽章（仅非礼盒订单的 A 级行拥有，分配 > 0 时显露）
            var warnPill = CreatePanel(row, "DowngradeTag", OrchardDispatchPalette.AmberSoftBg, 6, OrchardDispatchPalette.AmberWarn);
            warnPill.anchorMin = new Vector2(0f, 0.5f);
            warnPill.anchorMax = new Vector2(0f, 0.5f);
            warnPill.pivot = new Vector2(0f, 0.5f);
            warnPill.anchoredPosition = new Vector2(52f, 0f);
            warnPill.sizeDelta = new Vector2(64f, 24f);
            CreateLabel(warnPill, "W", "降级!", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                boldFont, 12, OrchardDispatchPalette.AmberWarn, TextAnchor.MiddleCenter);
            warnPill.gameObject.SetActive(false);

            // 滑块主体
            float sliderLeft = (grade == FruitGrade.A && !(ord.acceptA && !ord.acceptB && !ord.acceptC)) ? 124f : 56f;
            var slider = CreateStyledSlider(row, "Slider", sliderLeft, -206f, gradeColor, out var fillImg);
            slider.wholeNumbers = true;
            slider.minValue = 0;
            slider.maxValue = Mathf.Max(1, ord.demand);
            slider.onValueChanged.AddListener(val =>
            {
                if (suppressSliderEvents) return;
                OnManualGradeAllocationChanged(orderIndex, grade, Mathf.RoundToInt(val));
            });

            // 实时数值
            var countTxt = CreateLabel(row, "Val", "0",
                new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(-198f, 0f), new Vector2(-148f, 0f),
                boldFont, 15, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleRight);

            int step = ord.demand >= 30 ? 10 : 1;

            var minusBtn = CreateActionButtonAnchored(row, "MinusBtn", $"-{step}",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-140f, -14f), new Vector2(-98f, 14f),
                OrchardDispatchPalette.CardBg, OrchardDispatchPalette.InkPrimary, OrchardDispatchPalette.CardBorder,
                () => { PlayClickSfx(); StepManualAllocation(orderIndex, grade, -step); });

            var plusBtn = CreateActionButtonAnchored(row, "PlusBtn", $"+{step}",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-93f, -14f), new Vector2(-51f, 14f),
                OrchardDispatchPalette.CardBg, OrchardDispatchPalette.InkPrimary, OrchardDispatchPalette.CardBorder,
                () => { PlayClickSfx(); StepManualAllocation(orderIndex, grade, step); });

            var maxBtn = CreateActionButtonAnchored(row, "MaxBtn", "拉满",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-46f, -14f), new Vector2(0f, 14f),
                OrchardDispatchPalette.GreenSoftBg, OrchardDispatchPalette.GreenPrimary, OrchardDispatchPalette.GreenPrimary,
                () => { PlayClickSfx(); FillMaxManualAllocation(orderIndex, grade); });

            return new GradeRowWidgets
            {
                grade = grade,
                slider = slider,
                sliderFill = fillImg,
                countText = countTxt,
                minusBtn = minusBtn,
                plusBtn = plusBtn,
                maxBtn = maxBtn,
                downgradeTagObj = warnPill.gameObject
            };
        }

        private void BuildRightMapAndProfitColumn(RectTransform parent)
        {
            // 上卡片：配送路线可视化地图（占约 60% 高度）
            var mapCard = CreateCard(parent, "DeliveryMapCard");
            mapCard.anchorMin = new Vector2(0f, 0.395f);
            mapCard.anchorMax = new Vector2(1f, 1f);
            mapCard.offsetMin = new Vector2(0f, 8f);
            mapCard.offsetMax = Vector2.zero;

            var mapPad = CreatePaddedContainer(mapCard, "MapInner", 20f);

            CreateLabel(mapPad, "MapTitle", "配送路线",
                new Vector2(0f, 1f), new Vector2(0.45f, 1f), new Vector2(0f, -34f), Vector2.zero,
                boldFont, 22, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);

            // 右上角「人工 | 算法」切换胶囊（严格呼应团队截图）
            var toggleWrap = CreatePanel(mapPad, "ModeToggle", OrchardDispatchPalette.PillIdleBg, 10, OrchardDispatchPalette.CardBorder);
            toggleWrap.anchorMin = new Vector2(1f, 1f);
            toggleWrap.anchorMax = new Vector2(1f, 1f);
            toggleWrap.pivot = new Vector2(1f, 1f);
            toggleWrap.anchoredPosition = new Vector2(0f, 0f);
            toggleWrap.sizeDelta = new Vector2(144f, 36f);

            toggleHumanBtn = CreateActionButtonAnchored(toggleWrap, "HumanModeBtn", "人工",
                new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(3f, 3f), new Vector2(-1f, -3f),
                OrchardDispatchPalette.GreenPrimary, Color.white, null,
                () => { PlayClickSfx(); SetViewMode(false); });
            toggleHumanBg = toggleHumanBtn.GetComponent<UnityEngine.UI.Image>();
            toggleHumanLabel = toggleHumanBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            toggleAlgoBtn = CreateActionButtonAnchored(toggleWrap, "AlgoModeBtn", "算法",
                new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(1f, 3f), new Vector2(-3f, -3f),
                Color.clear, OrchardDispatchPalette.InkPrimary, null,
                () => { PlayClickSfx(); SetViewMode(true); });
            toggleAlgoBg = toggleAlgoBtn.GetComponent<UnityEngine.UI.Image>();
            toggleAlgoLabel = toggleAlgoBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            // 圆角地图视口（使用 RectMask2D 避免与自定义 MaskableGraphic 的 Stencil 冲突导致河道/路网/路线不显示）
            var mapFrame = CreatePanel(mapPad, "MapViewport", new Color32(215, 232, 200, 255), 14, OrchardDispatchPalette.CardBorder);
            mapFrame.anchorMin = new Vector2(0f, 0f);
            mapFrame.anchorMax = new Vector2(1f, 1f);
            mapFrame.offsetMin = new Vector2(0f, 66f);
            mapFrame.offsetMax = new Vector2(0f, -46f);
            mapFrame.gameObject.AddComponent<RectMask2D>();

            var mapGo = new GameObject("MapCanvasGraphic", typeof(RectTransform), typeof(CanvasRenderer), typeof(OrchardDeliveryMapGraphic));
            mapGo.transform.SetParent(mapFrame, false);
            var mapGoRt = mapGo.GetComponent<RectTransform>();
            StretchFull(mapGoRt);
            mapGraphic = mapGo.GetComponent<OrchardDeliveryMapGraphic>();
            mapGraphic.raycastTarget = false;

            mapOverlayRoot = new GameObject("MapOverlayPins", typeof(RectTransform)).GetComponent<RectTransform>();
            mapOverlayRoot.SetParent(mapFrame, false);
            StretchFull(mapOverlayRoot);

            BuildMapOverlayPins();

            // 地图下方双车路线时刻表（对齐截图底部时刻表）
            routeLine1Text = CreateLabel(mapPad, "RouteLine1", "",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(2f, 32f), new Vector2(-2f, 58f),
                regularFont, 14, OrchardDispatchPalette.GreenPrimary, TextAnchor.MiddleLeft);

            routeLine2Text = CreateLabel(mapPad, "RouteLine2", "",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(2f, 2f), new Vector2(-2f, 28f),
                regularFont, 14, OrchardDispatchPalette.OrangePrimary, TextAnchor.MiddleLeft);

            // 下卡片：实时收益表与操作台（占约 39.5% 高度）
            var profitCard = CreateCard(parent, "LiveProfitCard");
            profitCard.anchorMin = new Vector2(0f, 0f);
            profitCard.anchorMax = new Vector2(1f, 0.395f);
            profitCard.offsetMin = Vector2.zero;
            profitCard.offsetMax = new Vector2(0f, -8f);

            var pPad = CreatePaddedContainer(profitCard, "ProfitInner", 20f);

            // 主 KPI：联合净收益 + 订单满足率
            heroProfitSubtitleText = CreateLabel(pPad, "ProfitLabel", "当前联合净收益（分拣毛利 − 配送运费）",
                new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(0f, -24f), Vector2.zero,
                boldFont, 14, OrchardDispatchPalette.InkSecondary, TextAnchor.MiddleLeft);

            heroNetProfitText = CreateLabel(pPad, "NetProfitVal", "¥0.00",
                new Vector2(0f, 1f), new Vector2(0.58f, 1f), new Vector2(0f, -82f), new Vector2(0f, -24f),
                boldFont, 44, OrchardDispatchPalette.GreenPrimary, TextAnchor.MiddleLeft);

            CreateLabel(pPad, "FulfillLabel", "订单满足率",
                new Vector2(0.62f, 1f), new Vector2(1f, 1f), new Vector2(0f, -24f), Vector2.zero,
                boldFont, 14, OrchardDispatchPalette.InkSecondary, TextAnchor.MiddleRight);

            heroFulfillmentText = CreateLabel(pPad, "FulfillVal", "0.0%",
                new Vector2(0.62f, 1f), new Vector2(1f, 1f), new Vector2(0f, -64f), new Vector2(0f, -24f),
                boldFont, 30, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleRight);

            var fulTrack = CreatePanel(pPad, "FulTrack", OrchardDispatchPalette.TrackBg, 5, null);
            fulTrack.anchorMin = new Vector2(0.62f, 1f);
            fulTrack.anchorMax = new Vector2(1f, 1f);
            fulTrack.pivot = new Vector2(1f, 1f);
            fulTrack.anchoredPosition = new Vector2(0f, -72f);
            fulTrack.sizeDelta = new Vector2(0f, 10f);
            var fulFill = CreatePanel(fulTrack, "Fill", OrchardDispatchPalette.GreenPrimary, 5, null);
            fulFill.anchorMin = Vector2.zero;
            fulFill.anchorMax = new Vector2(0f, 1f);
            fulFill.offsetMin = Vector2.zero;
            fulFill.offsetMax = Vector2.zero;
            heroFulfillmentFill = fulFill.GetComponent<UnityEngine.UI.Image>();

            // 三列细项拆解卡片（把分拣与配送成本透明展示）
            var metricsRow = new GameObject("MetricsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            metricsRow.SetParent(pPad, false);
            metricsRow.anchorMin = new Vector2(0f, 1f);
            metricsRow.anchorMax = new Vector2(1f, 1f);
            metricsRow.pivot = new Vector2(0.5f, 1f);
            metricsRow.anchoredPosition = new Vector2(0f, -98f);
            metricsRow.sizeDelta = new Vector2(0f, 78f);
            var mhlg = metricsRow.GetComponent<HorizontalLayoutGroup>();
            mhlg.spacing = 10f;
            mhlg.childControlWidth = true;
            mhlg.childControlHeight = true;
            mhlg.childForceExpandWidth = true;
            mhlg.childForceExpandHeight = true;

            metricGrossMarginText = CreateMetricMiniBox(metricsRow, "分拣销售毛利", "+¥0.00", OrchardDispatchPalette.GreenPrimary);
            metricTransportCostText = CreateMetricMiniBox(metricsRow, "配送运输成本", "-¥0.00", OrchardDispatchPalette.OrangePrimary);
            metricWasteText = CreateMetricMiniBox(metricsRow, "降级 A / 未售果", "0 / 0 枚", OrchardDispatchPalette.InkPrimary);

            // 约束告警条（超载或未派车时自动显示）
            var warnRt = CreatePanel(pPad, "WarningBanner", OrchardDispatchPalette.DangerSoftBg, 10, OrchardDispatchPalette.DangerRed);
            warnRt.anchorMin = new Vector2(0f, 0f);
            warnRt.anchorMax = new Vector2(1f, 0f);
            warnRt.pivot = new Vector2(0.5f, 0f);
            warnRt.anchoredPosition = new Vector2(0f, 64f);
            warnRt.sizeDelta = new Vector2(0f, 34f);
            warningBannerObj = warnRt.gameObject;
            warningBannerText = CreateLabel(warnRt, "WarnTxt", "", Vector2.zero, Vector2.one,
                new Vector2(12f, 0f), new Vector2(-12f, 0f), boldFont, 13, OrchardDispatchPalette.DangerRed, TextAnchor.MiddleLeft);
            warningBannerObj.SetActive(false);

            // 底部按钮行：[重置] [修改人工方案/看对比] [提交并智能统筹]
            var ctaRow = new GameObject("CtaRow", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            ctaRow.SetParent(pPad, false);
            ctaRow.anchorMin = new Vector2(0f, 0f);
            ctaRow.anchorMax = new Vector2(1f, 0f);
            ctaRow.pivot = new Vector2(0.5f, 0f);
            ctaRow.anchoredPosition = Vector2.zero;
            ctaRow.sizeDelta = new Vector2(0f, 52f);
            var chlg = ctaRow.GetComponent<HorizontalLayoutGroup>();
            chlg.spacing = 12f;
            chlg.childControlWidth = true;
            chlg.childControlHeight = true;
            chlg.childForceExpandWidth = false;
            chlg.childForceExpandHeight = true;

            var resetBtn = CreateActionButton(ctaRow, "ResetBtn", "重 置", 112f, 52f,
                OrchardDispatchPalette.CardBg, OrchardDispatchPalette.InkPrimary, OrchardDispatchPalette.CardBorder,
                () => { PlayClickSfx(); ResetManualPlan(); });
            resetBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 112f;

            secondaryActionBtn = CreateActionButton(ctaRow, "SecondaryBtn", "修改人工方案", 168f, 52f,
                OrchardDispatchPalette.CardSubtleBg, OrchardDispatchPalette.GreenPrimary, OrchardDispatchPalette.GreenPrimary,
                () =>
                {
                    PlayClickSfx();
                    if (isViewingAlgorithm) SetViewMode(false);
                    else if (hasSubmittedComparison) ShowCompareModal(true);
                    else SetViewMode(true);
                });
            secondaryActionBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 178f;
            secondaryActionLabel = secondaryActionBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            var submitBtn = CreateActionButton(ctaRow, "SubmitOptimizeBtn", "提交并智能统筹", 260f, 52f,
                OrchardDispatchPalette.GreenPrimary, Color.white, null,
                () => { SubmitAndCompare(); });
            var submitLe = submitBtn.gameObject.AddComponent<LayoutElement>();
            submitLe.flexibleWidth = 1f;
            submitBtn.GetComponentInChildren<UnityEngine.UI.Text>().fontSize = 18;
        }

        private UnityEngine.UI.Text CreateMetricMiniBox(RectTransform parent, string title, string initialVal, Color32 valColor)
        {
            var box = CreatePanel(parent, $"Metric_{title}", OrchardDispatchPalette.CardSubtleBg, 10, OrchardDispatchPalette.CardBorder);
            CreateLabel(box, "Caption", title, new Vector2(0f, 0.54f), new Vector2(1f, 1f),
                new Vector2(12f, 0f), new Vector2(-10f, -6f), regularFont, 13, OrchardDispatchPalette.InkSecondary, TextAnchor.MiddleLeft);
            return CreateLabel(box, "Val", initialVal, new Vector2(0f, 0f), new Vector2(1f, 0.56f),
                new Vector2(12f, 6f), new Vector2(-10f, 0f), boldFont, 19, valColor, TextAnchor.MiddleLeft);
        }

        private void BuildMapOverlayPins()
        {
            mapPinWidgets.Clear();
            for (int i = mapOverlayRoot.childCount - 1; i >= 0; i--)
                Destroy(mapOverlayRoot.GetChild(i).gameObject);

            // 指北针 "北" 字
            CreateLabel(mapOverlayRoot, "NorthTxt", "北",
                new Vector2(0.89f, 0.87f), new Vector2(0.97f, 0.96f), Vector2.zero, Vector2.zero,
                boldFont, 13, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleCenter);

            // 左下角说明
            CreateLabel(mapOverlayRoot, "MapCaption", "模拟路网 · 按直线里程与收货时间窗计费",
                new Vector2(0.02f, 0.02f), new Vector2(0.60f, 0.10f), Vector2.zero, Vector2.zero,
                regularFont, 12, new Color32(62, 86, 68, 220), TextAnchor.MiddleLeft);

            // 合作社仓库标签
            var depotPin = CreatePanel(mapOverlayRoot, "DepotLabel", OrchardDispatchPalette.DepotDark, 8, null);
            depotPin.anchorMin = scenario.depotMapPos;
            depotPin.anchorMax = scenario.depotMapPos;
            depotPin.pivot = new Vector2(0.5f, 0f);
            depotPin.anchoredPosition = new Vector2(0f, 14f);
            depotPin.sizeDelta = new Vector2(106f, 28f);
            CreateLabel(depotPin, "Txt", scenario.depotName, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                boldFont, 13, Color.white, TextAnchor.MiddleCenter);

            // 4 个商户气泡标签
            for (int j = 0; j < scenario.orders.Count; j++)
            {
                var ord = scenario.orders[j];
                var pin = CreatePanel(mapOverlayRoot, $"Pin_{ord.code}", OrchardDispatchPalette.InkMuted, 8, null);
                pin.anchorMin = ord.mapNormalizedPos;
                pin.anchorMax = ord.mapNormalizedPos;
                pin.pivot = new Vector2(0.5f, 0f);
                pin.anchoredPosition = new Vector2(0f, 13f);
                pin.sizeDelta = new Vector2(148f, 30f);

                var txt = CreateLabel(pin, "Txt", $"{ord.code} {ord.merchantName}", Vector2.zero, Vector2.one,
                    new Vector2(6f, 0f), new Vector2(-6f, 0f), boldFont, 13, Color.white, TextAnchor.MiddleCenter);

                mapPinWidgets.Add(new MapPinWidgets
                {
                    orderIndex = j,
                    container = pin,
                    pillBg = pin.GetComponent<UnityEngine.UI.Image>(),
                    pillText = txt
                });
            }
        }

        // =========================================================================
        // 三个模态弹窗：前置任务卡 / 费用规则 / 人工 vs 算法联合对比结算
        // =========================================================================

        private void BuildTaskCardModal(RectTransform root)
        {
            bool has3D = dispatchBridge.HasDispatchScene;
            var overlayBg = has3D ? new Color32(14, 28, 22, 72) : OrchardDispatchPalette.OverlayDim;
            var overlay = CreatePanel(root, "TaskCardModal", overlayBg, 0, null);
            StretchFull(overlay);
            taskCardModal = overlay.gameObject;

            RectTransform dialog;
            if (has3D)
            {
                // 对齐队友 01/06「装箱交接」：左上精致徽章 + 左侧毛玻璃清单卡，右侧留给 3D 智能分选工厂实景
                var topBadge = CreatePanel(overlay, "TopStageBadge", new Color32(25, 58, 50, 232), 14, null);
                topBadge.anchorMin = new Vector2(0f, 1f);
                topBadge.anchorMax = new Vector2(0f, 1f);
                topBadge.pivot = new Vector2(0f, 1f);
                topBadge.anchoredPosition = new Vector2(36f, -24f);
                topBadge.sizeDelta = new Vector2(316f, 40f);
                CreateLabel(topBadge, "Txt", "装箱交接  |  第二关 / 智能分选中心",
                    Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, 0f),
                    boldFont, 14, Color.white, TextAnchor.MiddleCenter);

                dialog = CreatePanel(overlay, "Dialog", new Color32(255, 255, 255, 240), 16, OrchardDispatchPalette.CardBorder);
                dialog.anchorMin = new Vector2(0f, 0.5f);
                dialog.anchorMax = new Vector2(0f, 0.5f);
                dialog.pivot = new Vector2(0f, 0.5f);
                dialog.anchoredPosition = new Vector2(36f, 12f);
                dialog.sizeDelta = new Vector2(600f, 620f);
            }
            else
            {
                dialog = CreateCard(overlay, "Dialog");
                dialog.anchorMin = new Vector2(0.5f, 0.5f);
                dialog.anchorMax = new Vector2(0.5f, 0.5f);
                dialog.pivot = new Vector2(0.5f, 0.5f);
                dialog.sizeDelta = new Vector2(780f, 540f);
            }

            var pad = CreatePaddedContainer(dialog, "Inner", 30f);

            var badge = CreatePanel(pad, "Badge", OrchardDispatchPalette.GreenSoftBg, 8, null);
            badge.anchorMin = new Vector2(0f, 1f);
            badge.anchorMax = new Vector2(0f, 1f);
            badge.pivot = new Vector2(0f, 1f);
            badge.anchoredPosition = Vector2.zero;
            badge.sizeDelta = new Vector2(180f, 30f);
            CreateLabel(badge, "T", "第二关 · 前置任务卡", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                boldFont, 14, OrchardDispatchPalette.GreenPrimary, TextAnchor.MiddleCenter);

            CreateLabel(pad, "Title", has3D ? "本批装箱入库清单\n与联合调度规则" : "成为合作社调度长：分拣分配 × 配送路径联合决策",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, has3D ? -104f : -78f), new Vector2(0f, -38f),
                boldFont, has3D ? 25 : 26, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);

            // 库存承接框
            float invTop = has3D ? -118f : -92f;
            float invHeight = has3D ? 112f : 84f;
            var invBox = CreatePanel(pad, "InvSummary", OrchardDispatchPalette.CardSubtleBg, 12, OrchardDispatchPalette.CardBorder);
            invBox.anchorMin = new Vector2(0f, 1f);
            invBox.anchorMax = new Vector2(1f, 1f);
            invBox.pivot = new Vector2(0.5f, 1f);
            invBox.anchoredPosition = new Vector2(0f, invTop);
            invBox.sizeDelta = new Vector2(0f, invHeight);
            taskCardInventorySummaryText = CreateLabel(invBox, "Txt", "", Vector2.zero, Vector2.one,
                new Vector2(18f, 10f), new Vector2(-18f, -10f), boldFont, 15, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);
            taskCardInventorySummaryText.horizontalOverflow = HorizontalWrapMode.Wrap;
            taskCardInventorySummaryText.lineSpacing = 1.35f;

            string bodyText =
                "【任务目标】在库存、载重与收货时间窗约束下，最大化合作社联合净收益：\n\n" +
                "  1. 分拣匹配渠道：礼盒渠道单价最高但只收 A 级果；把 A 级果错塞进商超/加工厂会造成降级损失。\n" +
                "  2. 同步规划派车：分拣到哪家商户，就会触发对应路线的发车费与里程运费；合理分区可大幅压缩运费。\n" +
                "  3. 人工 vs 算法对比：先动手完成你的方案，点击「提交并智能统筹」，当场揭晓运筹优化带来的利润差！";

            var bodyTxt = CreateLabel(pad, "Body", bodyText,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(4f, has3D ? 20f : 84f), new Vector2(-4f, invTop - invHeight - 20f),
                regularFont, 15, OrchardDispatchPalette.InkPrimary, TextAnchor.UpperLeft);
            bodyTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyTxt.lineSpacing = 1.3f;

            if (has3D)
            {
                // 右下角暖橙主行动按钮（与队友 01 格一致）
                CreateActionButtonAnchored(overlay, "StartBtn", "→ 进入调度台",
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-246f, 28f), new Vector2(-36f, 80f),
                    OrchardDispatchPalette.OrangePrimary, Color.white, null,
                    () => { PlayClickSfx(); ShowTaskCard(false); });
            }
            else
            {
                CreateActionButtonAnchored(pad, "StartBtn", "了解规则，开始调度 →",
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-140f, 0f), new Vector2(140f, 52f),
                    OrchardDispatchPalette.GreenPrimary, Color.white, null,
                    () => { PlayClickSfx(); ShowTaskCard(false); });
            }
        }

        private void BuildFeeRulesModal(RectTransform root)
        {
            var overlay = CreatePanel(root, "FeeRulesModal", OrchardDispatchPalette.OverlayDim, 0, null);
            StretchFull(overlay);
            feeRulesModal = overlay.gameObject;

            var dialog = CreateCard(overlay, "Dialog");
            dialog.anchorMin = new Vector2(0.5f, 0.5f);
            dialog.anchorMax = new Vector2(0.5f, 0.5f);
            dialog.pivot = new Vector2(0.5f, 0.5f);
            dialog.sizeDelta = new Vector2(820f, 560f);

            var pad = CreatePaddedContainer(dialog, "Inner", 30f);

            CreateLabel(pad, "Title", "分拣与配送联合费用规则（数学模型依据）",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -38f), Vector2.zero,
                boldFont, 24, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);

            string rulesText =
                "一、联合目标函数\n" +
                "   联合净收益 Z = Σ(订单单价 - 分拣包装成本) × 分配量  −  Σ(发车基础费 + 里程运费 + 超时违约金)\n\n" +
                "二、四家商户渠道与分拣标准\n" +
                "   • 01 西园礼盒坊（只收 A）：售价 ¥5.5 / 分拣 ¥0.5（毛利 ¥5.0），收货窗 08:10–08:30\n" +
                "   • 02 东湖社区超（收 A/B）：售价 ¥3.4 / 分拣 ¥0.3（毛利 ¥3.1），收货窗 08:00–08:18\n" +
                "   • 03 北街鲜果集（收 A/B）：售价 ¥3.1 / 分拣 ¥0.2（毛利 ¥2.9），收货窗 08:00–08:17\n" +
                "   • 04 南苑加工厂（收 A/B/C）：售价 ¥1.5 / 分拣 ¥0.1（毛利 ¥1.4），收货窗 08:12–08:34\n\n" +
                "三、双车配送运费规则（仅当车辆有货发车时计费，空单不绕路）\n" +
                "   • 一号车（森林绿）：车速 24 km/h，发车费 ¥18.0，里程费 ¥3.5/km，每站装卸 3 分钟\n" +
                "   • 二号车（秭归橙）：车速 18 km/h，发车费 ¥14.0，里程费 ¥2.8/km，每站装卸 3 分钟\n" +
                "   • 超时违约金：超过商户最晚收货时间窗后按 ¥4.0 / 分钟扣减净收益";

            var txt = CreateLabel(pad, "RulesTxt", rulesText,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 70f), new Vector2(0f, -52f),
                regularFont, 15, OrchardDispatchPalette.InkPrimary, TextAnchor.UpperLeft);
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.lineSpacing = 1.28f;

            CreateActionButtonAnchored(pad, "CloseBtn", "我知道了",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-95f, 0f), new Vector2(95f, 46f),
                OrchardDispatchPalette.GreenPrimary, Color.white, null,
                () => { PlayClickSfx(); ShowFeeRules(false); });
        }

        private void BuildCompareModal(RectTransform root)
        {
            var overlay = CreatePanel(root, "CompareModal", OrchardDispatchPalette.OverlayDim, 0, null);
            StretchFull(overlay);
            compareModal = overlay.gameObject;

            var dialog = CreateCard(overlay, "Dialog");
            dialog.anchorMin = new Vector2(0.5f, 0.5f);
            dialog.anchorMax = new Vector2(0.5f, 0.5f);
            dialog.pivot = new Vector2(0.5f, 0.5f);
            dialog.sizeDelta = new Vector2(960f, 760f);

            var pad = CreatePaddedContainer(dialog, "Inner", 28f);

            // 高光利润差横幅
            var hero = CreatePanel(pad, "HeroBanner", OrchardDispatchPalette.GreenSoftBg, 14, OrchardDispatchPalette.GreenPrimary);
            hero.anchorMin = new Vector2(0f, 1f);
            hero.anchorMax = new Vector2(1f, 1f);
            hero.pivot = new Vector2(0.5f, 1f);
            hero.anchoredPosition = Vector2.zero;
            hero.sizeDelta = new Vector2(0f, 110f);

            compareHeroDeltaText = CreateLabel(hero, "Delta", "智能统筹多赚 +¥0.00",
                new Vector2(0f, 0.42f), new Vector2(1f, 1f), new Vector2(20f, 0f), new Vector2(-20f, -8f),
                boldFont, 34, OrchardDispatchPalette.GreenPrimary, TextAnchor.MiddleCenter);

            compareHeroSubText = CreateLabel(hero, "Sub", "同库存、同订单、同路网下的全局精确整数最优解对比",
                new Vector2(0f, 0f), new Vector2(1f, 0.42f), new Vector2(20f, 8f), new Vector2(-20f, 0f),
                regularFont, 15, OrchardDispatchPalette.InkSecondary, TextAnchor.MiddleCenter);

            // 左右对比卡：人工方案 vs 算法方案
            var cols = new GameObject("CompareCols", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            cols.SetParent(pad, false);
            cols.anchorMin = new Vector2(0f, 1f);
            cols.anchorMax = new Vector2(1f, 1f);
            cols.pivot = new Vector2(0.5f, 1f);
            cols.anchoredPosition = new Vector2(0f, -124f);
            cols.sizeDelta = new Vector2(0f, 216f);
            var chlg = cols.GetComponent<HorizontalLayoutGroup>();
            chlg.spacing = 16f;
            chlg.childControlWidth = true;
            chlg.childControlHeight = true;
            chlg.childForceExpandWidth = true;
            chlg.childForceExpandHeight = true;

            var leftCard = CreatePanel(cols, "HumanSummaryCard", OrchardDispatchPalette.CardSubtleBg, 12, OrchardDispatchPalette.CardBorder);
            CreateLabel(leftCard, "HTitle", "人工调度方案", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(18f, -38f), new Vector2(-18f, -8f), boldFont, 18, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);
            compareTableLeftText = CreateLabel(leftCard, "HBody", "", new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(18f, 10f), new Vector2(-18f, -42f), regularFont, 14, OrchardDispatchPalette.InkPrimary, TextAnchor.UpperLeft);
            compareTableLeftText.lineSpacing = 1.28f;

            var rightCard = CreatePanel(cols, "AlgoSummaryCard", OrchardDispatchPalette.GreenSoftBg, 12, OrchardDispatchPalette.GreenPrimary);
            CreateLabel(rightCard, "ATitle", "联合优化算法方案（全局最优）", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(18f, -38f), new Vector2(-18f, -8f), boldFont, 18, OrchardDispatchPalette.GreenPrimary, TextAnchor.MiddleLeft);
            compareTableRightText = CreateLabel(rightCard, "ABody", "", new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(18f, 10f), new Vector2(-18f, -42f), boldFont, 14, OrchardDispatchPalette.InkPrimary, TextAnchor.UpperLeft);
            compareTableRightText.lineSpacing = 1.28f;

            // 中部：发车顺序与准时率时间轴色块对比条（借鉴队友 05/06 甘特对比条）
            var tlCard = CreatePanel(pad, "TimelineCompareCard", OrchardDispatchPalette.CardSubtleBg, 12, OrchardDispatchPalette.CardBorder);
            tlCard.anchorMin = new Vector2(0f, 1f);
            tlCard.anchorMax = new Vector2(1f, 1f);
            tlCard.pivot = new Vector2(0.5f, 1f);
            tlCard.anchoredPosition = new Vector2(0f, -352f);
            tlCard.sizeDelta = new Vector2(0f, 176f);

            var tlPad = CreatePaddedContainer(tlCard, "Inner", 16f);
            CreateLabel(tlPad, "TlTitle", "发车顺序与准时率时间轴对比（色块宽度按装箱量比例，红色表示晚点）",
                new Vector2(0f, 1f), new Vector2(0.72f, 1f), new Vector2(0f, -24f), Vector2.zero,
                boldFont, 14, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);
            CreateLabel(tlPad, "TlLegend", "■ 一号车   ■ 二号车   ■ 晚点预警",
                new Vector2(0.70f, 1f), new Vector2(1f, 1f), new Vector2(0f, -24f), Vector2.zero,
                boldFont, 13, OrchardDispatchPalette.InkSecondary, TextAnchor.MiddleRight);

            BuildTimelineTrackRow(tlPad, "HumanTrack", -36f, "人工方案", out compareHumanTrackRoot, out compareHumanTrackSummaryText);
            BuildTimelineTrackRow(tlPad, "AlgoTrack", -96f, "联合优化算法", out compareAlgoTrackRoot, out compareAlgoTrackSummaryText);

            // 优化亮点诊断
            var insightBox = CreatePanel(pad, "InsightBox", OrchardDispatchPalette.OrangeSoftBg, 12, OrchardDispatchPalette.OrangePrimary);
            insightBox.anchorMin = new Vector2(0f, 0f);
            insightBox.anchorMax = new Vector2(1f, 0f);
            insightBox.pivot = new Vector2(0.5f, 0f);
            insightBox.anchoredPosition = new Vector2(0f, 64f);
            insightBox.sizeDelta = new Vector2(0f, 92f);
            compareInsightsText = CreateLabel(insightBox, "InsightTxt", "", Vector2.zero, Vector2.one,
                new Vector2(18f, 8f), new Vector2(-18f, -8f), regularFont, 14, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);
            compareInsightsText.horizontalOverflow = HorizontalWrapMode.Wrap;
            compareInsightsText.lineSpacing = 1.25f;

            // 底部按钮行
            var btnRow = new GameObject("BtnRow", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            btnRow.SetParent(pad, false);
            btnRow.anchorMin = new Vector2(0f, 0f);
            btnRow.anchorMax = new Vector2(1f, 0f);
            btnRow.pivot = new Vector2(0.5f, 0f);
            btnRow.anchoredPosition = Vector2.zero;
            btnRow.sizeDelta = new Vector2(0f, 50f);
            var bhlg = btnRow.GetComponent<HorizontalLayoutGroup>();
            bhlg.spacing = 14f;
            bhlg.childAlignment = TextAnchor.MiddleCenter;
            bhlg.childControlWidth = true;
            bhlg.childControlHeight = true;
            bhlg.childForceExpandWidth = true;
            bhlg.childForceExpandHeight = true;

            if (dispatchBridge.HasDispatchScene)
            {
                CreateActionButton(btnRow, "InspectMapBtn", "确认方案 · 3D 实景发车 →", 250f, 50f,
                    OrchardDispatchPalette.GreenPrimary, Color.white, null,
                    () => { PlayClickSfx(); ShowCompareModal(false); Start3DDispatchShow(useOptimalPlan: true); });
            }
            else
            {
                CreateActionButton(btnRow, "InspectMapBtn", "查看算法路线地图", 200f, 50f,
                    OrchardDispatchPalette.GreenPrimary, Color.white, null,
                    () => { PlayClickSfx(); ShowCompareModal(false); SetViewMode(true); });
            }

            CreateActionButton(btnRow, "BruiseFromCompareBtn", "触发突发：运输碰伤重算", 220f, 50f,
                OrchardDispatchPalette.AmberSoftBg, OrchardDispatchPalette.AmberWarn, OrchardDispatchPalette.AmberWarn,
                () => { ShowCompareModal(false); TriggerTransitBruiseEvent(); });

            CreateActionButton(btnRow, "EditAgainBtn", "返回修改人工方案", 190f, 50f,
                OrchardDispatchPalette.CardBg, OrchardDispatchPalette.InkPrimary, OrchardDispatchPalette.CardBorder,
                () => { PlayClickSfx(); ShowCompareModal(false); SetViewMode(false); });
        }

        private void BuildComputeProgressModal(RectTransform root)
        {
            var overlay = CreatePanel(root, "ComputeProgressModal", OrchardDispatchPalette.OverlayDim, 0, null);
            StretchFull(overlay);
            computeModal = overlay.gameObject;

            var dialog = CreateCard(overlay, "Dialog");
            dialog.anchorMin = new Vector2(0.5f, 0.5f);
            dialog.anchorMax = new Vector2(0.5f, 0.5f);
            dialog.pivot = new Vector2(0.5f, 0.5f);
            dialog.sizeDelta = new Vector2(620f, 360f);

            var pad = CreatePaddedContainer(dialog, "Inner", 28f);

            // 顶部：三个脉冲圆点 + 标题 + 百分比
            Color32[] dotColors =
            {
                OrchardDispatchPalette.GreenPrimary,
                OrchardDispatchPalette.GradeBColor,
                OrchardDispatchPalette.OrangePrimary
            };
            for (int i = 0; i < 3; i++)
            {
                var dotGo = new GameObject($"PulseDot_{i}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                dotGo.transform.SetParent(pad, false);
                var dotRt = dotGo.GetComponent<RectTransform>();
                dotRt.anchorMin = new Vector2(0f, 1f);
                dotRt.anchorMax = new Vector2(0f, 1f);
                dotRt.pivot = new Vector2(0.5f, 0.5f);
                dotRt.anchoredPosition = new Vector2(10f + i * 20f, -20f);
                dotRt.sizeDelta = new Vector2(12f, 12f);
                var dotImg = dotGo.GetComponent<UnityEngine.UI.Image>();
                dotImg.sprite = OrchardUiSprites.GetCircle();
                dotImg.color = dotColors[i];
                dotImg.raycastTarget = false;
                computePulseDots[i] = dotRt;
            }

            computeStageTitleText = CreateLabel(pad, "StageTitle", "正在执行智能联合统筹求解…",
                new Vector2(0f, 1f), new Vector2(0.82f, 1f), new Vector2(72f, -38f), new Vector2(0f, -2f),
                boldFont, 22, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);

            computePercentText = CreateLabel(pad, "PercentTxt", "0%",
                new Vector2(0.82f, 1f), new Vector2(1f, 1f), new Vector2(0f, -38f), new Vector2(0f, -2f),
                boldFont, 22, OrchardDispatchPalette.GreenPrimary, TextAnchor.MiddleRight);

            // 圆角进度条
            var track = CreatePanel(pad, "ProgressTrack", OrchardDispatchPalette.TrackBg, 7, null);
            track.anchorMin = new Vector2(0f, 1f);
            track.anchorMax = new Vector2(1f, 1f);
            track.pivot = new Vector2(0.5f, 1f);
            track.anchoredPosition = new Vector2(0f, -54f);
            track.sizeDelta = new Vector2(0f, 14f);

            var fill = CreatePanel(track, "Fill", OrchardDispatchPalette.GreenPrimary, 7, null);
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            computeProgressFill = fill.GetComponent<UnityEngine.UI.Image>();

            // 三阶段求解说明
            string[] stepDefaults =
            {
                "○ 1. 解析 A/B/C 分级库存与 4 家商户渠道准入约束",
                "○ 2. 构建 11 节点整数最小费用流与双车路径时间窗模型",
                "○ 3. 枚举 81 组双车分区方案并锁定全局最大净收益"
            };
            for (int i = 0; i < 3; i++)
            {
                float yTop = -88f - i * 44f;
                computeStepTexts[i] = CreateLabel(pad, $"Step_{i}", stepDefaults[i],
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(4f, yTop - 34f), new Vector2(-4f, yTop),
                    regularFont, 15, OrchardDispatchPalette.InkMuted, TextAnchor.MiddleLeft);
            }

            // 底部实时搜索最优净收益卡片
            var liveCard = CreatePanel(pad, "LiveProfitBox", OrchardDispatchPalette.CardSubtleBg, 10, OrchardDispatchPalette.CardBorder);
            liveCard.anchorMin = new Vector2(0f, 0f);
            liveCard.anchorMax = new Vector2(1f, 0f);
            liveCard.pivot = new Vector2(0.5f, 0f);
            liveCard.anchoredPosition = Vector2.zero;
            liveCard.sizeDelta = new Vector2(0f, 54f);

            computeLiveProfitText = CreateLabel(liveCard, "LiveProfitTxt", "当前搜索最优净收益：¥0.00",
                Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-18f, 0f),
                boldFont, 17, OrchardDispatchPalette.GreenPrimary, TextAnchor.MiddleCenter);

            computeModal.SetActive(false);
        }

        private void BuildDispatchCinematicsHud(RectTransform root)
        {
            var hud = new GameObject("DispatchCinematicsHud", typeof(RectTransform)).GetComponent<RectTransform>();
            hud.SetParent(root, false);
            StretchFull(hud);
            dispatchHudObj = hud.gameObject;

            // 左上角轻量化悬浮状态卡
            var topCard = CreatePanel(hud, "DispatchStatusCard", new Color32(255, 255, 255, 236), 14, OrchardDispatchPalette.CardBorder);
            topCard.anchorMin = new Vector2(0f, 1f);
            topCard.anchorMax = new Vector2(0f, 1f);
            topCard.pivot = new Vector2(0f, 1f);
            topCard.anchoredPosition = new Vector2(28f, -24f);
            topCard.sizeDelta = new Vector2(460f, 118f);

            var topPad = CreatePaddedContainer(topCard, "Inner", 18f);
            CreateLabel(topPad, "Eyebrow", "第二关 · 3D 实景发运演出",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -22f), Vector2.zero,
                boldFont, 14, OrchardDispatchPalette.GreenPrimary, TextAnchor.MiddleLeft);

            dispatchHudSummaryText = CreateLabel(topPad, "Summary", "",
                new Vector2(0f, 0.34f), new Vector2(1f, 0.72f), Vector2.zero, Vector2.zero,
                boldFont, 16, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);

            dispatchHudPhaseText = CreateLabel(topPad, "Phase", "1/3  智能分选中心码垛与托盘汇集…",
                new Vector2(0f, 0f), new Vector2(1f, 0.34f), Vector2.zero, Vector2.zero,
                regularFont, 14, OrchardDispatchPalette.InkSecondary, TextAnchor.MiddleLeft);

            // 底部精简进度与跳过控制条
            var botBar = CreatePanel(hud, "DispatchBottomBar", new Color32(255, 255, 255, 236), 14, OrchardDispatchPalette.CardBorder);
            botBar.anchorMin = new Vector2(0f, 0f);
            botBar.anchorMax = new Vector2(1f, 0f);
            botBar.pivot = new Vector2(0.5f, 0f);
            botBar.anchoredPosition = new Vector2(0f, 22f);
            botBar.sizeDelta = new Vector2(-56f, 62f);

            var track = CreatePanel(botBar, "ProgressTrack", OrchardDispatchPalette.TrackBg, 6, null);
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.offsetMin = new Vector2(22f, -6f);
            track.offsetMax = new Vector2(-430f, 6f);

            var fill = CreatePanel(track, "Fill", OrchardDispatchPalette.GreenPrimary, 6, null);
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            dispatchHudProgressFill = fill.GetComponent<UnityEngine.UI.Image>();

            dispatchHudTimeText = CreateLabel(botBar, "TimeText", "00:00 / 00:29",
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-416f, 0f), new Vector2(-296f, 0f),
                boldFont, 15, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleCenter);

            var speedBtn = CreateActionButtonAnchored(botBar, "SpeedToggleBtn", "2× 加速",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-286f, -20f), new Vector2(-178f, 20f),
                OrchardDispatchPalette.CardSubtleBg, OrchardDispatchPalette.GreenPrimary, OrchardDispatchPalette.GreenPrimary,
                () => { PlayClickSfx(); ToggleDispatchSpeed(); });
            dispatchSpeedBtnLabel = speedBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            CreateActionButtonAnchored(botBar, "SkipDispatchBtn", "跳过 / 返回调度台",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-166f, -20f), new Vector2(-18f, 20f),
                OrchardDispatchPalette.OrangePrimary, Color.white, null,
                () => { PlayClickSfx(); Exit3DDispatchShow(completed: false); });

            dispatchHudObj.SetActive(false);
        }

        public void Start3DDispatchShow(bool useOptimalPlan)
        {
            if (useCitrusPages) { Preview(useOptimalPlan); return; }
            if (!dispatchBridge.HasDispatchScene)
            {
                ShowToast("当前场景未检测到 3D 发运组件（CitrusDispatch），请通过菜单「金橙智农 → 7」一键整合。");
                return;
            }

            isViewingAlgorithm = useOptimalPlan;
            var activeEval = useOptimalPlan ? optimalEval : manualEval;
            string planTag = useOptimalPlan ? "联合优化最优方案" : "当前人工调度方案";
            string u = activeInventory != null ? activeInventory.unitLabel : "枚";

            if (dispatchHudSummaryText && activeEval != null)
            {
                dispatchHudSummaryText.text =
                    $"{planTag}  |  装箱 {activeEval.totalAllocatedFruit} {u}  |  预计净收益 {FormatCurrency(activeEval.netProfit)}";
            }

            dispatchFastForward = false;
            if (dispatchSpeedBtnLabel) dispatchSpeedBtnLabel.text = "2× 加速";
            if (dispatchHudProgressFill) dispatchHudProgressFill.rectTransform.anchorMax = new Vector2(0f, 1f);
            if (dispatchHudTimeText) dispatchHudTimeText.text = $"00:00 / 00:{Mathf.RoundToInt(dispatchBridge.TotalSeconds):00}";

            ShowTaskCard(false);
            ShowFeeRules(false);
            ShowCompareModal(false);
            if (computeModal) computeModal.SetActive(false);
            if (dashboardRootObj) dashboardRootObj.SetActive(false);
            if (dispatchHudObj) dispatchHudObj.SetActive(true);

            isPlaying3DDispatch = true;
            dispatchBridge.StartPlayback(defaultDispatchPlaybackSpeed);
        }

        private void ToggleDispatchSpeed()
        {
            dispatchFastForward = !dispatchFastForward;
            float speed = dispatchFastForward ? defaultDispatchPlaybackSpeed * 2f : defaultDispatchPlaybackSpeed;
            dispatchBridge.SetPlaybackSpeed(speed);
            if (dispatchSpeedBtnLabel)
                dispatchSpeedBtnLabel.text = dispatchFastForward ? "恢复常速" : "2× 加速";
        }

        public void Exit3DDispatchShow(bool completed)
        {
            if (useCitrusPages) { TurnPage(isViewingAlgorithm ? 5 : 4); return; }
            isPlaying3DDispatch = false;
            dispatchBridge.StopAndReset();
            if (dispatchHudObj) dispatchHudObj.SetActive(false);
            if (dashboardRootObj) dashboardRootObj.SetActive(true);
            RefreshAllUi(immediateProfitText: false);

            if (completed)
            {
                ShowToast("✓ 3D 实景发运完成！本批脐橙已按调度方案顺利驶离分选中心。", 5f);
                onOptimizeSuccessSfx?.Invoke();
            }
        }

        private void BuildToastBanner(RectTransform root)
        {
            var toast = CreatePanel(root, "ToastBanner", OrchardDispatchPalette.DepotDark, 12, null);
            toast.anchorMin = new Vector2(0.5f, 1f);
            toast.anchorMax = new Vector2(0.5f, 1f);
            toast.pivot = new Vector2(0.5f, 1f);
            toast.anchoredPosition = new Vector2(0f, -20f);
            toast.sizeDelta = new Vector2(760f, 44f);
            toastObj = toast.gameObject;
            toastText = CreateLabel(toast, "Txt", "", Vector2.zero, Vector2.one,
                new Vector2(18f, 0f), new Vector2(-18f, 0f), boldFont, 15, Color.white, TextAnchor.MiddleCenter);
            toastObj.SetActive(false);
        }

        // =========================================================================
        // 交互逻辑与公开控制方法
        // =========================================================================

        public void ShowTaskCard(bool visible)
        {
            if (useCitrusPages) { if (visible) Mission(); else CloseSheet(); return; }
            if (!taskCardModal) return;
            if (visible && taskCardInventorySummaryText != null)
            {
                string u = activeInventory.unitLabel;
                taskCardInventorySummaryText.text =
                    $"当前入库批次（{activeInventory.sourceLabel}）：\n" +
                    $"精品果 A：{activeInventory.countA} {u}    |    普通果 B：{activeInventory.countB} {u}    |    加工果 C：{activeInventory.countC} {u}    |    不合格剔除 D：{activeInventory.countD} {u}";
            }
            taskCardModal.SetActive(visible);

            // 有 3D 实景时，开局任务卡直接浮在真实分选工厂画面上（对齐 01/06「装箱交接」）
            if (dispatchBridge.HasDispatchScene && dashboardRootObj && !isPlaying3DDispatch)
            {
                dashboardRootObj.SetActive(!visible);
            }
        }

        public void ShowFeeRules(bool visible)
        {
            if (useCitrusPages) { if (visible) Fees(); else CloseSheet(); return; }
            if (feeRulesModal) feeRulesModal.SetActive(visible);
        }

        public void ShowCompareModal(bool visible)
        {
            if (useCitrusPages) { if (visible) SubmitAndCompare(); else TurnPage(2); return; }
            if (compareModal) compareModal.SetActive(visible);
        }

        public void SetViewMode(bool algorithmMode)
        {
            if (useCitrusPages) { if (algorithmMode) SubmitAndCompare(); else TurnPage(2); return; }
            isViewingAlgorithm = algorithmMode;
            RefreshAllUi(immediateProfitText: false);
        }

        public void ResetManualPlan()
        {
            if (useCitrusPages) { SetDraft(false); return; }
            manualPlan = OrchardJointOptimizer.CreateEmptyPlan(scenario);
            isViewingAlgorithm = false;
            ReevaluateManualAndRefresh();
            ShowToast("已清空人工分配方案，可重新拖动滑块调整。");
        }

        public void FillTypicalHumanPlan()
        {
            if (useCitrusPages) { SetDraft(true); return; }
            manualPlan = OrchardJointOptimizer.CreateTypicalHumanPlan(scenario, activeInventory);
            isViewingAlgorithm = false;
            ReevaluateManualAndRefresh();
            ShowToast("已填入典型「人工经验方案」（存在精品降级与跨区绕路），点击「提交并智能统筹」即可对比利润差！");
        }

        public void SubmitAndCompare()
        {
            if (useCitrusPages) { if (CanShip) TurnPage(4); else TurnPage(2); return; }
            if (isOptimizing) return;

            manualEval = OrchardJointOptimizer.EvaluatePlan(scenario, activeInventory, manualPlan);
            optimalPlan = OrchardJointOptimizer.SolveJointOptimal(scenario, activeInventory);
            optimalEval = OrchardJointOptimizer.EvaluatePlan(scenario, activeInventory, optimalPlan);

            if (manualEval.totalAllocatedFruit == 0)
            {
                ShowToast("请先分配至少一笔订单，或点击左侧「填入人工经验方案」体验对比！");
                onAlertSfx?.Invoke();
                return;
            }

            if (manualEval.hasCapacityViolation)
            {
                ShowToast("当前人工方案存在车辆超载！请调低数量或换车后再提交对比。");
                onAlertSfx?.Invoke();
                return;
            }

            latestComparison = new ComparisonSummary
            {
                humanPlan = manualPlan.Clone(),
                humanEval = manualEval,
                optimalPlan = optimalPlan.Clone(),
                optimalEval = optimalEval
            };

            if (optimizeAnimationDuration <= 0.05f)
            {
                CompleteSubmitComparison();
                return;
            }

            PlayClickSfx();
            optimizeCoroutine = StartCoroutine(RunOptimizeAnimationCoroutine());
        }

        private IEnumerator RunOptimizeAnimationCoroutine()
        {
            isOptimizing = true;
            if (computeModal) computeModal.SetActive(true);
            if (computeStageTitleText) computeStageTitleText.text = "正在执行智能联合统筹求解…";

            float duration = Mathf.Max(0.4f, optimizeAnimationDuration);
            float elapsed = 0f;
            float startProfit = manualEval.netProfit;
            float endProfit = optimalEval.netProfit;
            float profitSpan = Mathf.Abs(endProfit - startProfit);

            string[] stepLabels =
            {
                "1. 解析 A/B/C 分级库存与 4 家商户渠道准入约束",
                "2. 构建 11 节点整数最小费用流与双车路径时间窗模型",
                "3. 枚举 81 组双车分区方案并锁定全局最大净收益"
            };
            float[] stageStarts = { 0f, 0.34f, 0.72f };
            float[] stageEnds = { 0.34f, 0.72f, 0.98f };

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 2.2f);

                if (computeProgressFill)
                    computeProgressFill.rectTransform.anchorMax = new Vector2(eased, 1f);
                if (computePercentText)
                    computePercentText.text = $"{Mathf.RoundToInt(eased * 100f)}%";

                for (int i = 0; i < computePulseDots.Length; i++)
                {
                    if (!computePulseDots[i]) continue;
                    float wave = 0.5f + 0.5f * Mathf.Sin(elapsed * 8f - i * 0.9f);
                    float scale = Mathf.Lerp(0.85f, 1.32f, wave);
                    computePulseDots[i].localScale = new Vector3(scale, scale, 1f);
                }

                for (int i = 0; i < 3; i++)
                {
                    var stepTxt = computeStepTexts[i];
                    if (!stepTxt) continue;

                    if (t >= stageEnds[i])
                    {
                        stepTxt.text = "✓ " + stepLabels[i];
                        stepTxt.color = OrchardDispatchPalette.GreenPrimary;
                        stepTxt.font = boldFont;
                    }
                    else if (t >= stageStarts[i])
                    {
                        stepTxt.text = "▸ " + stepLabels[i];
                        stepTxt.color = OrchardDispatchPalette.OrangePrimary;
                        stepTxt.font = boldFont;
                    }
                    else
                    {
                        stepTxt.text = "○ " + stepLabels[i];
                        stepTxt.color = OrchardDispatchPalette.InkMuted;
                        stepTxt.font = regularFont;
                    }
                }

                if (computeLiveProfitText)
                {
                    float baseProfit = Mathf.Lerp(startProfit, endProfit, eased);
                    float ripple = 0f;
                    if (t < 0.92f)
                    {
                        float decay = 1f - t / 0.92f;
                        float amp = Mathf.Max(4f, profitSpan * 0.045f) * decay;
                        ripple = Mathf.Sin(elapsed * 22f) * amp;
                    }
                    float displayVal = Mathf.Min(endProfit, baseProfit + ripple);
                    if (endProfit < startProfit)
                        displayVal = baseProfit + ripple;
                    computeLiveProfitText.text = $"正在迭代搜索最优净收益：{FormatCurrency(displayVal)}";
                }

                yield return null;
            }

            // 完成态定格展示 0.22s，再切换至对比结算弹窗
            if (computeProgressFill)
                computeProgressFill.rectTransform.anchorMax = new Vector2(1f, 1f);
            if (computePercentText)
                computePercentText.text = "100%";
            if (computeStageTitleText)
                computeStageTitleText.text = "✓ 全局最优联合方案已锁定！";
            for (int i = 0; i < 3; i++)
            {
                if (!computeStepTexts[i]) continue;
                computeStepTexts[i].text = "✓ " + stepLabels[i];
                computeStepTexts[i].color = OrchardDispatchPalette.GreenPrimary;
                computeStepTexts[i].font = boldFont;
            }
            for (int i = 0; i < computePulseDots.Length; i++)
            {
                if (computePulseDots[i])
                    computePulseDots[i].localScale = Vector3.one;
            }
            if (computeLiveProfitText)
                computeLiveProfitText.text = $"全局最优联合净收益：{FormatCurrency(endProfit)}";

            yield return new WaitForSecondsRealtime(0.22f);

            if (computeModal) computeModal.SetActive(false);
            isOptimizing = false;
            optimizeCoroutine = null;
            CompleteSubmitComparison();
        }

        private void CompleteSubmitComparison()
        {
            hasSubmittedComparison = true;
            PopulateCompareModal(latestComparison);
            ShowCompareModal(true);
            RefreshAllUi(immediateProfitText: false);
            onOptimizeSuccessSfx?.Invoke();
        }

        public void TriggerTransitBruiseEvent()
        {
            if (useCitrusPages) { Bruise(); return; }
            activeInventory = OrchardJointOptimizer.ApplyTransitBruiseEvent(activeInventory, out string msg);
            scenario = DispatchScenarioConfig.CreateDefault(activeInventory);
            // 自动将现有人工方案裁剪至新库存合法上限，同时立刻重新求全局最优解
            ClampPlanToInventory(manualPlan, activeInventory);
            optimalPlan = OrchardJointOptimizer.SolveJointOptimal(scenario, activeInventory);
            manualEval = OrchardJointOptimizer.EvaluatePlan(scenario, activeInventory, manualPlan);
            optimalEval = OrchardJointOptimizer.EvaluatePlan(scenario, activeInventory, optimalPlan);
            isViewingAlgorithm = true;
            RefreshAllUi(immediateProfitText: false);
            ShowToast(msg, 6f);
            onAlertSfx?.Invoke();
        }

        private void CycleMockLevel1Input()
        {
            mockLevel1PresetIndex = (mockLevel1PresetIndex + 1) % 3;
            Level1BatchResult mock;
            if (mockLevel1PresetIndex == 1)
            {
                // 模拟第一关摘了 15 颗样本并按 1:20 放大（高精品率）
                mock = OrchardLevelHandoff.SubmitSampledPickingResult(
                    sampleA: 6, sampleB: 6, sampleC: 2, sampleD: 1,
                    scaleFactor: 20, humanMisclassifiedSamples: 1);
            }
            else if (mockLevel1PresetIndex == 2)
            {
                // 模拟第一关摘了 12 颗样本，C 级很少（体现算法可能智能放弃不划算的加工厂远途停靠！）
                mock = OrchardLevelHandoff.SubmitSampledPickingResult(
                    sampleA: 4, sampleB: 6, sampleC: 1, sampleD: 1,
                    scaleFactor: 20, humanMisclassifiedSamples: 2);
            }
            else
            {
                mock = Level1BatchResult.CreateDefaultDemo();
            }

            ApplyIncomingInventory(mock, showTaskCard: false);
        }

        private void OnManualGradeAllocationChanged(int orderIndex, FruitGrade grade, int requestedValue)
        {
            if (isViewingAlgorithm)
            {
                isViewingAlgorithm = false;
            }

            int clamped = ClampAllocationForOrder(orderIndex, grade, requestedValue);
            manualPlan.assignments[orderIndex].SetAlloc(grade, clamped);

            // 若给原本“不派送”的订单分配了数量，自动为其指派当前余量更大的车辆，降低评委误操作
            if (clamped > 0 && manualPlan.assignments[orderIndex].vehicleId == 0)
            {
                int load1 = manualPlan.GetVehicleLoad(1);
                int load2 = manualPlan.GetVehicleLoad(2);
                int rem1 = scenario.vehicles[0].capacity - load1;
                int rem2 = scenario.vehicles.Count > 1 ? scenario.vehicles[1].capacity - load2 : -1;
                manualPlan.assignments[orderIndex].vehicleId = rem1 >= rem2 ? 1 : 2;
            }

            ReevaluateManualAndRefresh();
        }

        private void StepManualAllocation(int orderIndex, FruitGrade grade, int delta)
        {
            if (isViewingAlgorithm) isViewingAlgorithm = false;
            int current = manualPlan.assignments[orderIndex].GetAlloc(grade);
            OnManualGradeAllocationChanged(orderIndex, grade, current + delta);
        }

        private void FillMaxManualAllocation(int orderIndex, FruitGrade grade)
        {
            if (isViewingAlgorithm) isViewingAlgorithm = false;
            int maxPossible = ClampAllocationForOrder(orderIndex, grade, int.MaxValue);
            OnManualGradeAllocationChanged(orderIndex, grade, maxPossible);
        }

        private int ClampAllocationForOrder(int orderIndex, FruitGrade grade, int targetVal)
        {
            var ord = scenario.orders[orderIndex];
            var asg = manualPlan.assignments[orderIndex];

            int usedByOthersInGrade = manualPlan.GetUsedGrade(grade) - asg.GetAlloc(grade);
            int maxByStock = Mathf.Max(0, activeInventory.GetCount(grade) - usedByOthersInGrade);

            int usedByOtherGradesInOrder = asg.TotalAllocated - asg.GetAlloc(grade);
            int maxByDemand = Mathf.Max(0, ord.demand - usedByOtherGradesInOrder);

            int maxAllowed = Mathf.Min(maxByStock, maxByDemand);
            return Mathf.Clamp(targetVal, 0, maxAllowed);
        }

        private void CycleOrderVehicle(int orderIndex)
        {
            if (isViewingAlgorithm) isViewingAlgorithm = false;
            var asg = manualPlan.assignments[orderIndex];
            // 1 -> 2 -> 0 -> 1
            asg.vehicleId = asg.vehicleId == 1 ? 2 : (asg.vehicleId == 2 ? 0 : 1);
            ReevaluateManualAndRefresh();
        }

        private void CycleOrderStopRank(int orderIndex)
        {
            if (isViewingAlgorithm) isViewingAlgorithm = false;
            var asg = manualPlan.assignments[orderIndex];
            int maxRank = Mathf.Max(1, scenario.orders.Count);
            asg.stopOrder = (asg.stopOrder % maxRank) + 1;
            ReevaluateManualAndRefresh();
        }

        private void ClampPlanToInventory(DispatchPlan plan, Level1BatchResult inv)
        {
            if (plan == null || inv == null) return;
            for (int g = 0; g < 3; g++)
            {
                var grade = (FruitGrade)g;
                int limit = inv.GetCount(grade);
                int acc = 0;
                for (int i = 0; i < plan.assignments.Count; i++)
                {
                    int cur = plan.assignments[i].GetAlloc(grade);
                    int allow = Mathf.Max(0, limit - acc);
                    int next = Mathf.Min(cur, allow);
                    plan.assignments[i].SetAlloc(grade, next);
                    acc += next;
                }
            }
        }

        private void ReevaluateManualAndRefresh()
        {
            manualEval = OrchardJointOptimizer.EvaluatePlan(scenario, activeInventory, manualPlan);
            RefreshAllUi(immediateProfitText: false);
        }

        private void RebuildDynamicCardsAndPins()
        {
            BuildOrderCards();
            BuildMapOverlayPins();
        }

        // =========================================================================
        // 统一 UI 刷新
        // =========================================================================

        private void RefreshAllUi(bool immediateProfitText)
        {
            var activePlan = isViewingAlgorithm ? optimalPlan : manualPlan;
            var activeEval = isViewingAlgorithm ? optimalEval : manualEval;
            string u = activeInventory.unitLabel;

            // 1. 顶栏车辆参数
            if (scenario.vehicles.Count > 0 && headerVeh1Text)
                headerVeh1Text.text = $"一号车  {scenario.vehicles[0].capacity}{u} · {scenario.vehicles[0].speedKmPerHour:0} km/h";
            if (scenario.vehicles.Count > 1 && headerVeh2Text)
                headerVeh2Text.text = $"二号车  {scenario.vehicles[1].capacity}{u} · {scenario.vehicles[1].speedKmPerHour:0} km/h";

            // 2. 左栏来源与库存进度条
            if (sourceBannerText) sourceBannerText.text = activeInventory.sourceLabel;
            if (sourceBannerBg)
                sourceBannerBg.color = activeInventory.isFromLevel1
                    ? OrchardDispatchPalette.GreenSoftBg
                    : OrchardDispatchPalette.AmberSoftBg;

            if (aiRecheckNoteText)
            {
                aiRecheckNoteText.text = activeInventory.aiCorrectedCount > 0
                    ? $"第一关 AI 视觉复核已拦截 {activeInventory.aiCorrectedCount} {u} 误判果，保障高端礼盒品质。"
                    : "已就绪：可自由拖动中间订单滑块，右侧路线与净收益将实时更新。";
            }

            for (int g = 0; g < 4; g++)
            {
                var grade = (FruitGrade)g;
                int total = activeInventory.GetCount(grade);
                int used = g < 3 ? activePlan.GetUsedGrade(grade) : 0;
                int remain = Mathf.Max(0, total - used);

                if (gradeValueTexts[g])
                    gradeValueTexts[g].text = g < 3 ? $"余 {remain} / {total}{u}" : $"{total}{u}";

                if (gradeBarFills[g])
                {
                    float ratio = total > 0 ? (g < 3 ? (float)remain / total : 1f) : 0f;
                    var rt = gradeBarFills[g].rectTransform;
                    rt.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
                }

                if (gradeStatusBadges[g])
                {
                    if (g == 3) gradeStatusBadges[g].text = "剔除不售";
                    else if (total == 0) gradeStatusBadges[g].text = "无库存";
                    else if (remain == 0) gradeStatusBadges[g].text = "已配完";
                    else gradeStatusBadges[g].text = $"已分 {used}";
                }
            }

            // 车辆装载条
            RefreshVehicleBar(activeEval.GetVehicleRoute(1), veh1LoadText, veh1LoadFill, OrchardDispatchPalette.GreenPrimary, u);
            RefreshVehicleBar(activeEval.GetVehicleRoute(2), veh2LoadText, veh2LoadFill, OrchardDispatchPalette.OrangePrimary, u);

            // 3. 中栏订单卡片
            if (middleTitleText) middleTitleText.text = isViewingAlgorithm ? "算法联合派单（只读预览）" : "人工分拣与派单";
            if (middleSummaryText)
                middleSummaryText.text = $"已装箱 {activeEval.totalAllocatedFruit} {u}  ·  毛利 ¥{activeEval.grossMargin:0.00}";
            if (middleModeHintText)
            {
                middleModeHintText.text = isViewingAlgorithm
                    ? "当前正在预览「联合优化算法」的精确全局最优解，点击右下「修改人工方案」可继续手调。"
                    : "拖动滑块分配等级果并指定承运车辆与站序；右侧地图路线、运费与净收益实时联动。";
            }

            suppressSliderEvents = true;
            for (int j = 0; j < orderCardWidgets.Count && j < activePlan.assignments.Count; j++)
            {
                var w = orderCardWidgets[j];
                var ord = scenario.orders[j];
                var asg = activePlan.assignments[j];
                int qty = asg.TotalAllocated;

                if (w.allocatedBadgeText) w.allocatedBadgeText.text = $"{qty} / {ord.demand}{u}";
                if (w.allocatedBadgeBg)
                {
                    w.allocatedBadgeBg.color = qty >= ord.demand
                        ? OrchardDispatchPalette.GreenSoftBg
                        : (qty > 0 ? OrchardDispatchPalette.OrangeSoftBg : OrchardDispatchPalette.PillIdleBg);
                }

                // 车辆按钮着色
                if (w.vehicleBtnBg && w.vehicleBtnText)
                {
                    if (asg.vehicleId == 1)
                    {
                        w.vehicleBtnText.text = "一号车";
                        w.vehicleBtnBg.color = OrchardDispatchPalette.GreenSoftBg;
                        w.vehicleBtnText.color = OrchardDispatchPalette.GreenPrimary;
                    }
                    else if (asg.vehicleId == 2)
                    {
                        w.vehicleBtnText.text = "二号车";
                        w.vehicleBtnBg.color = OrchardDispatchPalette.OrangeSoftBg;
                        w.vehicleBtnText.color = OrchardDispatchPalette.OrangePrimary;
                    }
                    else
                    {
                        w.vehicleBtnText.text = "不派送";
                        w.vehicleBtnBg.color = OrchardDispatchPalette.PillIdleBg;
                        w.vehicleBtnText.color = OrchardDispatchPalette.InkSecondary;
                    }
                }

                if (w.stopOrderBtnText)
                    w.stopOrderBtnText.text = asg.vehicleId > 0 ? $"顺序 {asg.stopOrder}" : "未排序";

                w.vehicleBtn.interactable = !isViewingAlgorithm;
                w.stopOrderBtn.interactable = !isViewingAlgorithm && asg.vehicleId > 0;

                bool isPremiumOnly = ord.acceptA && !ord.acceptB && !ord.acceptC;
                for (int r = 0; r < w.gradeRows.Count; r++)
                {
                    var row = w.gradeRows[r];
                    int val = asg.GetAlloc(row.grade);
                    row.slider.maxValue = Mathf.Max(1, ord.demand);
                    row.slider.SetValueWithoutNotify(val);
                    row.slider.interactable = !isViewingAlgorithm;
                    row.minusBtn.interactable = !isViewingAlgorithm && val > 0;
                    row.plusBtn.interactable = !isViewingAlgorithm;
                    row.maxBtn.interactable = !isViewingAlgorithm;
                    row.countText.text = $"{val}{u}";

                    if (row.downgradeTagObj)
                        row.downgradeTagObj.SetActive(!isPremiumOnly && row.grade == FruitGrade.A && val > 0);
                }
            }
            suppressSliderEvents = false;

            // 4. 右栏地图 + 切换胶囊 + 时刻表
            if (toggleHumanBg && toggleHumanLabel)
            {
                toggleHumanBg.color = !isViewingAlgorithm ? OrchardDispatchPalette.GreenPrimary : Color.clear;
                toggleHumanLabel.color = !isViewingAlgorithm ? Color.white : OrchardDispatchPalette.InkPrimary;
            }
            if (toggleAlgoBg && toggleAlgoLabel)
            {
                toggleAlgoBg.color = isViewingAlgorithm ? OrchardDispatchPalette.GreenPrimary : Color.clear;
                toggleAlgoLabel.color = isViewingAlgorithm ? Color.white : OrchardDispatchPalette.InkPrimary;
            }

            if (mapGraphic) mapGraphic.SetData(scenario, activeEval);
            RefreshMapPins(activePlan, activeEval, u);
            RefreshRouteTimelines(activeEval);

            // 5. 右下实时收益卡片
            targetNetProfit = activeEval.netProfit;
            if (immediateProfitText)
            {
                displayedNetProfit = targetNetProfit;
                if (heroNetProfitText) heroNetProfitText.text = FormatCurrency(displayedNetProfit);
            }
            if (heroNetProfitText)
            {
                heroNetProfitText.color = activeEval.netProfit >= 0f
                    ? (isViewingAlgorithm ? OrchardDispatchPalette.GreenPrimary : OrchardDispatchPalette.InkPrimary)
                    : OrchardDispatchPalette.DangerRed;
            }
            if (heroProfitSubtitleText)
            {
                heroProfitSubtitleText.text = isViewingAlgorithm
                    ? "算法联合净收益（精确全局最优）"
                    : "人工联合净收益（分拣毛利 − 配送运费）";
            }

            if (heroFulfillmentText) heroFulfillmentText.text = $"{activeEval.orderFulfillmentRate * 100f:0.0}%";
            if (heroFulfillmentFill) heroFulfillmentFill.rectTransform.anchorMax = new Vector2(activeEval.orderFulfillmentRate, 1f);

            if (metricGrossMarginText) metricGrossMarginText.text = $"+¥{activeEval.grossMargin:0.00}";
            if (metricTransportCostText) metricTransportCostText.text = $"-¥{activeEval.totalTransportCost:0.00}";
            if (metricWasteText) metricWasteText.text = $"{activeEval.downgradedPremiumA} / {activeEval.unallocatedSellableFruit}{u}";

            // 告警条
            if (warningBannerObj && warningBannerText)
            {
                if (activeEval.hasCapacityViolation)
                {
                    warningBannerObj.SetActive(true);
                    warningBannerText.text = "⚠ 存在车辆超载！请调低订单数量或切换至另一辆车。";
                }
                else if (activeEval.hasUnroutedAllocation)
                {
                    warningBannerObj.SetActive(true);
                    warningBannerText.text = "⚠ 有订单已分拣但选择了「不派送」，该订单无法送达且不计入收益！";
                }
                else if (activeEval.totalLateMinutes > 0.1f)
                {
                    warningBannerObj.SetActive(true);
                    warningBannerText.text = $"⚠ 配送路径累计超时 {activeEval.totalLateMinutes:0.0} 分钟，已扣减超时罚金 ¥{activeEval.totalLateMinutes * scenario.latePenaltyPerMin:0.00}。";
                }
                else
                {
                    warningBannerObj.SetActive(false);
                }
            }

            if (secondaryActionLabel)
            {
                if (isViewingAlgorithm) secondaryActionLabel.text = "修改人工方案";
                else if (hasSubmittedComparison) secondaryActionLabel.text = "查看对比结算";
                else secondaryActionLabel.text = "预览算法路线";
            }
        }

        private void RefreshVehicleBar(VehicleRouteEvaluation route, UnityEngine.UI.Text txt, UnityEngine.UI.Image fill, Color32 normalCol, string unit)
        {
            if (route == null) return;
            float ratio = route.capacity > 0 ? Mathf.Clamp01((float)route.load / route.capacity) : 0f;
            Color32 col = route.isOverCapacity ? OrchardDispatchPalette.DangerRed : normalCol;

            if (txt)
            {
                string warn = route.isOverCapacity ? "  [超载!]" : "";
                txt.text = $"{route.vehicleName}  {route.load} / {route.capacity}{unit}{warn}";
                txt.color = col;
            }
            if (fill)
            {
                fill.color = col;
                fill.rectTransform.anchorMax = new Vector2(ratio, 1f);
            }
        }

        private void RefreshMapPins(DispatchPlan activePlan, PlanEvaluation activeEval, string u)
        {
            for (int i = 0; i < mapPinWidgets.Count && i < scenario.orders.Count; i++)
            {
                var pin = mapPinWidgets[i];
                var ord = scenario.orders[i];
                var asg = activePlan.assignments[i];
                int qty = asg.TotalAllocated;

                bool isLate = false;
                if (activeEval != null)
                {
                    for (int v = 0; v < activeEval.vehicleRoutes.Count; v++)
                    {
                        var r = activeEval.vehicleRoutes[v];
                        for (int s = 0; s < r.stops.Count; s++)
                        {
                            if (r.stops[s].orderIndex == i && r.stops[s].lateMinutes > 0.05f)
                                isLate = true;
                        }
                    }
                }

                if (qty <= 0 || asg.vehicleId <= 0)
                {
                    pin.pillBg.color = new Color32(138, 150, 143, 215);
                    pin.pillText.text = $"{ord.code} {ord.merchantName} (未派)";
                }
                else
                {
                    pin.pillBg.color = isLate
                        ? OrchardDispatchPalette.DangerRed
                        : (asg.vehicleId == 1 ? OrchardDispatchPalette.GreenPrimary : OrchardDispatchPalette.OrangePrimary);
                    string lateTag = isLate ? " 超时" : "";
                    pin.pillText.text = $"{ord.code} {ord.merchantName} {qty}{u}{lateTag}";
                }
            }
        }

        private void RefreshRouteTimelines(PlanEvaluation eval)
        {
            if (routeLine1Text) routeLine1Text.text = FormatRouteLine(eval.GetVehicleRoute(1), "1号车");
            if (routeLine2Text) routeLine2Text.text = FormatRouteLine(eval.GetVehicleRoute(2), "2号车");
        }

        private static string FormatRouteLine(VehicleRouteEvaluation r, string shortName)
        {
            if (r == null || !r.isDispatched || r.stops.Count == 0)
                return $"■ {shortName}  待命未发车（运费 ¥0.0）";

            var parts = new List<string>(r.stops.Count + 1);
            for (int i = 0; i < r.stops.Count; i++)
            {
                var s = r.stops[i];
                string clock = MerchantOrderConfig.FormatClock(s.arrivalMin);
                string late = s.lateMinutes > 0.05f ? $"(晚{s.lateMinutes:0}m)" : "";
                parts.Add($"{s.merchantName} {clock}{late}");
            }
            parts.Add($"返仓 {MerchantOrderConfig.FormatClock(r.returnTimeMin)}");

            return $"■ {shortName}  {string.Join(" › ", parts)}   |  {r.totalDistanceKm:F1}km · 运费 ¥{r.totalTransportCost:F1}";
        }

        private void PopulateCompareModal(ComparisonSummary cmp)
        {
            string u = activeInventory.unitLabel;
            float delta = cmp.NetProfitDelta;
            float pct = Mathf.Abs(cmp.humanEval.netProfit) > 1f
                ? (delta / Mathf.Abs(cmp.humanEval.netProfit)) * 100f
                : 0f;

            if (delta > 0.5f)
            {
                compareHeroDeltaText.text = $"智能统筹多赚 +{FormatCurrency(delta)}（提升 {pct:F1}%）";
                compareHeroDeltaText.color = OrchardDispatchPalette.GreenPrimary;
            }
            else if (delta < -0.5f)
            {
                compareHeroDeltaText.text = $"您的方案超出基准 {FormatCurrency(-delta)}";
                compareHeroDeltaText.color = OrchardDispatchPalette.GreenPrimary;
            }
            else
            {
                compareHeroDeltaText.text = "太强了！您的人工方案已达到全局数学最优解！";
                compareHeroDeltaText.color = OrchardDispatchPalette.GreenPrimary;
            }

            compareHeroSubText.text =
                $"同批次库存（A={activeInventory.countA}, B={activeInventory.countB}, C={activeInventory.countC} {u}）· 分拣分配与双车路径联合最优求解";

            compareTableLeftText.text =
                $"• 联合净收益：  {FormatCurrency(cmp.humanEval.netProfit)}\n" +
                $"• 分拣销售毛利：+¥{cmp.humanEval.grossMargin:0.00}\n" +
                $"• 配送运输成本：-¥{cmp.humanEval.totalTransportCost:0.00}（{cmp.humanEval.totalDistanceKm:F1} km）\n" +
                $"• 订单满足率：  {cmp.humanEval.orderFulfillmentRate * 100f:F1}%\n" +
                $"• 精品果 A 降级：{cmp.humanEval.downgradedPremiumA} {u}\n" +
                $"• 未售可售果：  {cmp.humanEval.unallocatedSellableFruit} {u}";

            compareTableRightText.text =
                $"• 联合净收益：  {FormatCurrency(cmp.optimalEval.netProfit)}\n" +
                $"• 分拣销售毛利：+¥{cmp.optimalEval.grossMargin:0.00}\n" +
                $"• 配送运输成本：-¥{cmp.optimalEval.totalTransportCost:0.00}（{cmp.optimalEval.totalDistanceKm:F1} km）\n" +
                $"• 订单满足率：  {cmp.optimalEval.orderFulfillmentRate * 100f:F1}%\n" +
                $"• 精品果 A 降级：{cmp.optimalEval.downgradedPremiumA} {u}\n" +
                $"• 未售可售果：  {cmp.optimalEval.unallocatedSellableFruit} {u}";

            var notes = new List<string>();
            float marginGain = cmp.optimalEval.grossMargin - cmp.humanEval.grossMargin;
            if (marginGain > 0.5f)
                notes.Add($"✓ 分拣增收 +¥{marginGain:0.00}：算法优先将高价值 A 级精品果锁向西园礼盒坊，避免低价渠道吞噬好果。");
            if (cmp.DowngradeReduced > 0)
                notes.Add($"✓ 减少精品果降级使用 {cmp.DowngradeReduced} {u}，最大限度保留秭归脐橙溢价。");
            if (cmp.TransportCostSaved > 0.5f)
                notes.Add($"✓ 配送降本 ¥{cmp.TransportCostSaved:0.00}：双车按地理片区（东南/西北）与收货时间窗协同派单，缩短里程 {Mathf.Max(0f, cmp.humanEval.totalDistanceKm - cmp.optimalEval.totalDistanceKm):F1} km。");
            if (notes.Count == 0)
                notes.Add("✓ 您的人工分拣结构与双车分区路径已高度接近运筹优化全局最优解，不妨点击下方「触发突发：运输碰伤重算」体验动态决策！");

            compareInsightsText.text = string.Join("\n", notes);

            PopulateTimelineTrack(cmp.humanEval, compareHumanTrackRoot, compareHumanTrackSummaryText);
            PopulateTimelineTrack(cmp.optimalEval, compareAlgoTrackRoot, compareAlgoTrackSummaryText);
        }

        private void BuildTimelineTrackRow(
            RectTransform parent, string name, float yTop, string rowLabel,
            out RectTransform barContainer, out UnityEngine.UI.Text statusText)
        {
            var row = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(parent, false);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, yTop);
            row.sizeDelta = new Vector2(0f, 50f);

            CreateLabel(row, "RowLabel", rowLabel,
                new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(124f, 0f),
                boldFont, 15, OrchardDispatchPalette.InkPrimary, TextAnchor.MiddleLeft);

            barContainer = new GameObject("Bars", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            barContainer.SetParent(row, false);
            barContainer.anchorMin = new Vector2(0f, 0f);
            barContainer.anchorMax = new Vector2(1f, 1f);
            barContainer.offsetMin = new Vector2(130f, 2f);
            barContainer.offsetMax = new Vector2(-196f, -2f);

            var hlg = barContainer.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            statusText = CreateLabel(row, "Status", "",
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-188f, 0f), Vector2.zero,
                boldFont, 14, OrchardDispatchPalette.InkSecondary, TextAnchor.MiddleRight);
        }

        private void PopulateTimelineTrack(PlanEvaluation eval, RectTransform container, UnityEngine.UI.Text summaryText)
        {
            if (!container || eval == null) return;
            for (int i = container.childCount - 1; i >= 0; i--)
                Destroy(container.GetChild(i).gameObject);

            int totalStops = 0;
            int onTimeStops = 0;

            for (int v = 0; v < eval.vehicleRoutes.Count; v++)
            {
                var route = eval.vehicleRoutes[v];
                if (!route.isDispatched) continue;

                for (int s = 0; s < route.stops.Count; s++)
                {
                    var stop = route.stops[s];
                    totalStops++;
                    bool isLate = stop.lateMinutes > 0.05f;
                    if (!isLate) onTimeStops++;

                    Color32 blockCol = isLate
                        ? OrchardDispatchPalette.DangerRed
                        : (route.vehicleId == 1 ? OrchardDispatchPalette.GreenPrimary : OrchardDispatchPalette.OrangePrimary);

                    var block = CreatePanel(container, $"Stop_{route.vehicleId}_{stop.orderIndex}", blockCol, 9, null);
                    var le = block.gameObject.AddComponent<LayoutElement>();
                    le.flexibleWidth = Mathf.Max(1f, stop.quantity);
                    le.minWidth = 86f;

                    string shortName = ShortenMerchantName(stop.merchantName);
                    string line2 = isLate ? $"晚 {stop.lateMinutes:F0}分" : "准时送达";
                    var lbl = CreateLabel(block, "Txt",
                        $"{shortName}  {MerchantOrderConfig.FormatClock(stop.arrivalMin)}\n{line2}",
                        Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f),
                        boldFont, 13, Color.white, TextAnchor.MiddleCenter);
                    lbl.lineSpacing = 1.1f;
                }
            }

            if (totalStops == 0)
            {
                var empty = CreatePanel(container, "Empty", OrchardDispatchPalette.TrackBg, 8, null);
                CreateLabel(empty, "Txt", "暂无已发车订单", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    regularFont, 13, OrchardDispatchPalette.InkMuted, TextAnchor.MiddleCenter);
            }

            if (summaryText)
            {
                bool allOk = totalStops > 0 && onTimeStops == totalStops;
                summaryText.color = allOk ? OrchardDispatchPalette.GreenPrimary : OrchardDispatchPalette.DangerRed;
                summaryText.text = $"准时 {onTimeStops}/{totalStops} · 晚点 {eval.totalLateMinutes:F0}m";
            }
        }

        private static string ShortenMerchantName(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return "";
            if (fullName.Contains("西园")) return "西园礼盒";
            if (fullName.Contains("东湖")) return "东湖商超";
            if (fullName.Contains("北街")) return "北街集市";
            if (fullName.Contains("南苑")) return "南苑加工";
            return fullName.Length > 4 ? fullName.Substring(0, 4) : fullName;
        }

        private void ShowToast(string msg, float duration = 3.5f)
        {
            if (!toastObj || !toastText) return;
            toastText.text = msg;
            toastObj.SetActive(true);
            toastTimer = duration;
        }

        private void PlayClickSfx()
        {
            onButtonClickSfx?.Invoke();
        }

        private static string FormatCurrency(float value)
        {
            return value >= 0f ? $"¥{value:0.00}" : $"-¥{Mathf.Abs(value):0.00}";
        }

        // =========================================================================
        // 轻量 uGUI 构建辅助函数（统一圆角、描边、可读性与悬停反馈）
        // =========================================================================

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static RectTransform CreatePaddedContainer(RectTransform parent, string name, float pad)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
            return rt;
        }

        private static RectTransform CreateCard(RectTransform parent, string name)
        {
            var card = CreatePanel(parent, name, OrchardDispatchPalette.CardBg, 16, OrchardDispatchPalette.CardBorder);
            return card;
        }

        private static RectTransform CreatePanel(RectTransform parent, string name, Color32 bgColor, int radiusPx, Color32? borderColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = bgColor;
            img.raycastTarget = false;
            if (radiusPx > 0)
            {
                img.sprite = OrchardUiSprites.GetRoundedRect(radiusPx);
                img.type = UnityEngine.UI.Image.Type.Sliced;
            }

            if (borderColor.HasValue && radiusPx > 0)
            {
                var borderGo = new GameObject("Border", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                borderGo.transform.SetParent(rt, false);
                var brt = borderGo.GetComponent<RectTransform>();
                StretchFull(brt);
                var bimg = borderGo.GetComponent<UnityEngine.UI.Image>();
                bimg.sprite = OrchardUiSprites.GetRoundedBorder(radiusPx, 1);
                bimg.type = UnityEngine.UI.Image.Type.Sliced;
                bimg.color = borderColor.Value;
                bimg.raycastTarget = false;
            }

            return rt;
        }

        private static UnityEngine.UI.Text CreateLabel(
            RectTransform parent, string name, string content,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax,
            Font font, int fontSize, Color32 color, TextAnchor alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var txt = go.GetComponent<UnityEngine.UI.Text>();
            txt.text = content;
            txt.font = font;
            txt.fontSize = Mathf.Max(14, fontSize);
            txt.color = color;
            txt.alignment = alignment;
            txt.raycastTarget = false;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        private UnityEngine.UI.Button CreateActionButton(
            RectTransform parent, string name, string label, float width, float height,
            Color32 bgColor, Color32 textColor, Color32? borderColor, UnityAction onClick)
        {
            var rt = CreatePanel(parent, name, bgColor, 10, borderColor);
            rt.sizeDelta = new Vector2(width, height);
            return WireButton(rt, label, textColor, onClick);
        }

        private UnityEngine.UI.Button CreateActionButtonAnchored(
            RectTransform parent, string name, string label,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax,
            Color32 bgColor, Color32 textColor, Color32? borderColor, UnityAction onClick)
        {
            var rt = CreatePanel(parent, name, bgColor, 9, borderColor);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return WireButton(rt, label, textColor, onClick);
        }

        private UnityEngine.UI.Button WireButton(RectTransform rt, string label, Color32 textColor, UnityAction onClick)
        {
            var img = rt.GetComponent<UnityEngine.UI.Image>();
            img.raycastTarget = true;

            var btn = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.94f, 0.96f, 0.94f, 1f);
            colors.pressedColor = new Color(0.86f, 0.90f, 0.87f, 1f);
            colors.disabledColor = new Color(0.85f, 0.85f, 0.85f, 0.55f);
            colors.fadeDuration = 0.12f;
            btn.colors = colors;

            if (onClick != null)
                btn.onClick.AddListener(onClick);

            CreateLabel(rt, "Label", label, Vector2.zero, Vector2.one,
                new Vector2(6f, 0f), new Vector2(-6f, 0f), boldFont, 14, textColor, TextAnchor.MiddleCenter);
            return btn;
        }

        private UnityEngine.UI.Slider CreateStyledSlider(
            RectTransform parent, string name, float leftInset, float rightInset,
            Color32 fillColor, out UnityEngine.UI.Image fillImg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Slider));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.offsetMin = new Vector2(leftInset, -13f);
            rt.offsetMax = new Vector2(rightInset, 13f);

            // 背景轨道
            var bg = CreatePanel(rt, "Background", OrchardDispatchPalette.TrackBg, 5, null);
            bg.anchorMin = new Vector2(0f, 0.5f);
            bg.anchorMax = new Vector2(1f, 0.5f);
            bg.offsetMin = new Vector2(0f, -4f);
            bg.offsetMax = new Vector2(0f, 4f);

            // 填充区域
            var fillArea = new GameObject("FillArea", typeof(RectTransform)).GetComponent<RectTransform>();
            fillArea.SetParent(rt, false);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.offsetMin = new Vector2(0f, -4f);
            fillArea.offsetMax = new Vector2(0f, 4f);

            var fill = CreatePanel(fillArea, "Fill", fillColor, 5, null);
            StretchFull(fill);
            fillImg = fill.GetComponent<UnityEngine.UI.Image>();

            // 滑块手柄区域
            var handleArea = new GameObject("HandleSlideArea", typeof(RectTransform)).GetComponent<RectTransform>();
            handleArea.SetParent(rt, false);
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.offsetMin = new Vector2(8f, 0f);
            handleArea.offsetMax = new Vector2(-8f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            handleGo.transform.SetParent(handleArea, false);
            var handleRt = handleGo.GetComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(20f, 20f);
            var handleImg = handleGo.GetComponent<UnityEngine.UI.Image>();
            handleImg.sprite = OrchardUiSprites.GetCircle();
            handleImg.color = Color.white;
            handleImg.raycastTarget = true;

            var handleInner = new GameObject("Dot", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            handleInner.transform.SetParent(handleRt, false);
            var hiRt = handleInner.GetComponent<RectTransform>();
            hiRt.anchorMin = new Vector2(0.5f, 0.5f);
            hiRt.anchorMax = new Vector2(0.5f, 0.5f);
            hiRt.sizeDelta = new Vector2(12f, 12f);
            var hiImg = handleInner.GetComponent<UnityEngine.UI.Image>();
            hiImg.sprite = OrchardUiSprites.GetCircle();
            hiImg.color = fillColor;
            hiImg.raycastTarget = false;

            var slider = go.GetComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImg;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            return slider;
        }
    }
}
