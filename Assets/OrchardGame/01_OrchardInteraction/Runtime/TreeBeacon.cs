using UnityEngine;
using UnityEngine.UI;

namespace JinChengZhiNong.Orchard.Interaction
{
    // A non-interactive marker in 05's overlay. The original meshes and materials stay untouched.
    public sealed class TreeBeacon : MaskableGraphic
    {
        static readonly Color32 Forest = new Color32(19, 64, 46, 245);
        static readonly Color32 Gold = new Color32(255, 185, 49, 255);
        static readonly Color32 Cream = new Color32(255, 248, 213, 255);
        bool hot;
        Text label;

        internal static TreeBeacon Create(RectTransform parent, string id)
        {
            var go = new GameObject("Tree " + id, typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(parent, false);
            var beacon = go.AddComponent<TreeBeacon>();
            beacon.raycastTarget = false;
            var text = new GameObject("ID", typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(go.transform, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 24;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.color = Cream;
            text.text = id;
            beacon.label = text;
            return beacon;
        }

        internal void Place(Rect area)
        {
            gameObject.SetActive(area.width > 0);
            if (!gameObject.activeSelf) return;
            // Overlay covers the canvas. Anchors remain valid during the frame that 06 resets the camera.
            var viewport = canvas.rootCanvas.pixelRect;
            rectTransform.anchorMin = Rect.PointToNormalized(viewport, area.min);
            rectTransform.anchorMax = Rect.PointToNormalized(viewport, area.max);
            rectTransform.anchoredPosition = Vector2.zero;
            rectTransform.sizeDelta = Vector2.one * 20;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, 1);
            label.rectTransform.sizeDelta = new Vector2(88, 42);
            label.rectTransform.anchoredPosition = new Vector2(0, 38);
        }

        internal void Highlight(bool value)
        {
            if (hot == value) return;
            hot = value;
            label.color = hot ? Forest : Cream;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect.size * .5f;
            var top = new Vector2(0, r.y + 38);
            for (int i = 0; i < 4; ++i)
            {
                float start = 20 + i * 90;
                Arc(vh, r, start, 50, hot ? 12 : 8, new Color32(43, 41, 15, 88));
                Arc(vh, r, start, 50, hot ? 7 : 4, hot ? Gold : Cream);
            }
            var fill = hot ? Gold : Forest;
            Quad(vh, top + new Vector2(-12,-18), top + new Vector2(0,-32),
                top + new Vector2(12,-18), top, fill);
            Pill(vh, top, 23, Cream);
            Pill(vh, top, 20, fill);
        }

        static Vector2 Direction(float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        static void Arc(VertexHelper vh, Vector2 radius, float start, float span, float width, Color32 tint)
        {
            var d = Direction(start);
            var delta = Vector2.one * (width * .5f);
            for (int i = 1; i <= 28; i++)
            {
                var next = Direction(start + span * i / 28);
                Quad(vh, d * (radius - delta), d * (radius + delta),
                    next * (radius + delta), next * (radius - delta), tint);
                d = next;
            }
        }

        static void Pill(VertexHelper vh, Vector2 center, float radius, Color32 tint)
        {
            var a = center - Vector2.right * 22;
            var b = center + Vector2.right * 22;
            var v = Vector2.up * radius;
            Quad(vh, a - v, b - v, b + v, a + v, tint);
            for (int i = 0; i < 16; i++)
            {
                var p = Direction(-90 + i * 11.25f) * radius;
                var q = Direction(-90 + (i + 1) * 11.25f) * radius;
                Quad(vh, b, b + p, b + q, b, tint);
                Quad(vh, a, a - p, a - q, a, tint);
            }
        }

        static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, tint, Vector2.zero);
            vh.AddVert(b, tint, Vector2.zero);
            vh.AddVert(c, tint, Vector2.zero);
            vh.AddVert(d, tint, Vector2.zero);
            vh.AddTriangle(i, i+1, i+2);
            vh.AddTriangle(i, i+2, i+3);
        }
    }
}
