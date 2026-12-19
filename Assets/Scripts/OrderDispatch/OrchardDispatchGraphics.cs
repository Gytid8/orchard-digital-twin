using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JinChengZhiNong.Dispatch
{
    /// <summary>
    /// 统一视觉色彩系统（融合队友“配送调度台”淡雅青绿卡片风 + 仓库“金橙智农”秭归暖橙主调）
    /// </summary>
    public static class OrchardDispatchPalette
    {
        public static readonly Color32 PageBg = new Color32(243, 246, 240, 255);          // #F3F6F0 暖米灰绿底
        public static readonly Color32 CardBg = new Color32(255, 255, 255, 255);          // #FFFFFF 纯白卡片
        public static readonly Color32 CardSubtleBg = new Color32(247, 249, 245, 255);    // #F7F9F5 柔和区块底
        public static readonly Color32 CardBorder = new Color32(226, 232, 222, 255);      // #E2E8DE 极细描边
        public static readonly Color32 ShadowTint = new Color32(26, 46, 36, 18);          // 柔和卡片投影

        public static readonly Color32 InkPrimary = new Color32(19, 34, 28, 255);         // #13221C 高对比深墨绿文字
        public static readonly Color32 InkSecondary = new Color32(62, 82, 72, 255);       // #3E5248 清晰次级文字
        public static readonly Color32 InkMuted = new Color32(102, 118, 110, 255);        // #66766E 辅助文字

        public static readonly Color32 GreenPrimary = new Color32(17, 109, 82, 255);      // #116D52 一号车 / 算法主绿
        public static readonly Color32 GreenHover = new Color32(23, 134, 101, 255);       // #178665 悬停亮绿
        public static readonly Color32 GreenSoftBg = new Color32(230, 244, 238, 255);     // #E6F4EE 浅绿徽章底

        public static readonly Color32 OrangePrimary = new Color32(204, 91, 27, 255);     // #CC5B1B 二号车 / 秭归橙
        public static readonly Color32 OrangeHover = new Color32(226, 106, 36, 255);      // #E26A24 悬停亮橙
        public static readonly Color32 OrangeSoftBg = new Color32(254, 241, 231, 255);    // #FEF1E7 浅橙徽章底

        public static readonly Color32 AmberWarn = new Color32(214, 134, 18, 255);        // #D68612 降级/提醒琥珀
        public static readonly Color32 AmberSoftBg = new Color32(255, 246, 224, 255);     // #FFF6E0
        public static readonly Color32 DangerRed = new Color32(198, 56, 48, 255);         // #C63830 超载/超时警示
        public static readonly Color32 DangerSoftBg = new Color32(253, 236, 235, 255);    // #FDECEB

        public static readonly Color32 DepotDark = new Color32(25, 58, 50, 255);          // #193A32 合作社仓库深绿标签
        public static readonly Color32 GradeAColor = new Color32(217, 108, 22, 255);      // 精品果 A：金橙
        public static readonly Color32 GradeBColor = new Color32(24, 128, 94, 255);       // 普通果 B：翠绿
        public static readonly Color32 GradeCColor = new Color32(146, 130, 62, 255);      // 加工果 C：橄榄金
        public static readonly Color32 GradeDColor = new Color32(150, 156, 152, 255);     // 不合格 D：灰

        public static readonly Color32 TrackBg = new Color32(227, 232, 224, 255);         // 进度条/滑块轨道底色
        public static readonly Color32 PillIdleBg = new Color32(238, 241, 236, 255);      // 未选中胶囊底色
        public static readonly Color32 OverlayDim = new Color32(18, 30, 25, 148);         // 模态弹窗遮罩
    }

    /// <summary>
    /// 运行时动态生成抗锯齿圆角 9-Slice Sprite，零外部美术依赖且与标准 uGUI Image/Button/Slider 完美兼容
    /// </summary>
    public static class OrchardUiSprites
    {
        private static readonly Dictionary<int, Sprite> RoundedFillCache = new Dictionary<int, Sprite>();
        private static readonly Dictionary<long, Sprite> RoundedOutlineCache = new Dictionary<long, Sprite>();
        private static Sprite circleSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearCache()
        {
            RoundedFillCache.Clear();
            RoundedOutlineCache.Clear();
            circleSprite = null;
        }

        public static Sprite GetRoundedRect(int radiusPx)
        {
            int r = Mathf.Clamp(radiusPx, 2, 24);
            if (RoundedFillCache.TryGetValue(r, out var cached) && cached)
                return cached;

            int size = Mathf.Max(64, r * 4);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = size * 0.5f;
            float innerHalf = half - r;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - half) - innerHalf);
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - half) - innerHalf);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - (r - 0.5f);
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            float border = r + 1;
            var sprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sprite.name = $"RoundedRect_{r}";
            RoundedFillCache[r] = sprite;
            return sprite;
        }

        public static Sprite GetRoundedBorder(int radiusPx, int borderPx)
        {
            int r = Mathf.Clamp(radiusPx, 2, 24);
            int bw = Mathf.Clamp(borderPx, 1, 4);
            long key = ((long)r << 8) | (uint)bw;
            if (RoundedOutlineCache.TryGetValue(key, out var cached) && cached)
                return cached;

            int size = Mathf.Max(64, r * 4);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = size * 0.5f;
            float innerHalf = half - r;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - half) - innerHalf);
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - half) - innerHalf);
                    float sdf = Mathf.Sqrt(dx * dx + dy * dy) - (r - 0.5f);
                    float outerAlpha = Mathf.Clamp01(0.5f - sdf);
                    float innerAlpha = Mathf.Clamp01(0.5f - (sdf + bw));
                    float ring = Mathf.Clamp01(outerAlpha - innerAlpha);
                    byte a = (byte)Mathf.RoundToInt(ring * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            float border = r + 2;
            var sprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sprite.name = $"RoundedBorder_{r}_{bw}";
            RoundedOutlineCache[key] = sprite;
            return sprite;
        }

        public static Sprite GetCircle()
        {
            if (circleSprite) return circleSprite;
            const int size = 48;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float half = size * 0.5f;
            float rad = half - 1.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = y + 0.5f - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - rad;
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - dist) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            circleSprite.name = "CircleSprite";
            return circleSprite;
        }
    }

    /// <summary>
    /// 风格化果园配送路线底图与动态路线绘制器（对齐团队截图的河道、果园绿地、路网、虚实双色路线与动态车辆标记）
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class OrchardDeliveryMapGraphic : MaskableGraphic
    {
        private DispatchScenarioConfig scenario;
        private PlanEvaluation evaluation;
        private float animPhase;

        private static readonly Vector2[] RiverPoints =
        {
            new Vector2(0.00f, 0.14f),
            new Vector2(0.18f, 0.24f),
            new Vector2(0.34f, 0.34f),
            new Vector2(0.45f, 0.50f),
            new Vector2(0.56f, 0.67f),
            new Vector2(0.70f, 0.85f),
            new Vector2(0.84f, 1.00f)
        };

        private static readonly Vector2[][] RoadSegments =
        {
            new[] { new Vector2(0.02f, 0.64f), new Vector2(0.21f, 0.58f), new Vector2(0.56f, 0.48f), new Vector2(0.96f, 0.30f) },
            new[] { new Vector2(0.14f, 0.96f), new Vector2(0.36f, 0.78f), new Vector2(0.56f, 0.48f), new Vector2(0.69f, 0.35f), new Vector2(0.83f, 0.23f), new Vector2(0.95f, 0.08f) },
            new[] { new Vector2(0.06f, 0.38f), new Vector2(0.21f, 0.58f), new Vector2(0.36f, 0.78f), new Vector2(0.64f, 0.94f) },
            new[] { new Vector2(0.32f, 0.05f), new Vector2(0.56f, 0.48f), new Vector2(0.86f, 0.76f) },
            new[] { new Vector2(0.12f, 0.14f), new Vector2(0.42f, 0.22f), new Vector2(0.69f, 0.35f) }
        };

        private static readonly Vector2[] DecorativeTrees =
        {
            new Vector2(0.09f, 0.82f), new Vector2(0.15f, 0.74f), new Vector2(0.27f, 0.88f),
            new Vector2(0.48f, 0.86f), new Vector2(0.59f, 0.82f), new Vector2(0.79f, 0.88f),
            new Vector2(0.88f, 0.70f), new Vector2(0.91f, 0.54f), new Vector2(0.78f, 0.56f),
            new Vector2(0.10f, 0.46f), new Vector2(0.28f, 0.41f), new Vector2(0.16f, 0.09f),
            new Vector2(0.46f, 0.16f), new Vector2(0.58f, 0.12f), new Vector2(0.92f, 0.16f),
            new Vector2(0.74f, 0.11f), new Vector2(0.30f, 0.68f), new Vector2(0.64f, 0.62f)
        };

        public void SetData(DispatchScenarioConfig scenarioConfig, PlanEvaluation planEval)
        {
            scenario = scenarioConfig;
            evaluation = planEval;
            SetVerticesDirty();
        }

        private void Update()
        {
            if (evaluation == null) return;
            bool anyActive = false;
            for (int i = 0; i < evaluation.vehicleRoutes.Count; i++)
            {
                if (evaluation.vehicleRoutes[i].isDispatched)
                {
                    anyActive = true;
                    break;
                }
            }
            if (!anyActive) return;

            animPhase = (animPhase + Time.unscaledDeltaTime * 0.22f) % 1f;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 4f || rect.height <= 4f) return;

            Vector2 ToCanvas(Vector2 norm) => new Vector2(
                rect.xMin + norm.x * rect.width,
                rect.yMin + norm.y * rect.height);

            // 1. 果园淡绿底层 + 柔和浅绿分区地块
            AddRect(vh, rect, new Color32(215, 232, 200, 255));
            AddQuad(vh, ToCanvas(new Vector2(0f, 0.52f)), ToCanvas(new Vector2(0.46f, 0.56f)),
                ToCanvas(new Vector2(0.40f, 1f)), ToCanvas(new Vector2(0f, 1f)), new Color32(226, 240, 212, 255));
            AddQuad(vh, ToCanvas(new Vector2(0.56f, 0f)), ToCanvas(new Vector2(1f, 0f)),
                ToCanvas(new Vector2(1f, 0.56f)), ToCanvas(new Vector2(0.62f, 0.44f)), new Color32(196, 220, 180, 255));
            AddQuad(vh, ToCanvas(new Vector2(0.06f, 0.04f)), ToCanvas(new Vector2(0.38f, 0.06f)),
                ToCanvas(new Vector2(0.32f, 0.24f)), ToCanvas(new Vector2(0.04f, 0.20f)), new Color32(228, 240, 216, 255));

            // 2. 模拟道路网络
            var roadColor = new Color32(248, 250, 245, 245);
            for (int r = 0; r < RoadSegments.Length; r++)
            {
                var seg = RoadSegments[r];
                for (int i = 0; i < seg.Length - 1; i++)
                    AddThickLine(vh, ToCanvas(seg[i]), ToCanvas(seg[i + 1]), 9.5f, roadColor);
            }

            // 3. 斜向河道（岸边浅水 + 河心碧蓝）
            for (int i = 0; i < RiverPoints.Length - 1; i++)
            {
                Vector2 a = ToCanvas(RiverPoints[i]);
                Vector2 b = ToCanvas(RiverPoints[i + 1]);
                AddThickLine(vh, a, b, 34f, new Color32(174, 218, 232, 255));
                AddThickLine(vh, a, b, 24f, new Color32(134, 198, 222, 255));
                AddDisc(vh, b, 12f, new Color32(134, 198, 222, 255), 14);
            }

            // 河上主桥面
            AddThickLine(vh, ToCanvas(new Vector2(0.38f, 0.53f)), ToCanvas(new Vector2(0.50f, 0.495f)), 13f, new Color32(252, 252, 250, 255));
            AddThickLine(vh, ToCanvas(new Vector2(0.24f, 0.30f)), ToCanvas(new Vector2(0.35f, 0.24f)), 11f, new Color32(252, 252, 250, 255));

            // 4. 点缀果树小圆点（增强果园辨识度）
            var treeDark = new Color32(143, 184, 122, 220);
            var treeLight = new Color32(169, 205, 146, 230);
            for (int i = 0; i < DecorativeTrees.Length; i++)
            {
                Vector2 p = ToCanvas(DecorativeTrees[i]);
                AddDisc(vh, p + new Vector2(1.5f, -2f), 6.2f, new Color32(115, 152, 98, 95), 10);
                AddDisc(vh, p, 5.8f, (i % 2 == 0) ? treeDark : treeLight, 10);
            }

            // 5. 指北针（右上角）
            Vector2 compassCenter = ToCanvas(new Vector2(0.93f, 0.85f));
            AddTriangle(vh,
                compassCenter + new Vector2(0f, 13f),
                compassCenter + new Vector2(-5.5f, -5f),
                compassCenter + new Vector2(0f, -1.5f),
                new Color32(44, 68, 58, 230));
            AddTriangle(vh,
                compassCenter + new Vector2(0f, 13f),
                compassCenter + new Vector2(0f, -1.5f),
                compassCenter + new Vector2(5.5f, -5f),
                new Color32(94, 118, 106, 210));

            if (scenario == null) return;

            // 6. 动态配送路线（一号车森林绿、二号车秭归橙）
            if (evaluation != null)
            {
                for (int v = 0; v < evaluation.vehicleRoutes.Count; v++)
                {
                    var route = evaluation.vehicleRoutes[v];
                    if (!route.isDispatched || route.stops.Count == 0) continue;

                    Color32 lineColor = route.vehicleId == 1
                        ? OrchardDispatchPalette.GreenPrimary
                        : OrchardDispatchPalette.OrangePrimary;
                    if (route.isOverCapacity)
                        lineColor = OrchardDispatchPalette.DangerRed;

                    var pts = new List<Vector2>(route.stops.Count + 2);
                    pts.Add(ToCanvas(scenario.depotMapPos));
                    for (int s = 0; s < route.stops.Count; s++)
                    {
                        int idx = route.stops[s].orderIndex;
                        if (idx >= 0 && idx < scenario.orders.Count)
                            pts.Add(ToCanvas(scenario.orders[idx].mapNormalizedPos));
                    }
                    pts.Add(ToCanvas(scenario.depotMapPos));

                    // 先画柔和白色外描边 + 虚线/实线主路径 + 方向箭头
                    float totalLen = 0f;
                    var segLens = new float[pts.Count - 1];
                    for (int i = 0; i < pts.Count - 1; i++)
                    {
                        Vector2 a = pts[i];
                        Vector2 b = pts[i + 1];
                        segLens[i] = Vector2.Distance(a, b);
                        totalLen += segLens[i];

                        bool isReturnLeg = (i == pts.Count - 2);
                        AddThickLine(vh, a, b, isReturnLeg ? 8.0f : 10.5f, new Color32(255, 255, 255, 235));
                        if (isReturnLeg)
                        {
                            AddDashedLine(vh, a, b, 4.8f, 12f, 8f, lineColor);
                        }
                        else
                        {
                            AddThickLine(vh, a, b, 5.8f, lineColor);
                            // 路径中点画小箭头标示方向
                            Vector2 mid = Vector2.Lerp(a, b, 0.54f);
                            Vector2 dir = (b - a).normalized;
                            AddChevron(vh, mid, dir, 8.6f, Color.white);
                        }
                    }

                    // 沿路线动态行驶的小货车亮点
                    if (totalLen > 1f)
                    {
                        float offset = (animPhase + v * 0.45f) % 1f;
                        float targetDist = offset * totalLen;
                        float acc = 0f;
                        Vector2 truckPos = pts[0];
                        for (int i = 0; i < segLens.Length; i++)
                        {
                            if (acc + segLens[i] >= targetDist && segLens[i] > 0.01f)
                            {
                                float t = (targetDist - acc) / segLens[i];
                                truckPos = Vector2.Lerp(pts[i], pts[i + 1], t);
                                break;
                            }
                            acc += segLens[i];
                        }
                        AddDisc(vh, truckPos, 8.2f, Color.white, 16);
                        AddDisc(vh, truckPos, 5.4f, lineColor, 16);
                    }
                }
            }

            // 7. 商户节点圆点（已分配按车辆上色，未分配显示灰白空心点）
            for (int j = 0; j < scenario.orders.Count; j++)
            {
                Vector2 p = ToCanvas(scenario.orders[j].mapNormalizedPos);
                Color32 pinColor = OrchardDispatchPalette.InkMuted;
                bool active = false;

                if (evaluation != null)
                {
                    for (int v = 0; v < evaluation.vehicleRoutes.Count; v++)
                    {
                        var r = evaluation.vehicleRoutes[v];
                        for (int s = 0; s < r.stops.Count; s++)
                        {
                            if (r.stops[s].orderIndex == j)
                            {
                                active = true;
                                pinColor = r.vehicleId == 1
                                    ? OrchardDispatchPalette.GreenPrimary
                                    : OrchardDispatchPalette.OrangePrimary;
                                if (r.stops[s].lateMinutes > 0.05f)
                                    pinColor = OrchardDispatchPalette.DangerRed;
                                break;
                            }
                        }
                        if (active) break;
                    }
                }

                AddDisc(vh, p + new Vector2(0f, -2f), active ? 10.5f : 8.5f, new Color32(25, 42, 34, 48), 16);
                AddDisc(vh, p, active ? 10.0f : 8.2f, Color.white, 18);
                AddDisc(vh, p, active ? 6.6f : 4.8f, pinColor, 18);
            }

            // 8. 合作社仓库中心点（深森绿 + 白环）
            Vector2 depot = ToCanvas(scenario.depotMapPos);
            AddDisc(vh, depot + new Vector2(0f, -2f), 12.5f, new Color32(20, 40, 32, 65), 20);
            AddDisc(vh, depot, 11.5f, Color.white, 20);
            AddDisc(vh, depot, 7.6f, OrchardDispatchPalette.DepotDark, 20);
        }

        private static void AddRect(VertexHelper vh, Rect r, Color32 c)
        {
            AddQuad(vh,
                new Vector2(r.xMin, r.yMin),
                new Vector2(r.xMax, r.yMin),
                new Vector2(r.xMax, r.yMax),
                new Vector2(r.xMin, r.yMax),
                c);
        }

        private static void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(a, col, Vector2.zero);
            vh.AddVert(b, col, Vector2.zero);
            vh.AddVert(c, col, Vector2.zero);
            vh.AddVert(d, col, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        private static void AddTriangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color32 col)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(a, col, Vector2.zero);
            vh.AddVert(b, col, Vector2.zero);
            vh.AddVert(c, col, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
        }

        private static void AddThickLine(VertexHelper vh, Vector2 a, Vector2 b, float width, Color32 col)
        {
            Vector2 diff = b - a;
            float len = diff.magnitude;
            if (len < 0.01f) return;
            Vector2 n = new Vector2(-diff.y, diff.x) / len * (width * 0.5f);
            AddQuad(vh, a - n, b - n, b + n, a + n, col);
        }

        private static void AddDashedLine(VertexHelper vh, Vector2 a, Vector2 b, float width, float dashLen, float gapLen, Color32 col)
        {
            Vector2 diff = b - a;
            float len = diff.magnitude;
            if (len < 0.01f) return;
            Vector2 dir = diff / len;
            float pos = 0f;
            while (pos < len)
            {
                float end = Mathf.Min(len, pos + dashLen);
                AddThickLine(vh, a + dir * pos, a + dir * end, width, col);
                pos += dashLen + gapLen;
            }
        }

        private static void AddChevron(VertexHelper vh, Vector2 tip, Vector2 dir, float size, Color32 col)
        {
            Vector2 perp = new Vector2(-dir.y, dir.x);
            Vector2 back = tip - dir * size;
            AddTriangle(vh, tip + dir * (size * 0.35f), back + perp * (size * 0.55f), back - perp * (size * 0.55f), col);
        }

        private static void AddDisc(VertexHelper vh, Vector2 center, float radius, Color32 col, int segments)
        {
            int centerIdx = vh.currentVertCount;
            vh.AddVert(center, col, Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                float ang = i * (Mathf.PI * 2f / segments);
                vh.AddVert(center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius, col, Vector2.zero);
            }
            for (int i = 0; i < segments; i++)
                vh.AddTriangle(centerIdx, centerIdx + 1 + i + 1, centerIdx + 1 + i);
        }
    }
}
