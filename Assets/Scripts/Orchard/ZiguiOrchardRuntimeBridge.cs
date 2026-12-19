using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace JinChengZhiNong.Orchard
{
    public enum FruitPickState
    {
        Unpicked,
        Reserved,
        Picked
    }

    public readonly struct OrchardTreeRecord
    {
        public readonly string TreeId;
        public readonly Vector3 LocalPosition;
        public readonly float YawDegrees;

        public OrchardTreeRecord(string treeId, Vector3 localPosition, float yawDegrees)
        {
            TreeId = treeId;
            LocalPosition = localPosition;
            YawDegrees = yawDegrees;
        }
    }

    /// <summary>
    /// 非侵入式秭归果园运行时桥接层（完全遵循 AI_HANDOFF.Rmd，不改动 Assets/ZiguiOrchard/ 原始资源）。
    /// 当进入 Entrance 场景（或任意包含 ZiguiOrchard 的场景）时自动索引 939 颗 Pick_* 果实、加载 CSV 坐标表，
    /// 并提供基础采摘测试与返回首页/前情提要的顶栏 HUD。
    /// </summary>
    public sealed class ZiguiOrchardRuntimeBridge : MonoBehaviour
    {
        public static ZiguiOrchardRuntimeBridge Instance { get; private set; }

        [Header("运行设置")]
        public bool enableClickPickPreview = true;
        public string prologueSceneName = "PrologueScene";

        public readonly Dictionary<string, SphereCollider> Fruits = new Dictionary<string, SphereCollider>(StringComparer.Ordinal);
        public readonly Dictionary<string, FruitPickState> FruitStates = new Dictionary<string, FruitPickState>(StringComparer.Ordinal);
        public readonly List<OrchardTreeRecord> TreeRecords = new List<OrchardTreeRecord>();

        public int TotalFruitCount => Fruits.Count;
        public int PickedFruitCount { get; private set; }
        public event Action<string, Vector3> OnFruitPicked;

        private Text statusLabel;
        private Text lastPickedLabel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttachInOrchardScene()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryAttachToActiveScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAttachToActiveScene(scene);
        }

        private static void TryAttachToActiveScene(Scene scene)
        {
            if (FindFirstObjectByType<ZiguiOrchardRuntimeBridge>() != null) return;
            bool isOrchard = string.Equals(scene.name, "Entrance", StringComparison.OrdinalIgnoreCase)
                             || GameObject.Find("ZiguiOrchard") != null;
            if (!isOrchard) return;

            var host = new GameObject("ZiguiOrchardRuntimeBridge");
            host.AddComponent<ZiguiOrchardRuntimeBridge>();
        }

        private void Awake()
        {
            Instance = this;
            IndexOrchardFruits();
            LoadTreesCsv();
            EnsureCameraController();
            EnsureEventSystem();
            BuildOrchardHud();
        }

        private void EnsureCameraController()
        {
            Camera cam = Camera.main ? Camera.main : FindFirstObjectByType<Camera>();
            if (cam && cam.GetComponent<ZiguiOrchardCameraController>() == null)
            {
                cam.gameObject.AddComponent<ZiguiOrchardCameraController>();
            }
        }

        private void IndexOrchardFruits()
        {
            Fruits.Clear();
            FruitStates.Clear();
            PickedFruitCount = 0;

            GameObject root = GameObject.Find("ZiguiOrchard");
            SphereCollider[] colliders = root
                ? root.GetComponentsInChildren<SphereCollider>(true)
                : FindObjectsByType<SphereCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (var c in colliders)
            {
                if (!c || !c.name.StartsWith("Pick_", StringComparison.Ordinal)) continue;
                if (!Fruits.ContainsKey(c.name))
                {
                    Fruits[c.name] = c;
                    FruitStates[c.name] = c.gameObject.activeSelf ? FruitPickState.Unpicked : FruitPickState.Picked;
                }
            }

            Debug.Log($"[金橙智农] 秭归果园桥接就绪：已索引 {Fruits.Count} 颗可采摘 Pick_* 果实。");
        }

        private void LoadTreesCsv()
        {
            TreeRecords.Clear();
            string path = Path.Combine(Application.streamingAssetsPath, "OrchardData", "Trees.csv");
            if (!File.Exists(path)) return;

            try
            {
                var lines = File.ReadAllLines(path);
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    var cols = lines[i].Split(',');
                    if (cols.Length < 5) continue;
                    if (float.TryParse(cols[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                        float.TryParse(cols[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) &&
                        float.TryParse(cols[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float z) &&
                        float.TryParse(cols[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float yaw))
                    {
                        TreeRecords.Add(new OrchardTreeRecord(cols[0].Trim(), new Vector3(x, y, z), yaw));
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[金橙智农] 读取 Trees.csv 失败: " + ex.Message);
            }
        }

        public bool TryGetFruitCenterWorld(string objectName, out Vector3 worldCenter)
        {
            if (Fruits.TryGetValue(objectName, out var col) && col)
            {
                worldCenter = col.transform.TransformPoint(col.center);
                return true;
            }
            worldCenter = Vector3.zero;
            return false;
        }

        public bool TryPickFruit(string objectName)
        {
            if (!Fruits.TryGetValue(objectName, out var col) || !col) return false;
            if (FruitStates.TryGetValue(objectName, out var st) && st == FruitPickState.Picked) return false;

            Vector3 center = col.transform.TransformPoint(col.center);
            FruitStates[objectName] = FruitPickState.Picked;
            col.gameObject.SetActive(false);
            PickedFruitCount++;

            RefreshHud(objectName);
            OnFruitPicked?.Invoke(objectName, center);
            return true;
        }

        private void Update()
        {
            if (!enableClickPickPreview) return;

            bool clicked = false;
            Vector2 screenPos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                clicked = true;
                screenPos = mouse.position.ReadValue();
            }
#else
            if (Input.GetMouseButtonDown(0))
            {
                clicked = true;
                screenPos = Input.mousePosition;
            }
#endif
            if (!clicked) return;
            if (EventSystem.current && EventSystem.current.IsPointerOverGameObject()) return;

            Camera cam = Camera.main;
            if (!cam) return;

            Ray ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 120f))
            {
                if (hit.collider && hit.collider.name.StartsWith("Pick_", StringComparison.Ordinal))
                {
                    TryPickFruit(hit.collider.name);
                }
            }
        }

        private void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esObj.AddComponent<InputSystemUIInputModule>();
#else
            esObj.AddComponent<StandaloneInputModule>();
#endif
        }

        private void BuildOrchardHud()
        {
            var canvasObj = new GameObject("OrchardHudCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObj.transform.SetParent(transform, false);

            var canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            var scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Font uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei" }, 22);

            // Top-left warm amber info bar
            var bar = new GameObject("TopInfoBar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(canvas.transform, false);
            var barRt = bar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.018f, 0.905f);
            barRt.anchorMax = new Vector2(0.460f, 0.972f);
            barRt.offsetMin = Vector2.zero;
            barRt.offsetMax = Vector2.zero;
            bar.GetComponent<Image>().color = new Color32(42, 18, 5, 200);

            statusLabel = CreateHudText(barRt, "Status", "", new Rect(0.03f, 0.45f, 0.72f, 0.50f), uiFont, 22, new Color32(255, 232, 178, 255));
            lastPickedLabel = CreateHudText(barRt, "Hint", "WASD 移动 · 按住鼠标右键转动视角 · Shift 加速 · 左键点击橙子采摘", new Rect(0.03f, 0.06f, 0.72f, 0.40f), uiFont, 16, new Color32(240, 218, 190, 225));

            // Back to Start/Prologue button
            var btnObj = new GameObject("BackToPrologueButton", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(barRt, false);
            var btnRt = btnObj.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.76f, 0.16f);
            btnRt.anchorMax = new Vector2(0.98f, 0.84f);
            btnRt.offsetMin = Vector2.zero;
            btnRt.offsetMax = Vector2.zero;
            btnObj.GetComponent<Image>().color = new Color32(232, 102, 18, 240);
            btnObj.GetComponent<Button>().onClick.AddListener(() =>
            {
                if (Application.CanStreamedLevelBeLoaded(prologueSceneName))
                    SceneManager.LoadScene(prologueSceneName);
#if UNITY_EDITOR
                else if (File.Exists("Assets/Scenes/PrologueScene.unity"))
                    EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/PrologueScene.unity", new LoadSceneParameters(LoadSceneMode.Single));
#endif
            });
            var btnTxt = CreateHudText(btnRt, "Label", "« 返回首页", new Rect(0, 0, 1, 1), uiFont, 19, Color.white);
            btnTxt.alignment = TextAnchor.MiddleCenter;

            RefreshHud(null);
        }

        private void RefreshHud(string pickedName)
        {
            if (statusLabel)
            {
                int remaining = Mathf.Max(0, TotalFruitCount - PickedFruitCount);
                statusLabel.text = $"金橙智农 · 秭归果园 3D 场景  |  橙树 {TreeRecords.Count} 棵  |  待采果实 {remaining}/{TotalFruitCount}";
            }
            if (lastPickedLabel && !string.IsNullOrEmpty(pickedName))
            {
                lastPickedLabel.text = $"已采摘：{pickedName}（累计采摘 {PickedFruitCount} 颗）";
            }
        }

        private static Text CreateHudText(RectTransform parent, string name, string text, Rect anchors, Font font, int size, Color32 color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(anchors.xMin, anchors.yMin);
            rt.anchorMax = new Vector2(anchors.xMax, anchors.yMax);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var t = go.GetComponent<Text>();
            t.text = text;
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleLeft;
            t.raycastTarget = false;
            return t;
        }
    }
}
