using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using JinChengZhiNong.Orchard.Shared;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace JinChengZhiNong.Orchard.Annotation.Editor
{
    public static class AnnotationChecks
    {
        static void Check(bool valid, string what)
        {
            if (!valid) throw new InvalidDataException("02 检查失败 " + what);
        }

        static Sprite Load(string name)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(AnnotationAssets.Images + name + ".png");
            Check(sprite && sprite.texture && sprite.rect.width > 0, name);
            return sprite;
        }

        [MenuItem("金橙智农/02 标注/校验图库与交互")]
        public static void Run()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请先退出播放模式。");
            var rows = File.ReadLines("Orchard/Data/Fruit.csv").Skip(1).Where(s => s.Length > 0)
                .Select(s => s.Split(',')).ToDictionary(c => c[1], c => c[0]);
            var ids = new HashSet<string>();
            var images = new HashSet<string>();
            var rounds = AnnotationAssets.Read();
            Check(rounds.Length > 0, "空图库");
            foreach (var r in rounds)
            {
                Check(images.Add(r.imageId) && r.fruits.Length > 0, r.imageId);
                r.photo = Load(r.imageId);
                var size = r.photo.rect.size;
                foreach (var f in r.fruits)
                {
                    Check(rows.TryGetValue(f.fruitId, out string tree) && tree == r.treeId &&
                          f.treeId == tree && f.imageId == r.imageId && ids.Add(f.fruitId), f.fruitId);
                    Check((uint)f.grade <= 4 && f.variant == 0, f.fruitId + " grade/variant");
                    Check(f.x >= 0 && f.y >= 0 && f.w > 0 && f.h > 0 &&
                          f.x + f.w <= 1 && f.y + f.h <= 1, f.fruitId + " bounds");
                    var crop = Load("Cutouts/" + f.fruitId);
                    Check(crop.rect.width == Mathf.RoundToInt(size.x * f.w) &&
                          crop.rect.height == Mathf.RoundToInt(size.y * f.h), f.fruitId + " crop");
                }
            }
            foreach (var size in new[] { new Vector2(1280,720), new Vector2(1920,1080), new Vector2(1600,1000) })
                Exercise(rounds, size);
            Debug.Log($"02 PASS {images.Count} rounds, {ids.Count} unique sprites, {images.Count * 3} interactions");
        }

        static void Click(RectTransform image, float x, float y)
        {
            var r = image.rect;
            var e = new PointerEventData(null) {
                position = image.TransformPoint(new Vector3(r.xMin + x * r.width, r.yMax - y * r.height))
            };
            ExecuteEvents.Execute(image.gameObject, e, ExecuteEvents.pointerClickHandler);
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            return rt;
        }

        static void Exercise(Round[] rounds, Vector2 size)
        {
            var root = Rect("02 temporary host", null);
            root.gameObject.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AnnotationAssets.Prefab);
                var stage = Object.Instantiate(prefab, root).GetComponent<IAnnotationStage>();
                var body = Rect("Body", root);
                body.sizeDelta = size;
                int count = -1, total = -1, callbacks = 0;
                string hint = null;
                var ui = new Slots {
                    body = body, primary = Rect("Confirm", root).gameObject.AddComponent<Button>(),
                    secondary = Rect("Undo", root).gameObject.AddComponent<Button>(),
                    setHint = s => hint = s, setProgress = (a,b) => { count = a; total = b; }
                };
                var session = new Session { slots = ui };
                foreach (var r in rounds)
                {
                    int before = callbacks;
                    string[] result = null;
                    stage.Begin(session, r, a => { result = a; callbacks++; });
                    Canvas.ForceUpdateCanvases();
                    var photo = (RectTransform)body.GetChild(0);
                    var expected = r.photo.rect.size;
                    expected *= Mathf.Min(size.x / expected.x, size.y / expected.y);
                    Check(body.childCount == 1 && photo.childCount == 0 && count == 0 &&
                          total == r.fruits.Length && !ui.primary.interactable && !ui.secondary.interactable,
                          r.imageId + " reset");
                    Check(Vector2.Distance(photo.rect.size, expected) < .05f, "fit " + photo.rect.size);
                    ui.primary.onClick.Invoke();
                    ui.secondary.onClick.Invoke();
                    var originalHint = hint;
                    Click(photo, -.01f, .5f);
                    Click(photo, .5f, 1.01f);
                    Check(count == 0 && hint == originalHint && callbacks == before, "outside");
                    Click(photo, .001f, .001f);
                    Check(count == 0 && hint != originalHint, "empty");
                    var edge = r.fruits.OrderBy(f => Mathf.Min(f.x, f.y, 1-f.x-f.w, 1-f.y-f.h)).First();
                    for (int i = 0; i < 2; i++) Click(photo, edge.x + edge.w * .5f, edge.y + edge.h * .5f);
                    Check(count == 1 && photo.childCount == 1 && ui.secondary.interactable &&
                          !ui.primary.interactable && hint.Contains("已经"), "duplicate");
                    ui.secondary.onClick.Invoke();
                    Check(count == 0 && photo.childCount == 0, "undo");
                    foreach (var f in r.fruits)
                    {
                        Click(photo, f.x + f.w/2, f.y + f.h/2);
                        var box = (RectTransform)photo.GetChild(count - 1);
                        var rect = photo.rect;
                        var center = new Vector2(rect.xMin + (f.x + f.w/2)*rect.width,
                            rect.yMin + (1 - f.y - f.h/2)*rect.height);
                        Check(Vector2.Distance(box.localPosition, center) < .05f &&
                              Vector2.Distance(box.rect.size, new Vector2(f.w*rect.width, f.h*rect.height)) < .05f,
                              f.fruitId + " box");
                    }
                    Check(count == total && ui.primary.interactable && result == null, "all");
                    ui.secondary.onClick.Invoke();
                    Check(!ui.primary.interactable && count == total - 1, "undo last");
                    var last = r.fruits.Last();
                    Click(photo, last.x+last.w/2, last.y+last.h/2);
                    ui.primary.onClick.Invoke();
                    ui.primary.onClick.Invoke();
                    Check(callbacks == before + 1 && result.SequenceEqual(r.fruits.Select(f => f.fruitId)), "confirm once");
                }
                stage.Stop();
                stage.Stop();
                ui.primary.onClick.Invoke();
                Check(body.childCount == 0 && callbacks == rounds.Length, "stop");
                // Test overlap with temporary boxes and real CSV IDs, without changing the catalog.
                var first = rounds[0];
                var overlap = new Round { treeId = first.treeId, imageId = first.imageId, photo = first.photo,
                    fruits = first.fruits.Take(2).Select((f,i) => new Fruit {
                        fruitId = f.fruitId, treeId = first.treeId, imageId = first.imageId,
                        x = .2f + i*.12f, y = .3f, w = .3f, h = .3f }).ToArray() };
                string[] selected = null;
                stage.Begin(session, overlap, a => selected = a);
                var target = (RectTransform)body.GetChild(0);
                Click(target, .46f, .45f);
                Click(target, .46f, .45f);
                Check(count == 1, "overlap duplicate");
                Click(target, .35f, .45f);
                ui.primary.onClick.Invoke();
                Check(selected != null && selected[0] == overlap.fruits[1].fruitId, "overlap nearest");
                stage.Stop();
                Check(!body.GetComponentInChildren<AnnotationPhoto>(), "release");
                Debug.Log($"02 PASS {size.x}x{size.y} count={callbacks} fit, empty, duplicate, undo, boxes, reset, confirm, stop, overlap");
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
    }
}

