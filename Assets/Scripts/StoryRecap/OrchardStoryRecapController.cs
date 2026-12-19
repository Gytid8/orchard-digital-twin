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

namespace JinChengZhiNong.Story
{
    /// <summary>
    /// Procedural crisp circular button & chevron graphic for the prologue navigation controls.
    /// </summary>
    public sealed class OrchardCircleGraphic : MaskableGraphic
    {
        public enum Kind { Fill, Ring, ArrowLeft, ArrowRight }

        [SerializeField] private Kind kind = Kind.Fill;

        public void SetKind(Kind value)
        {
            kind = value;
            raycastTarget = false;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 0f || r.height <= 0f) return;

            Vector2 center = r.center;
            float radius = Mathf.Min(r.width, r.height) * 0.5f;
            switch (kind)
            {
                case Kind.Fill:
                    AddDisc(mesh, center, radius, color, 36);
                    break;
                case Kind.Ring:
                    AddRing(mesh, center, Mathf.Max(0f, radius - Mathf.Max(2f, radius * 0.10f)), radius, color, 36);
                    break;
                case Kind.ArrowLeft:
                    AddArrow(mesh, center, radius * 0.42f, -1f, color);
                    break;
                case Kind.ArrowRight:
                    AddArrow(mesh, center, radius * 0.42f, 1f, color);
                    break;
            }
        }

        private static void AddDisc(VertexHelper mesh, Vector2 c, float r, Color tint, int segs)
        {
            int centerIdx = mesh.currentVertCount;
            mesh.AddVert(c, tint, Vector2.zero);
            for (int i = 0; i <= segs; i++)
            {
                float a = i * (Mathf.PI * 2f / segs);
                mesh.AddVert(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, tint, Vector2.zero);
            }
            for (int i = 0; i < segs; i++)
                mesh.AddTriangle(centerIdx, centerIdx + 1 + i + 1, centerIdx + 1 + i);
        }

        private static void AddRing(VertexHelper mesh, Vector2 c, float inner, float outer, Color tint, int segs)
        {
            int start = mesh.currentVertCount;
            for (int i = 0; i <= segs; i++)
            {
                float a = i * (Mathf.PI * 2f / segs);
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                mesh.AddVert(c + dir * inner, tint, Vector2.zero);
                mesh.AddVert(c + dir * outer, tint, Vector2.zero);
            }
            for (int i = 0; i < segs; i++)
            {
                int k = start + i * 2;
                mesh.AddTriangle(k, k + 1, k + 3);
                mesh.AddTriangle(k, k + 3, k + 2);
            }
        }

        private static void AddArrow(VertexHelper mesh, Vector2 c, float s, float dir, Color tint)
        {
            float w = s * 0.34f;
            Vector2 tip = c + new Vector2(dir * s * 0.65f, 0f);
            Vector2 backTop = c + new Vector2(-dir * s * 0.42f, s * 0.85f);
            Vector2 backBot = c + new Vector2(-dir * s * 0.42f, -s * 0.85f);
            Vector2 innerTip = tip - new Vector2(dir * w * 1.15f, 0f);
            AddQuad(mesh, backTop, backTop + new Vector2(dir * w, 0f), tip, innerTip, tint);
            AddQuad(mesh, innerTip, tip, backBot + new Vector2(dir * w, 0f), backBot, tint);
        }

        private static void AddQuad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            int idx = mesh.currentVertCount;
            mesh.AddVert(a, tint, Vector2.zero);
            mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero);
            mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(idx, idx + 1, idx + 2);
            mesh.AddTriangle(idx, idx + 2, idx + 3);
        }
    }

    /// <summary>
    /// Handles smooth MP4 playback into a RenderTexture with instant JPG poster fallback
    /// so act switching never flashes black.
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
    /// 金橙智农 · 前情提要（三幕嵌入视频版）完整运行时控制器。
    /// 直接挂载在任意场景物体上（或运行 Assets/Scenes/PrologueScene.unity）即可开箱即用。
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

        [Header("流程衔接设置")]
        [Tooltip("点击“跳过剧情”或第三幕“开启第一关”后自动跳转的场景名（留空则仅触发 OnPrologueCompleted 事件并弹出提示）")]
        public string nextSceneName = "";

        [Tooltip("播放 MP4 视频时是否开启视频自带音频")]
        public bool playVideoAudio = true;

        [Tooltip("启用键盘快捷键（左右方向键翻幕、空格/回车下一幕、ESC 跳过）")]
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
        private CanvasGroup rightFadeGroup;
        private OrchardVideoSurface videoSurface;
        private Button prevButton;
        private Button nextButton;
        private Button skipButton;
        private Button startStageButton;
        private OrchardCircleGraphic prevFill;
        private OrchardCircleGraphic prevRing;
        private OrchardCircleGraphic prevArrow;
        private Text videoTagText;
        private Text eyebrowText;
        private Text bodyText;
        private RectTransform[] progressDots;
        private Image[] progressDotImages;
        private GameObject completedBanner;

        private readonly List<Texture2D> loadedTextures = new List<Texture2D>();
        private readonly List<Sprite> loadedSprites = new List<Sprite>();
        private Texture2D[] posterTextures;
        private Coroutine fadeRoutine;
        private int currentActIndex;
        private bool finished;

        private static readonly Color32 InkDarkBrown = new Color32(54, 28, 10, 255);
        private static readonly Color32 OrangeActive = new Color32(234, 106, 18, 255);
        private static readonly Color32 OrangeDotIdle = new Color32(186, 112, 46, 95);

        private void Start()
        {
            EnsureCameraAndEventSystem();
            BuildPrologueUI();
            PlayAct(0, false);
        }

        private void Update()
        {
            if (!enableKeyboardNavigation || finished) return;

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
            if (goSkip) SkipPrologue();
            else if (goPrev) PrevAct();
            else if (goNext) NextAct();
        }

        public void PrevAct()
        {
            if (finished || currentActIndex <= 0) return;
            PlayAct(currentActIndex - 1, true);
        }

        public void NextAct()
        {
            if (finished) return;
            if (currentActIndex < acts.Length - 1)
                PlayAct(currentActIndex + 1, true);
            else
                SkipPrologue();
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
            if (prevFill) prevFill.color = canPrev ? new Color32(255, 248, 232, 244) : new Color32(242, 234, 224, 155);
            if (prevRing) prevRing.color = canPrev ? new Color32(232, 146, 26, 255) : new Color32(196, 174, 146, 180);
            if (prevArrow) prevArrow.color = canPrev ? new Color32(92, 38, 6, 255) : new Color32(120, 104, 88, 180);

            if (skipButton) skipButton.gameObject.SetActive(!isLast);
            if (startStageButton) startStageButton.gameObject.SetActive(isLast);

            UpdateProgressDots();

            if (animate && rightFadeGroup)
            {
                if (fadeRoutine != null) StopCoroutine(fadeRoutine);
                fadeRoutine = StartCoroutine(FadeRightContent());
            }
        }

        public void SkipPrologue()
        {
            if (finished) return;
            finished = true;

            if (prevButton) prevButton.interactable = false;
            if (nextButton) nextButton.interactable = false;
            if (skipButton) skipButton.interactable = false;
            if (startStageButton) startStageButton.interactable = false;

            StartCoroutine(FinishSequence());
        }

        private IEnumerator FinishSequence()
        {
            if (!string.IsNullOrEmpty(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName))
            {
                if (rootGroup)
                {
                    const float fadeDur = 0.35f;
                    for (float t = 0f; t < fadeDur; t += Time.unscaledDeltaTime)
                    {
                        rootGroup.alpha = Mathf.Lerp(1f, 0f, t / fadeDur);
                        yield return null;
                    }
                    rootGroup.alpha = 0f;
                }
                OnPrologueCompleted?.Invoke();
                SceneManager.LoadScene(nextSceneName);
                yield break;
            }

            OnPrologueCompleted?.Invoke();
            Debug.Log("[OrchardPrologue] 前情提要播放完成！可在 Inspector 中设置 nextSceneName 或监听 OnPrologueCompleted 接入第一关。");

            if (completedBanner)
            {
                completedBanner.SetActive(true);
            }
            yield return null;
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

        private void BuildPrologueUI()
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

            var backdropTex = LoadTexture(Path.Combine(folder, "StoryRecapBackdrop.png"));
            if (backdropTex)
            {
                var bgImg = page.gameObject.AddComponent<RawImage>();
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
            Texture2D vignetteTex = LoadTexture(Path.Combine(folder, "StoryVideoVignette.png"));

            // Left video container (matches exact 4px inset inside baked gold frame on 1920x1080 backdrop)
            var videoHolder = CreateRect(page, "VideoRoundedClip", new Rect(48f / 1920f, (1080f - 842f) / 1080f, 864f / 1920f, 580f / 1080f));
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

            // Bottom-left act badge inside video card
            var badgeRect = CreateRect(videoHolder, "ActBadge", new Rect(20f / 864f, 18f / 580f, 224f / 864f, 44f / 580f));
            var badgeBg = badgeRect.gameObject.AddComponent<Image>();
            if (pillSprite) badgeBg.sprite = pillSprite;
            badgeBg.color = new Color32(36, 15, 3, 180);
            badgeBg.raycastTarget = false;

            var dotRect = CreateRect(badgeRect, "Dot", new Rect(16f / 224f, 16f / 44f, 12f / 224f, 12f / 44f));
            var dotGraphic = dotRect.gameObject.AddComponent<OrchardCircleGraphic>();
            dotGraphic.SetKind(OrchardCircleGraphic.Kind.Fill);
            dotGraphic.color = new Color32(255, 158, 27, 255);

            videoTagText = CreateText(badgeRect, "TagLabel", "第一幕 · 01 / 03",
                new Rect(36f / 224f, 0f, 180f / 224f, 1f), boldFont, 19, FontStyle.Bold,
                TextAnchor.MiddleLeft, new Color32(255, 240, 205, 255));

            // Circular Prev (<) and Next (>) navigation buttons bottom-right inside video card
            prevButton = CreateCircleButton(videoHolder, "PrevActButton",
                new Rect((864f - 140f) / 864f, 14f / 580f, 56f / 864f, 56f / 580f),
                OrchardCircleGraphic.Kind.ArrowLeft,
                out prevFill, out prevRing, out prevArrow, PrevAct);

            nextButton = CreateCircleButton(videoHolder, "NextActButton",
                new Rect((864f - 72f) / 864f, 14f / 580f, 56f / 864f, 56f / 580f),
                OrchardCircleGraphic.Kind.ArrowRight,
                out _, out _, out _, NextAct);

            // Right editorial narrative region (exact bounds of translucent story card)
            var rightCard = CreateRect(page, "RightStoryContent", new Rect(1008f / 1920f, (1080f - 835f) / 1080f, 864f / 1920f, 660f / 1080f));
            rightFadeGroup = rightCard.gameObject.AddComponent<CanvasGroup>();

            // Small eyebrow capsule at top of card
            var eyebrowRect = CreateRect(rightCard, "EyebrowPill", new Rect((864f - 280f) / 2f / 864f, (660f - 92f) / 660f, 280f / 864f, 44f / 660f));
            var eyebrowBg = eyebrowRect.gameObject.AddComponent<Image>();
            if (pillSprite) eyebrowBg.sprite = pillSprite;
            eyebrowBg.color = new Color32(255, 236, 206, 215);
            eyebrowBg.raycastTarget = false;

            eyebrowText = CreateText(eyebrowRect, "EyebrowText", "第一幕  ·  SCENE 01",
                new Rect(0, 0, 1, 1), boldFont, 21, FontStyle.Bold,
                TextAnchor.MiddleCenter, new Color32(184, 72, 4, 255));

            // Clean unified dark-brown KaiTi body text (no underlines, no bulky title)
            bodyText = CreateText(rightCard, "StoryBodyText", "",
                new Rect(44f / 864f, 118f / 660f, (864f - 88f) / 864f, 412f / 660f),
                kaiFont, 44, FontStyle.Normal, TextAnchor.MiddleLeft, InkDarkBrown);
            bodyText.lineSpacing = 1.62f;
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            var bodyShadow = bodyText.gameObject.AddComponent<Shadow>();
            bodyShadow.effectColor = new Color32(255, 255, 255, 160);
            bodyShadow.effectDistance = new Vector2(0f, -1.5f);

            // 3 progress dots anchored inside lower area of story card
            BuildProgressDots(rightCard, pillSprite);

            // Bottom-right Skip link (Acts 1–2)
            var skipRect = CreateRect(page, "SkipStoryButton", new Rect(1670f / 1920f, 52f / 1080f, 180f / 1920f, 54f / 1080f));
            var skipHit = skipRect.gameObject.AddComponent<Image>();
            skipHit.color = Color.clear;
            skipButton = skipRect.gameObject.AddComponent<Button>();
            skipButton.targetGraphic = skipHit;
            skipButton.transition = Selectable.Transition.None;
            skipButton.onClick.AddListener(SkipPrologue);

            CreateText(skipRect, "SkipLabel", "跳过剧情 »",
                new Rect(0, 0.15f, 1, 0.85f), kaiFont, 30, FontStyle.Normal,
                TextAnchor.MiddleRight, new Color32(92, 49, 18, 242));

            var skipUnderline = CreateRect(skipRect, "SkipUnderline", new Rect(0.10f, 0.08f, 0.90f, 0.05f));
            var skipLineImg = skipUnderline.gameObject.AddComponent<Image>();
            skipLineImg.color = new Color32(224, 134, 34, 195);
            skipLineImg.raycastTarget = false;

            // Bottom-right Primary Orange CTA button (Act 3: 开启第一关 »)
            var ctaRect = CreateRect(page, "StartStage1Button", new Rect(1592f / 1920f, 58f / 1080f, 256f / 1920f, 64f / 1080f));
            var ctaImg = ctaRect.gameObject.AddComponent<Image>();
            if (ctaSprite) ctaImg.sprite = ctaSprite;
            else ctaImg.color = OrangeActive;
            startStageButton = ctaRect.gameObject.AddComponent<Button>();
            startStageButton.targetGraphic = ctaImg;
            startStageButton.onClick.AddListener(SkipPrologue);

            CreateText(ctaRect, "CtaLabel", "开启第一关 »",
                new Rect(0, 0, 1, 1), boldFont, 26, FontStyle.Bold,
                TextAnchor.MiddleCenter, Color.white);
            startStageButton.gameObject.SetActive(false);

            // Subtle completion overlay when nextSceneName is not yet configured
            var doneRect = CreateRect(page, "CompletedBanner", new Rect(0.30f, 0.43f, 0.40f, 0.14f));
            var doneBg = doneRect.gameObject.AddComponent<Image>();
            if (pillSprite) doneBg.sprite = pillSprite;
            doneBg.color = new Color32(42, 18, 5, 228);
            CreateText(doneRect, "DoneText", "前情提要已结束 · 即将进入第一关\n（可在 Inspector 配置 nextSceneName 绑定关卡场景）",
                new Rect(0.06f, 0.10f, 0.88f, 0.80f), boldFont, 22, FontStyle.Normal,
                TextAnchor.MiddleCenter, new Color32(255, 240, 210, 255));
            completedBanner = doneRect.gameObject;
            completedBanner.SetActive(false);

            // Preload posters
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

        private static Button CreateCircleButton(RectTransform parent, string name, Rect anchors,
            OrchardCircleGraphic.Kind arrowKind,
            out OrchardCircleGraphic fill, out OrchardCircleGraphic ring, out OrchardCircleGraphic arrow,
            Action onClick)
        {
            var holder = CreateRect(parent, name, anchors);
            var hit = holder.gameObject.AddComponent<Image>();
            hit.color = Color.clear;

            var btn = holder.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            fill = CreateRect(holder, "Fill", new Rect(0, 0, 1, 1)).gameObject.AddComponent<OrchardCircleGraphic>();
            fill.SetKind(OrchardCircleGraphic.Kind.Fill);
            fill.color = new Color32(255, 248, 232, 244);

            ring = CreateRect(holder, "Ring", new Rect(0, 0, 1, 1)).gameObject.AddComponent<OrchardCircleGraphic>();
            ring.SetKind(OrchardCircleGraphic.Kind.Ring);
            ring.color = new Color32(232, 146, 26, 255);

            arrow = CreateRect(holder, "Arrow", new Rect(0, 0, 1, 1)).gameObject.AddComponent<OrchardCircleGraphic>();
            arrow.SetKind(arrowKind);
            arrow.color = new Color32(92, 38, 6, 255);

            return btn;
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
