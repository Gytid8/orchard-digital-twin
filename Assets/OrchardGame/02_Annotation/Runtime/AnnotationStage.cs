using System;
using System.Collections.Generic;
using JinChengZhiNong.Orchard.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace JinChengZhiNong.Orchard.Annotation
{
    [DisallowMultipleComponent]
    public sealed class AnnotationStage : MonoBehaviour, IAnnotationStage
    {
        readonly List<int> order = new List<int>();
        readonly List<GameObject> boxes = new List<GameObject>();
        Slots slots;
        Round round;
        AnnotationPhoto photo;
        Action<string[]> completed;

        public void Begin(Session session, Round next, Action<string[]> onMarked)
        {
            Stop();
            var ui = session?.slots;
            if (ui == null || !ui.body || !ui.primary || !ui.secondary || ui.primary == ui.secondary)
                throw new ArgumentException("02 需要图片区域、确认和撤销按钮。", nameof(session));
            if (onMarked == null) throw new ArgumentNullException(nameof(onMarked));
            ui.primary.interactable = ui.secondary.interactable = false;
            if (!Valid(next))
            {
                ui.setHint?.Invoke("图片或标注数据不完整，请重新载入本图。");
                throw new ArgumentException("02 无法载入轮次 " + next?.imageId, nameof(next));
            }

            slots = ui;
            round = next;
            completed = onMarked;
            var go = new GameObject("Annotation Photo", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(ui.body, false);
            go.GetComponent<Image>().sprite = next.photo;
            var fit = go.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = next.photo.rect.width / next.photo.rect.height;
            photo = go.AddComponent<AnnotationPhoto>();
            photo.clicked = Mark;
            ui.primary.onClick.AddListener(Confirm);
            ui.secondary.onClick.AddListener(Undo);
            ui.setTitle?.Invoke("人工标注 · " + next.treeId);
            Refresh();
        }

        static bool Valid(Round data)
        {
            if (data == null || !data.photo || data.fruits == null || data.fruits.Length == 0)
                return false;
            var ids = new HashSet<string>();
            foreach (var f in data.fruits)
                if (f == null || string.IsNullOrWhiteSpace(f.fruitId) || !ids.Add(f.fruitId)
                    || f.treeId != data.treeId || f.imageId != data.imageId
                    || !(f.w > 0 && f.h > 0 && f.x >= 0 && f.y >= 0
                        && f.x + f.w <= 1.000001f && f.y + f.h <= 1.000001f))
                    return false;
            return true;
        }

        void Mark(Vector2 p)
        {
            if (completed == null) return;
            int hit = -1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < round.fruits.Length; i++)
            {
                var f = round.fruits[i];
                float u = (p.x - f.x) / f.w, v = (p.y - f.y) / f.h;
                if (u < 0 || u > 1 || v < 0 || v > 1) continue;
                // A click inside the fitted ellipse wins over a corner of another box.
                float dx = u * 2 - 1, dy = v * 2 - 1;
                float distance = dx * dx + dy * dy;
                if (distance >= best) continue;
                best = distance;
                hit = i;
            }
            if (hit < 0)
            {
                slots.setHint?.Invoke("这里没有橙子，请点一下果实。");
                return;
            }
            if (order.Contains(hit))
            {
                slots.setHint?.Invoke("这颗已经标过了。");
                return;
            }
            order.Add(hit);
            boxes.Add(photo.Draw(round.fruits[hit], order.Count));
            Refresh();
        }

        void Undo()
        {
            if (completed == null || order.Count == 0) return;
            int last = order.Count - 1;
            Release(boxes[last]);
            boxes.RemoveAt(last);
            order.RemoveAt(last);
            Refresh();
        }

        void Refresh()
        {
            int total = round.fruits.Length;
            slots.secondary.interactable = order.Count > 0;
            slots.primary.interactable = order.Count == total;
            slots.setProgress?.Invoke(order.Count, total);
            slots.setHint?.Invoke(order.Count == total
                ? "本图已标全，检查后点击「确认本图」。"
                : "点击图中的橙子，每颗只需标一次。");
        }

        void Confirm()
        {
            if (completed == null || order.Count != round.fruits.Length) return;
            var callback = completed;
            completed = null; // The callback may synchronously open another round.
            slots.primary.interactable = slots.secondary.interactable = false;
            var ids = new string[order.Count];
            for (int i = 0; i < ids.Length; i++) ids[i] = round.fruits[order[i]].fruitId;
            callback(ids);
        }

        static void Release(GameObject go)
        {
            go.SetActive(false);
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        public void Stop()
        {
            completed = null;
            if (slots != null)
            {
                if (slots.primary) slots.primary.onClick.RemoveListener(Confirm);
                if (slots.secondary) slots.secondary.onClick.RemoveListener(Undo);
            }
            if (photo)
            {
                photo.clicked = null;
                Release(photo.gameObject);
            }
            photo = null;
            slots = null;
            round = null;
            order.Clear();
            boxes.Clear();
        }

        void OnDisable() => Stop();
    }
}

