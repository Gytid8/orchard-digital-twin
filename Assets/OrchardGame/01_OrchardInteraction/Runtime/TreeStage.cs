using System;
using System.Collections.Generic;
using JinChengZhiNong.Orchard.Shared;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace JinChengZhiNong.Orchard.Interaction
{
    [DisallowMultipleComponent]
    public sealed class TreeStage : MonoBehaviour, ITreeStage
    {
        [Serializable]
        public struct Anchor
        {
            public string id, path;
            public Vector3 eye, target;
            public float lift;
        }

        [SerializeField] Anchor[] anchors = Array.Empty<Anchor>();
        [SerializeField] Shader pickShader;
        [SerializeField, Min(.1f)] float duration = 1;
        readonly List<Anchor> candidates = new List<Anchor>();
        readonly List<TreeBeacon> markers = new List<TreeBeacon>();
        readonly List<RaycastResult> hits = new List<RaycastResult>();
        Session session;
        TreeVisibility visibility;
        Action<string> onFocused;
        PointerEventData pointer;
        Vector3 start;
        Quaternion rotation;
        float elapsed;
        int selected = -1, hover = -1;
        const string Prompt = "点击橙树开始标注";

#if UNITY_EDITOR
        public void Configure(Anchor[] data, Shader shader)
        {
            anchors = data;
            pickShader = shader;
        }
#endif

        public void Begin(Session context, string[] allowedTreeIds, Action<string> callback)
        {
            Stop();
            session = context;
            if (context == null || !context.camera || !context.orchardRoot || callback == null ||
                !pickShader || !pickShader.isSupported || !isActiveAndEnabled)
            {
                Report("果园未就绪，请检查相机、果园根节点、选树组件和回调");
                return;
            }

            var allowed = new HashSet<string>(allowedTreeIds ?? Array.Empty<string>(), StringComparer.Ordinal);
            var trees = new List<Transform>();
            foreach (var anchor in anchors)
            {
                if (!allowed.Contains(anchor.id)) continue;
                var tree = context.orchardRoot.Find(anchor.path);
                if (!tree || !tree.gameObject.activeInHierarchy) continue;
                candidates.Add(anchor);
                trees.Add(tree);
            }
            if (trees.Count == 0)
            {
                Report(allowed.Count == 0 ? "暂无可标注图片，请检查图库" : "未找到对应橙树，请检查树号和果园索引");
                return;
            }
            onFocused = callback;
            if (context.slots?.overlay)
                foreach (var item in candidates)
                    markers.Add(TreeBeacon.Create(context.slots.overlay, item.id));
            visibility = new TreeVisibility(pickShader, context.orchardRoot, trees);
            Refresh();
        }

        void Report(string message)
        {
            Debug.LogWarning("[TreeStage] " + message, this);
            session?.slots?.setHint?.Invoke(message);
        }

        void Refresh()
        {
            if (!visibility.Refresh(session.camera, session.orchardRoot)) return;
            var regions = visibility.Regions(candidates.Count);
            bool visible = false;
            for (int i = 0; i < regions.Length; i++)
            {
                visible |= regions[i].width > 0;
                if (i < markers.Count && markers[i]) markers[i].Place(regions[i]);
            }
            session.slots?.setHint?.Invoke(visible ? Prompt : "可选橙树不在视野内，请检查入口机位");
        }

        void Update()
        {
            if (onFocused == null) return;
            if (!session.orchardRoot || !session.camera)
            {
                var hint = session.slots?.setHint;
                Stop();
                hint?.Invoke("果园或相机已移除，请重新进入");
                return;
            }
            if (selected >= 0)
            {
                Advance(Time.unscaledDeltaTime);
                return;
            }
            Refresh();
#if ENABLE_INPUT_SYSTEM
            var touch = Touchscreen.current?.primaryTouch;
            if (touch != null && (touch.press.isPressed || touch.press.wasPressedThisFrame))
                HandlePointer(touch.position.ReadValue(), touch.press.wasPressedThisFrame);
            else if (Mouse.current != null)
                HandlePointer(Mouse.current.position.ReadValue(), Mouse.current.leftButton.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.touchCount > 0)
            {
                var finger = Input.GetTouch(0);
                HandlePointer(finger.position, finger.phase == UnityEngine.TouchPhase.Began);
            }
            else HandlePointer(Input.mousePosition, Input.GetMouseButtonDown(0));
#endif
        }

        bool OverUI(Vector2 position)
        {
            var system = EventSystem.current;
            if (!system) return false;
            pointer ??= new PointerEventData(system);
            pointer.Reset();
            pointer.position = position;
            system.RaycastAll(pointer, hits);
            foreach (var hit in hits)
            {
                if (!(hit.module is GraphicRaycaster)) continue;
                var target = hit.gameObject;
                if (ExecuteEvents.GetEventHandler<IPointerClickHandler>(target) ||
                    ExecuteEvents.GetEventHandler<IPointerDownHandler>(target) ||
                    ExecuteEvents.GetEventHandler<IDragHandler>(target)) return true;
                var graphic = target.GetComponent<Graphic>();
                if (graphic && graphic.color.a * graphic.canvasRenderer.GetInheritedAlpha() > .001f)
                    return true;
            }
            return false;
        }

        void HandlePointer(Vector2 point, bool pressed)
        {
            if (selected >= 0 || onFocused == null) return;
            int next = OverUI(point) ? -1 : visibility.Pick(point);
            if (next >= candidates.Count) next = -1;
            if (next != hover)
            {
                hover = next;
                for (int i = 0; i < markers.Count; i++)
                    if (markers[i]) markers[i].Highlight(i == hover);
                session.slots?.setHint?.Invoke(hover < 0 ? Prompt : candidates[hover].id + "  ·  " + Prompt);
            }
            if (!pressed || next < 0) return;
            selected = next;
            var root = session.orchardRoot;
            var cam = session.camera.transform;
            start = root.InverseTransformPoint(cam.position);
            rotation = Quaternion.Inverse(root.rotation) * cam.rotation;
            elapsed = 0;
            session.slots?.setHint?.Invoke("正在靠近 " + candidates[next].id + " 橙树");
            ClearVisuals();
        }

        void Advance(float seconds)
        {
            elapsed += seconds;
            float t = Mathf.SmoothStep(0, 1, elapsed / Mathf.Max(.1f, duration));
            var anchor = candidates[selected];
            var root = session.orchardRoot;
            var local = Vector3.Lerp(start, anchor.eye, t) + Vector3.up * (4 * t * (1-t) * anchor.lift);
            var endRotation = Quaternion.LookRotation(root.TransformVector(anchor.target - anchor.eye), root.up);
            session.camera.transform.SetPositionAndRotation(root.TransformPoint(local),
                Quaternion.Slerp(root.rotation * rotation, endRotation, t));
            if (t < 1) return;

            // Clear first. The callback is allowed to stop this stage or begin a new round immediately.
            var complete = onFocused;
            onFocused = null;
            complete(anchor.id);
        }

        void ClearVisuals()
        {
            visibility?.Dispose();
            visibility = null;
            foreach (var marker in markers)
                if (marker)
                {
                    marker.gameObject.SetActive(false);
                    Destroy(marker.gameObject);
                }
            markers.Clear();
        }

        public void Stop()
        {
            onFocused = null;
            ClearVisuals();
            candidates.Clear();
            selected = hover = -1;
            hits.Clear();
            pointer = null;
            var hint = session?.slots?.setHint;
            session = null;
            hint?.Invoke(string.Empty);
        }

        void OnDisable() => Stop();
    }
}
