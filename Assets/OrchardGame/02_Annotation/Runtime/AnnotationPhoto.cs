using System;
using JinChengZhiNong.Orchard.Shared;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JinChengZhiNong.Orchard.Annotation
{
    // The fitted Image is both the raycast target and the coordinate space for all marks.
    [RequireComponent(typeof(Image))]
    public sealed class AnnotationPhoto : MonoBehaviour, IPointerClickHandler
    {
        internal Action<Vector2> clicked;

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || clicked == null) return;
            var t = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(t, e.position,
                e.pressEventCamera, out var point)) return;
            var r = t.rect;
            if (r.width <= 0 || r.height <= 0 || !r.Contains(point)) return;
            clicked(new Vector2((point.x - r.xMin) / r.width, (r.yMax - point.y) / r.height));
        }

        static RectTransform Child(Transform parent, string label, Vector2 min, Vector2 max)
        {
            var t = (RectTransform)new GameObject(label, typeof(RectTransform)).transform;
            t.SetParent(parent, false);
            t.anchorMin = min;
            t.anchorMax = max;
            t.offsetMin = t.offsetMax = Vector2.zero;
            return t;
        }

        static void Paint(RectTransform t, Color color)
        {
            var image = t.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        static void Border(RectTransform box, float width, Color color)
        {
            for (int i = 0; i < 4; i++)
            {
                bool vertical = i < 2;
                float side = i % 2;
                var edge = Child(box, "Edge", vertical ? new Vector2(side, 0) : new Vector2(0, side),
                    vertical ? new Vector2(side, 1) : new Vector2(1, side));
                edge.sizeDelta = Vector2.one * width;
                Paint(edge, color);
            }
        }

        internal GameObject Draw(Fruit f, int number)
        {
            var box = Child(transform, "Mark " + number, new Vector2(f.x, 1 - f.y - f.h),
                new Vector2(f.x + f.w, 1 - f.y));
            Color dark = new Color32(11, 69, 51, 255);
            Color cream = new Color32(255, 246, 202, 255);
            Border(box, 6, dark);
            Border(box, 3, cream);

            var badge = Child(box, "Badge", Vector2.up, Vector2.up);
            badge.pivot = Vector2.up;
            badge.sizeDelta = new Vector2(34, 29);
            badge.anchoredPosition = new Vector2(-3, 3);
            Paint(badge, dark);
            var text = Child(badge, "Number", Vector2.zero, Vector2.one).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 19;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = cream;
            text.raycastTarget = false;
            text.text = number.ToString();
            return box.gameObject;
        }
    }
}
