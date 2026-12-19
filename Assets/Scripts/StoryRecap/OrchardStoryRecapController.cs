using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace JinChengZhiNong.Story
{
    /// <summary>
    /// Subtle hover glow and gentle idle pulse for the Start Screen "进入体验 →" button.
    /// </summary>
    public sealed class OrchardStartButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Image glowImage;
        private bool hovered;

        public void Bind(Image targetGlow)
        {
            glowImage = targetGlow;
        }

        public void OnPointerEnter(PointerEventData eventData) => hovered = true;
        public void OnPointerExit(PointerEventData eventData) => hovered = false;

        private void Update()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.0f);
            float targetScale = hovered ? 1.035f : (1.0f + pulse * 0.012f);
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * targetScale, Time.unscaledDeltaTime * 10f);

            if (glowImage)
            {
                float targetAlpha = hovered ? 0.92f : (0.18f + pulse * 0.24f);
                var c = glowImage.color;
                c.a = Mathf.Lerp(c.a, targetAlpha, Time.unscaledDeltaTime * 10f);
                glowImage.color = c;
            }
        }
    }

    /// <summary>
    /// Smooth hover scale feedback for circular nav arrows and CTA buttons.
    /// </summary>
    public sealed class OrchardHoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Button button;
        private bool hovered;

        private void Awake() => button = GetComponent<Button>();
        public void OnPointerEnter(PointerEventData eventData) => hovered = true;
        public void OnPointerExit(PointerEventData eventData) => hovered = false;

        private void Update()
        {
            bool active = hovered && (!button || button.interactable);
            float s = active ? 1.09f : 1.0f;
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * s, Time.unscaledDeltaTime * 12f);
        }
    }

    /// <summary>
    /// Smooth MP4 playback into RenderTexture with instant JPG poster fallback.
    /// </summary>
    public sealed class OrchardVideoSurface : MonoBehaviour
    {
        private RawImage screen;
        private RenderTexture output;
        private VideoPlayer player;
        private Texture fallbackPoster;
        private bool swapped;

        public bool IsPlayingVideo => swapped && screen && screen.texture == output && player && player.frame >= 0;

        public void Initialize(RawImage targetScreen, bool enableAudio)
        {
            screen = targetScreen;
            output = new RenderTexture(1344, 768, 0, RenderTextureFormat.ARGB32)
            {
                name = "OrchardPrologueVideoRT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            output.Create();

            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.waitForFirstFrame = true;
            player.isLooping = true;
            player.audioOutputMode = enableAudio ? VideoAudioOutputMode.Direct : VideoAudioOutputMode.None;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = output;
            player.prepareCompleted += OnPrepared;
            player.errorReceived += OnError;
        }

        public void PlayClip(string mp4Path, Texture2D poster)
        {
            fallbackPoster = poster;
            swapped = false;
            if (screen && fallbackPoster) screen.texture = fallbackPoster;
            if (!player || string.IsNullOrEmpty(mp4Path) || !File.Exists(mp4Path))
            {
                Debug.LogWarning($"[OrchardPrologue] Video file missing: {mp4Path}");
                return;
            }

            player.Stop();
            player.url = new Uri(mp4Path).AbsoluteUri;
            player.Prepare();
        }

        private void OnPrepared(VideoPlayer source)
        {
            if (player) player.Play();
        }

        private void OnError(VideoPlayer source, string message)
        {
            Debug.LogWarning("[OrchardPrologue] VideoPlayer error: " + message);
            swapped = false;
            if (screen && fallbackPoster) screen.texture = fallbackPoster;
        }

        private void Update()
        {
            if (!swapped && player && player.isPrepared && player.frame >= 0 && screen && output)
            {
                screen.texture = output;
                swapped = true;
            }
        }

        public void Release()
        {
            swapped = false;
            if (screen && fallbackPoster) screen.texture = fallbackPoster;
            if (player)
            {
                player.prepareCompleted -= OnPrepared;
                player.errorReceived -= OnError;
                player.Stop();
                Destroy(player);
                player = null;
            }
            if (output)
            {
                output.Release();
                Destroy(output);
                output = null;
            }
        }

        private void OnDestroy() => Release();
    }

    /// <summary>
    /// 金橙智农 · 完整入口控制器：
    /// 阶段 1：启动首页（Codex「金橙智农」高清概念页 + 悬停发光「进入体验 →」按钮）
    /// 阶段 2：三幕嵌入视频前情提要（H.264 视频 + 圆角遮罩 + 外层清晰翻页箭头 + 暖橙磨砂叙事卡片）
    /// 阶段 3：点击「立即体验 »」或「跳过剧情 »」直接切入 3D 秭归果园场景（Assets/ZiguiOrchard/Entrance.unity）
    /// </summary>
    public sealed class OrchardStoryRecapController : MonoBehaviour
    {
        [Serializable]
        public struct StoryActData
        {
            public string VideoTag;
            public string EyebrowLabel;
            [TextArea(3, 5)] public string BodyText;
            public string ClipBaseName;
        }

        private const string DefaultOrchardScenePath = "Assets/ZiguiOrchard/Entrance.unity";

        [Header("流程衔接设置")]
        [Tooltip("是否先显示「金橙智农」启动首页（点“进入体验 →”再进入三幕前情提要）")]
        public bool showStartScreenFirst = true;

        [Tooltip("点击“跳过剧情”或第三幕“立即体验 »”后直接进入的 3D 场景名（默认 Entrance）")]
        public string nextSceneName = "Entrance";

        [Tooltip("播放 MP4 视频时是否开启视频自带音频")]
        public bool playVideoAudio = true;

        [Tooltip("启用键盘快捷键（首页 Space/Enter 进入；前情提要 ←/→/Space/Enter 翻幕、Esc 跳过）")]
        public bool enableKeyboardNavigation = true;

        [Header("三幕剧情配置")]
        public StoryActData[] acts = new[]
        {
            new StoryActData
            {
                VideoTag = "第一幕 · 01 / 03",
                EyebrowLabel = "第一幕  ·  SCENE 01",
                BodyText = "满山金橙熟透，\n老果园却连年不景气。\n人工采摘耗时慢、分级易出错，\n捧着亏损账本，陈伯伯愁白了头。",
                ClipBaseName = "StoryShot1"
            },
            new StoryActData
            {
                VideoTag = "第二幕 · 02 / 03",
                EyebrowLabel = "第二幕  ·  SCENE 02",
                BodyText = "毕业返乡的我，\n带着智慧农业方案前来进言。\n可陈伯伯固守三十年老经验，\n根本不信屏幕里的算法能带来更高收益。",
                ClipBaseName = "StoryShot2"
            },
            new StoryActData
            {
                VideoTag = "第三幕 · 03 / 03",
                EyebrowLabel = "第三幕  ·  SCENE 03",
                BodyText = "既然说服不了老把式，\n便用真实收益来说话。\n我召集同窗连夜架起智能采摘设备，\n传统人工与智慧农业，果园正式开比！",
                ClipBaseName = "StoryShot3"
            }
        };

        public event Action OnPrologueCompleted;
        public int CurrentActIndex => currentActIndex;

        private CanvasGroup rootGroup;
        private CanvasGroup startScreenGroup;
        private CanvasGroup prologueGroup;
        private CanvasGroup rightFadeGroup;
        private OrchardVideoSurface videoSurface;
        private Button startEnterButton;
        private Button prevButton;
        private Button nextButton;
        private Button skipButton;
        private Button startStageButton;
        private Image prevButtonImage;
        private Sprite prevEnabledSprite;
        private Sprite prevDisabledSprite;
        private Text videoTagText;
        private Text eyebrowText;
        private Text bodyText;
        private RectTransform[] progressDots;
        private Image[] progressDotImages;

        private readonly List<Texture2D> loadedTextures = new List<Texture2D>();
        private readonly List<Sprite> loadedSprites = new List<Sprite>();
        private Texture2D[] posterTextures;
        private Coroutine fadeRoutine;
        private int currentActIndex;
        private bool inStartScreen;
        private bool transitioning;
        private bool finished;

        private static readonly Color32 InkDarkBrown = new Color32(54, 28, 10, 255);
        private static readonly Color32 OrangeActive = new Color32(234, 106, 18, 255);
        private static readonly Color32 OrangeDotIdle = new Color32(186, 112, 46, 95);

        private void Start()
        {
            EnsureCameraAndEventSystem();
            BuildFullUI();

            if (showStartScreenFirst && startScreenGroup != null)
            {
                inStartScreen = true;
                startScreenGroup.gameObject.SetActive(true);
                startScreenGroup.alpha = 1f;
                startScreenGroup.interactable = true;
                startScreenGroup.blocksRaycasts = true;

                prologueGroup.gameObject.SetActive(false);
                prologueGroup.alpha = 0f;
            }
            else
            {
                inStartScreen = false;
                if (startScreenGroup) startScreenGroup.gameObject.SetActive(false);
                prologueGroup.gameObject.SetActive(true);
                prologueGroup.alpha = 1f;
                PlayAct(0, false);
            }
        }

        private void Update()
        {
            if (!enableKeyboardNavigation || finished || transitioning) return;

            bool goNext = false;
            bool goPrev = false;
            bool goSkip = false;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                goNext = kb.rightArrowKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame;
                goPrev = kb.leftArrowKey.wasPressedThisFrame;
                goSkip = kb.escapeKey.wasPressedThisFrame;
            }
#else
            goNext = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
            goPrev = Input.GetKeyDown(KeyCode.LeftArrow);
            goSkip = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (inStartScreen)
            {
                if (goNext) EnterPrologueFromStart();
                return;
            }

            if (goSkip) Enter3DOrchardScene();
            else if (goPrev) PrevAct();
            else if (goNext) NextAct();
        }

        public void EnterPrologueFromStart()
        {
            if (!inStartScreen || transitioning || finished) return;
            StartCoroutine(CrossFadeStartToPrologue());
        }

        private IEnumerator CrossFadeStartToPrologue()
        {
            transitioning = true;
            if (startEnterButton) startEnterButton.interactable = false;

            prologueGroup.gameObject.SetActive(true);
            prologueGroup.alpha = 1f;
            prologueGroup.interactable = false;
            PlayAct(0, false);

            startScreenGroup.transform.SetAsLastSibling();
            const float dur = 0.40f;
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                startScreenGroup.alpha = Mathf.Lerp(1f, 0f, Mathf.SmoothStep(0f, 1f, t / dur));
                yield return null;
            }
            startScreenGroup.alpha = 0f;
            startScreenGroup.interactable = false;
            startScreenGroup.blocksRaycasts = false;
            startScreenGroup.gameObject.SetActive(false);

            prologueGroup.interactable = true;
            inStartScreen = false;
            transitioning = false;
        }

        public void PrevAct()
        {
            if (finished || transitioning || currentActIndex <= 0) return;
            PlayAct(currentActIndex - 1, true);
        }

        public void NextAct()
        {
            if (finished || transitioning) return;
            if (currentActIndex < acts.Length - 1)
                PlayAct(currentActIndex + 1, true);
            else
                Enter3DOrchardScene();
        }

        public void PlayAct(int index, bool animate = true)
        {
            if (acts == null || acts.Length == 0) return;
            currentActIndex = Mathf.Clamp(index, 0, acts.Length - 1);
            var act = acts[currentActIndex];

            string folder = Path.Combine(Application.streamingAssetsPath, "StoryRecap");
            string mp4Path = Path.Combine(folder, act.ClipBaseName + ".mp4");
            Texture2D poster = (posterTextures != null && currentActIndex < posterTextures.Length)
                ? posterTextures[currentActIndex]
                : null;

            if (videoSurface) videoSurface.PlayClip(mp4Path, poster);
            if (videoTagText) videoTagText.text = act.VideoTag;
            if (eyebrowText) eyebrowText.text = act.EyebrowLabel;
            if (bodyText) bodyText.text = act.BodyText;

            bool canPrev = currentActIndex > 0;
            bool isLast = currentActIndex >= acts.Length - 1;

            if (prevButton) prevButton.interactable = canPrev;
            if (prevButtonImage)
            {
                prevButtonImage.sprite = canPrev ? prevEnabledSprite : prevDisabledSprite;
                prevButtonImage.color = Color.white;
            }

            if (skipButton) skipButton.gameObject.SetActive(!isLast);
            if (startStageButton) startStageButton.gameObject.SetActive(isLast);

            UpdateProgressDots();

            if (animate && rightFadeGroup)
            {
                if (fadeRoutine != null) StopCoroutine(fadeRoutine);
                fadeRoutine = StartCoroutine(FadeRightContent());
            }
        }

        public void SkipPrologue() => Enter3DOrchardScene();

        public void Enter3DOrchardScene()
        {
            if (finished || transitioning) return;
            finished = true;

            if (prevButton) prevButton.interactable = false;
            if (nextButton) nextButton.interactable = false;
            if (skipButton) skipButton.interactable = false;
            if (startStageButton) startStageButton.interactable = false;

            StartCoroutine(LoadOrchardSceneSequence());
        }

        private IEnumerator LoadOrchardSceneSequence()
        {
            if (rootGroup)
            {
                const float fadeDur = 0.30f;
                for (float t = 0f; t < fadeDur; t += Time.unscaledDeltaTime)
                {
                    rootGroup.alpha = Mathf.Lerp(1f, 0f, t / fadeDur);
                    yield return null;
                }
                rootGroup.alpha = 0f;
            }

            OnPrologueCompleted?.Invoke();

            string target = string.IsNullOrWhiteSpace(nextSceneName) ? "Entrance" : nextSceneName.Trim();

            // 1. Primary path: Load by configured scene name if registered in Build Settings
            if (Application.CanStreamedLevelBeLoaded(target))
            {
                SceneManager.LoadScene(target, LoadSceneMode.Single);
                yield break;
            }

            // 2. Fallback: Load by full path if registered
            if (Application.CanStreamedLevelBeLoaded(DefaultOrchardScenePath))
            {
                SceneManager.LoadScene(DefaultOrchardScenePath, LoadSceneMode.Single);
                yield break;
            }

            // 3. Fallback: Load Build Index 1 if available
            if (SceneManager.sceneCountInBuildSettings > 1)
            {
                SceneManager.LoadScene(1, LoadSceneMode.Single);
                yield break;
            }

#if UNITY_EDITOR
            // 4. Editor failsafe: Directly open Assets/ZiguiOrchard/Entrance.unity in Play Mode even if Build Settings were reset
            if (File.Exists(DefaultOrchardScenePath))
            {
                EditorSceneManager.LoadSceneInPlayMode(DefaultOrchardScenePath, new LoadSceneParameters(LoadSceneMode.Single));
                yield break;
            }
#endif
            Debug.LogError($"[OrchardPrologue] 无法加载 3D 场景 '{target}'（{DefaultOrchardScenePath}），请检查 Build Settings。");
        }

        private void EnsureCameraAndEventSystem()
        {
            if (!Camera.main && FindFirstObjectByType<Camera>() == null)
            {
                var camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                var cam = camObj.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(36, 15, 4, 255);
                camObj.AddComponent<AudioListener>();
            }

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var esObj = new GameObject("EventSystem");
                esObj.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                esObj.AddComponent<InputSystemUIInputModule>();
#else
                esObj.AddComponent<StandaloneInputModule>();
#endif
            }
        }

        private void BuildFullUI()
        {
            string folder = Path.Combine(Application.streamingAssetsPath, "StoryRecap");

            var canvasObj = new GameObject("OrchardPrologueCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObj.transform.SetParent(transform, false);

            var canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var root = CreateRect(canvas.transform, "Root", new Rect(0, 0, 1, 1));
            rootGroup = root.gameObject.AddComponent<CanvasGroup>();

            var outerBg = root.gameObject.AddComponent<Image>();
            outerBg.color = new Color32(42, 18, 5, 255);
            outerBg.raycastTarget = true;

            var page = CreateRect(root, "Page16x9", new Rect(0, 0, 1, 1));
            var fitter = page.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 16f / 9f;

            BuildPrologueLayer(page, folder);
            BuildStartScreenLayer(page, folder);
        }

        private void BuildStartScreenLayer(RectTransform page, string folder)
        {
            var startTex = LoadTexture(Path.Combine(folder, "StartScreen.png"));
            if (!startTex) return;

            var startRect = CreateRect(page, "StartScreenLayer", new Rect(0, 0, 1, 1));
            startScreenGroup = startRect.gameObject.AddComponent<CanvasGroup>();

            var startImg = startRect.gameObject.AddComponent<RawImage>();
            startImg.texture = startTex;
            startImg.raycastTarget = true;

            var btnRect = CreateRect(startRect, "EnterExperienceButton", new Rect(0.326f, 0.112f, 0.348f, 0.132f));
            var glowSprite = LoadSprite(Path.Combine(folder, "StartButtonHoverGlow.png"));
            var glowImg = btnRect.gameObject.AddComponent<Image>();
            if (glowSprite) glowImg.sprite = glowSprite;
            glowImg.color = new Color(1f, 0.96f, 0.82f, 0.25f);

            startEnterButton = btnRect.gameObject.AddComponent<Button>();
            startEnterButton.targetGraphic = glowImg;
            startEnterButton.transition = Selectable.Transition.None;
            startEnterButton.onClick.AddListener(EnterPrologueFromStart);

            var feedback = btnRect.gameObject.AddComponent<OrchardStartButtonFeedback>();
            feedback.Bind(glowImg);
        }

        private void BuildPrologueLayer(RectTransform page, string folder)
        {
            var proRect = CreateRect(page, "PrologueLayer", new Rect(0, 0, 1, 1));
            prologueGroup = proRect.gameObject.AddComponent<CanvasGroup>();

            var backdropTex = LoadTexture(Path.Combine(folder, "StoryRecapBackdrop.png"));
            if (backdropTex)
            {
                var bgImg = proRect.gameObject.AddComponent<RawImage>();
                bgImg.texture = backdropTex;
                bgImg.raycastTarget = false;
            }

            Font kaiFont = Font.CreateDynamicFontFromOSFont(
                new[] { "STKAITI", "华文楷体", "KaiTi", "STKaiti", "Microsoft YaHei" }, 44);
            Font boldFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "SimHei", "PingFang SC" }, 26);

            Sprite maskSprite = LoadSprite(Path.Combine(folder, "StoryVideoMask.png"));
            Sprite pillSprite = LoadSprite(Path.Combine(folder, "StoryPillWhite.png"));
            Sprite ctaSprite = LoadSprite(Path.Combine(folder, "StoryCtaButton.png"));
            prevEnabledSprite = LoadSprite(Path.Combine(folder, "StoryArrowPrev.png"));
            prevDisabledSprite = LoadSprite(Path.Combine(folder, "StoryArrowPrevDisabled.png"));
            Sprite nextSprite = LoadSprite(Path.Combine(folder, "StoryArrowNext.png"));
            Texture2D vignetteTex = LoadTexture(Path.Combine(folder, "StoryVideoVignette.png"));

            // Left rounded video slot (Mask ONLY clips the video & vignette, NOT the overlay buttons!)
            var videoHolder = CreateRect(proRect, "VideoRoundedClip", new Rect(48f / 1920f, (1080f - 842f) / 1080f, 864f / 1920f, 580f / 1080f));
            var maskImg = videoHolder.gameObject.AddComponent<Image>();
            if (maskSprite) maskImg.sprite = maskSprite;
            maskImg.color = Color.white;
            maskImg.raycastTarget = false;
            var mask = videoHolder.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            var videoRect = CreateRect(videoHolder, "VideoSurface", new Rect(0, 0, 1, 1));
            var videoRaw = videoRect.gameObject.AddComponent<RawImage>();
            videoRaw.raycastTarget = false;
            videoSurface = videoRect.gameObject.AddComponent<OrchardVideoSurface>();
            videoSurface.Initialize(videoRaw, playVideoAudio);

            if (vignetteTex)
            {
                var vigRect = CreateRect(videoHolder, "BottomVignette", new Rect(0, 0, 1, 0.28f));
                var vigImg = vigRect.gameObject.AddComponent<RawImage>();
                vigImg.texture = vignetteTex;
                vigImg.raycastTarget = false;
            }

            // Overlay controls placed DIRECTLY on proRect (outside Mask so always 100% visible & clickable!)
            // Bottom-left act pill over video
            var badgeRect = CreateRect(proRect, "ActBadge", new Rect((48f + 20f) / 1920f, (1080f - 842f + 18f) / 1080f, 224f / 1920f, 44f / 1080f));
            var badgeBg = badgeRect.gameObject.AddComponent<Image>();
            if (pillSprite) badgeBg.sprite = pillSprite;
            badgeBg.color = new Color32(36, 15, 3, 185);
            badgeBg.raycastTarget = false;

            var dotRect = CreateRect(badgeRect, "Dot", new Rect(16f / 224f, 16f / 44f, 12f / 224f, 12f / 44f));
            var dotImg = dotRect.gameObject.AddComponent<Image>();
            if (pillSprite) dotImg.sprite = pillSprite;
            dotImg.color = new Color32(255, 158, 27, 255);
            dotImg.raycastTarget = false;

            videoTagText = CreateText(badgeRect, "TagLabel", "第一幕 · 01 / 03",
                new Rect(36f / 224f, 0f, 180f / 224f, 1f), boldFont, 19, FontStyle.Bold,
                TextAnchor.MiddleLeft, new Color32(255, 240, 205, 255));

            // Crisp 64x64 circular Prev (<) and Next (>) PNG buttons at bottom-right of video card
            var prevRect = CreateRect(proRect, "PrevActButton", new Rect((912f - 154f) / 1920f, (1080f - 842f + 16f) / 1080f, 64f / 1920f, 64f / 1080f));
            prevButtonImage = prevRect.gameObject.AddComponent<Image>();
            prevButtonImage.sprite = prevDisabledSprite;
            prevButtonImage.preserveAspect = true;
            prevButton = prevRect.gameObject.AddComponent<Button>();
            prevButton.targetGraphic = prevButtonImage;
            prevButton.transition = Selectable.Transition.None;
            prevButton.onClick.AddListener(PrevAct);
            prevRect.gameObject.AddComponent<OrchardHoverScale>();

            var nextRect = CreateRect(proRect, "NextActButton", new Rect((912f - 80f) / 1920f, (1080f - 842f + 16f) / 1080f, 64f / 1920f, 64f / 1080f));
            var nextImg = nextRect.gameObject.AddComponent<Image>();
            nextImg.sprite = nextSprite;
            nextImg.preserveAspect = true;
            nextButton = nextRect.gameObject.AddComponent<Button>();
            nextButton.targetGraphic = nextImg;
            nextButton.transition = Selectable.Transition.None;
            nextButton.onClick.AddListener(NextAct);
            nextRect.gameObject.AddComponent<OrchardHoverScale>();

            // Right editorial narrative card
            var rightCard = CreateRect(proRect, "RightStoryContent", new Rect(1008f / 1920f, (1080f - 835f) / 1080f, 864f / 1920f, 660f / 1080f));
            rightFadeGroup = rightCard.gameObject.AddComponent<CanvasGroup>();

            var eyebrowRect = CreateRect(rightCard, "EyebrowPill", new Rect((864f - 280f) / 2f / 864f, (660f - 92f) / 660f, 280f / 864f, 44f / 660f));
            var eyebrowBg = eyebrowRect.gameObject.AddComponent<Image>();
            if (pillSprite) eyebrowBg.sprite = pillSprite;
            eyebrowBg.color = new Color32(255, 236, 206, 215);
            eyebrowBg.raycastTarget = false;

            eyebrowText = CreateText(eyebrowRect, "EyebrowText", "第一幕  ·  SCENE 01",
                new Rect(0, 0, 1, 1), boldFont, 21, FontStyle.Bold,
                TextAnchor.MiddleCenter, new Color32(184, 72, 4, 255));

            bodyText = CreateText(rightCard, "StoryBodyText", "",
                new Rect(44f / 864f, 118f / 660f, (864f - 88f) / 864f, 412f / 660f),
                kaiFont, 44, FontStyle.Normal, TextAnchor.MiddleLeft, InkDarkBrown);
            bodyText.lineSpacing = 1.62f;
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            var bodyShadow = bodyText.gameObject.AddComponent<Shadow>();
            bodyShadow.effectColor = new Color32(255, 255, 255, 160);
            bodyShadow.effectDistance = new Vector2(0f, -1.5f);

            BuildProgressDots(rightCard, pillSprite);

            // Bottom-right Skip link (Acts 1–2 -> jumps straight to 3D Zigui Orchard!)
            var skipRect = CreateRect(proRect, "SkipStoryButton", new Rect(1660f / 1920f, 48f / 1080f, 196f / 1920f, 60f / 1080f));
            var skipHit = skipRect.gameObject.AddComponent<Image>();
            skipHit.color = new Color(1f, 1f, 1f, 0.01f);
            skipHit.canvasRenderer.cullTransparentMesh = false;
            skipButton = skipRect.gameObject.AddComponent<Button>();
            skipButton.targetGraphic = skipHit;
            skipButton.transition = Selectable.Transition.None;
            skipButton.onClick.AddListener(Enter3DOrchardScene);
            skipRect.gameObject.AddComponent<OrchardHoverScale>();

            CreateText(skipRect, "SkipLabel", "跳过剧情 »",
                new Rect(0, 0.16f, 1, 0.84f), kaiFont, 30, FontStyle.Normal,
                TextAnchor.MiddleRight, new Color32(92, 49, 18, 242));

            var skipUnderline = CreateRect(skipRect, "SkipUnderline", new Rect(0.14f, 0.08f, 0.86f, 0.05f));
            var skipLineImg = skipUnderline.gameObject.AddComponent<Image>();
            skipLineImg.color = new Color32(224, 134, 34, 195);
            skipLineImg.raycastTarget = false;

            // Bottom-right Primary CTA button (Act 3: 立即体验 » -> directly loads 3D Zigui Orchard!)
            var ctaRect = CreateRect(proRect, "StartExperienceButton", new Rect(1592f / 1920f, 54f / 1080f, 256f / 1920f, 66f / 1080f));
            var ctaImg = ctaRect.gameObject.AddComponent<Image>();
            if (ctaSprite) ctaImg.sprite = ctaSprite;
            else ctaImg.color = OrangeActive;
            startStageButton = ctaRect.gameObject.AddComponent<Button>();
            startStageButton.targetGraphic = ctaImg;
            startStageButton.transition = Selectable.Transition.None;
            startStageButton.onClick.AddListener(Enter3DOrchardScene);
            ctaRect.gameObject.AddComponent<OrchardHoverScale>();

            CreateText(ctaRect, "CtaLabel", "立即体验 »",
                new Rect(0, 0, 1, 1), boldFont, 26, FontStyle.Bold,
                TextAnchor.MiddleCenter, Color.white);
            startStageButton.gameObject.SetActive(false);

            posterTextures = new Texture2D[acts.Length];
            for (int i = 0; i < acts.Length; i++)
            {
                posterTextures[i] = LoadTexture(Path.Combine(folder, acts[i].ClipBaseName + ".jpg"));
            }
        }

        private void BuildProgressDots(RectTransform cardParent, Sprite pillSprite)
        {
            int count = Mathf.Max(1, acts.Length);
            progressDots = new RectTransform[count];
            progressDotImages = new Image[count];

            var row = CreateRect(cardParent, "ProgressDots", new Rect(0.35f, 44f / 660f, 0.30f, 16f / 660f));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 16f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            for (int i = 0; i < count; i++)
            {
                var dotObj = new GameObject("Dot_" + (i + 1), typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                dotObj.transform.SetParent(row, false);
                var rt = dotObj.GetComponent<RectTransform>();
                var img = dotObj.GetComponent<Image>();
                if (pillSprite) img.sprite = pillSprite;
                img.raycastTarget = false;
                var le = dotObj.GetComponent<LayoutElement>();
                le.preferredHeight = 14f;
                le.preferredWidth = 14f;
                rt.sizeDelta = new Vector2(14f, 14f);
                progressDots[i] = rt;
                progressDotImages[i] = img;
            }
        }

        private void UpdateProgressDots()
        {
            if (progressDots == null) return;
            for (int i = 0; i < progressDots.Length; i++)
            {
                bool active = i == currentActIndex;
                float w = active ? 52f : 14f;
                progressDots[i].sizeDelta = new Vector2(w, 14f);
                var le = progressDots[i].GetComponent<LayoutElement>();
                if (le) le.preferredWidth = w;
                progressDotImages[i].color = active ? OrangeActive : OrangeDotIdle;
            }
        }

        private IEnumerator FadeRightContent()
        {
            rightFadeGroup.alpha = 0.15f;
            const float dur = 0.22f;
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                rightFadeGroup.alpha = Mathf.Lerp(0.15f, 1f, Mathf.SmoothStep(0f, 1f, t / dur));
                yield return null;
            }
            rightFadeGroup.alpha = 1f;
            fadeRoutine = null;
        }

        private Texture2D LoadTexture(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (tex.LoadImage(File.ReadAllBytes(path), false))
                {
                    tex.wrapMode = TextureWrapMode.Clamp;
                    loadedTextures.Add(tex);
                    return tex;
                }
                Destroy(tex);
            }
            catch (IOException ex)
            {
                Debug.LogWarning("[OrchardPrologue] LoadTexture failed: " + ex.Message);
            }
            return null;
        }

        private Sprite LoadSprite(string path)
        {
            var tex = LoadTexture(path);
            if (!tex) return null;
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            loadedSprites.Add(sp);
            return sp;
        }

        private static RectTransform CreateRect(Transform parent, string name, Rect anchors)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(anchors.xMin, anchors.yMin);
            rt.anchorMax = new Vector2(anchors.xMax, anchors.yMax);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static Text CreateText(RectTransform parent, string name, string content, Rect anchors,
            Font font, int size, FontStyle style, TextAnchor align, Color32 color)
        {
            var rt = CreateRect(parent, name, anchors);
            var txt = rt.gameObject.AddComponent<Text>();
            txt.text = content;
            txt.font = font;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.alignment = align;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private void OnDestroy()
        {
            if (videoSurface) videoSurface.Release();
            foreach (var sp in loadedSprites)
                if (sp) Destroy(sp);
            loadedSprites.Clear();
            foreach (var tex in loadedTextures)
                if (tex) Destroy(tex);
            loadedTextures.Clear();
        }
    }
}
