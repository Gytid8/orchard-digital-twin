using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace JinChengZhiNong.Orchard
{
    /// <summary>
    /// 秭归果园 3D 漫游相机控制器：
    /// - W / A / S / D（或方向键）：沿水平视角方向平滑移动
    /// - 按住鼠标右键拖动：平滑旋转视角（俯仰角自动限位防翻转）
    /// - Left Shift：按住加速漫游
    /// - Q / E：小幅升降高度
    /// - 自动基于地面 MeshCollider 贴地防穿模（自动忽略 Pick_* 果实碰撞体）
    /// </summary>
    public sealed class ZiguiOrchardCameraController : MonoBehaviour
    {
        [Header("移动参数")]
        public float moveSpeed = 5.5f;
        public float sprintMultiplier = 1.85f;
        public float verticalSpeed = 3.0f;
        public float moveDamping = 10f;

        [Header("鼠标右键视角参数")]
        public float lookSensitivity = 0.22f;
        public float minPitch = -65f;
        public float maxPitch = 75f;
        public float lookSmoothing = 18f;

        [Header("地形贴合与边界约束")]
        public bool followTerrainHeight = true;
        public float eyeHeight = 1.75f;
        public float minGroundClearance = 1.35f;
        public float maxExtraHeight = 10f;
        public Vector2 boundsX = new Vector2(-8f, 40f);
        public Vector2 boundsZ = new Vector2(-18f, 44f);

        private float targetYaw;
        private float targetPitch;
        private float currentYaw;
        private float currentPitch;
        private float extraHeightOffset;
        private Vector3 smoothedVelocity;
        private bool isDraggingLook;

        private void Start()
        {
            Vector3 euler = transform.eulerAngles;
            currentYaw = targetYaw = euler.y;
            currentPitch = targetPitch = NormalizePitch(euler.x);

            // Preserve initial entrance overview height as starting offset above terrain
            if (followTerrainHeight && TrySampleGroundY(transform.position, out float groundY))
            {
                extraHeightOffset = Mathf.Clamp(transform.position.y - (groundY + eyeHeight), 0f, maxExtraHeight);
            }
        }

        private void Update()
        {
            HandleRightMouseLook();
            HandleMovement();
        }

        private void HandleRightMouseLook()
        {
            bool rightDown = false;
            bool rightHeld = false;
            Vector2 lookDelta = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null)
            {
                rightDown = mouse.rightButton.wasPressedThisFrame;
                rightHeld = mouse.rightButton.isPressed;
                lookDelta = mouse.delta.ReadValue();
            }
#else
            rightDown = Input.GetMouseButtonDown(1);
            rightHeld = Input.GetMouseButton(1);
            lookDelta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 12f;
#endif
            if (rightDown)
            {
                // Avoid starting look drag when right-clicking over UI
                isDraggingLook = !(EventSystem.current && EventSystem.current.IsPointerOverGameObject());
            }
            if (!rightHeld)
            {
                isDraggingLook = false;
            }

            if (isDraggingLook)
            {
                targetYaw += lookDelta.x * lookSensitivity;
                targetPitch = Mathf.Clamp(targetPitch - lookDelta.y * lookSensitivity, minPitch, maxPitch);
            }

            float k = 1f - Mathf.Exp(-lookSmoothing * Time.unscaledDeltaTime);
            currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, k);
            currentPitch = Mathf.Lerp(currentPitch, targetPitch, k);
            transform.rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
        }

        private void HandleMovement()
        {
            float moveX = 0f;
            float moveZ = 0f;
            float moveY = 0f;
            bool sprint = false;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveZ += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveZ -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveX += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveX -= 1f;
                if (kb.eKey.isPressed) moveY += 1f;
                if (kb.qKey.isPressed) moveY -= 1f;
                sprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            }
#else
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) moveZ += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) moveZ -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) moveX += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) moveX -= 1f;
            if (Input.GetKey(KeyCode.E)) moveY += 1f;
            if (Input.GetKey(KeyCode.Q)) moveY -= 1f;
            sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif

            Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward).normalized;

            Vector3 inputDir = flatForward * moveZ + flatRight * moveX;
            if (inputDir.sqrMagnitude > 1f) inputDir.Normalize();

            float speed = moveSpeed * (sprint ? sprintMultiplier : 1f);
            Vector3 desiredVel = inputDir * speed;
            float smooth = 1f - Mathf.Exp(-moveDamping * Time.unscaledDeltaTime);
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, desiredVel, smooth);

            Vector3 nextPos = transform.position + smoothedVelocity * Time.unscaledDeltaTime;
            nextPos.x = Mathf.Clamp(nextPos.x, boundsX.x, boundsX.y);
            nextPos.z = Mathf.Clamp(nextPos.z, boundsZ.x, boundsZ.y);

            if (Mathf.Abs(moveY) > 0.01f)
            {
                extraHeightOffset = Mathf.Clamp(extraHeightOffset + moveY * verticalSpeed * Time.unscaledDeltaTime, -0.35f, maxExtraHeight);
            }
            else if (inputDir.sqrMagnitude > 0.01f && extraHeightOffset > 0.05f)
            {
                // Gently ease from elevated entrance overview down toward eye height while walking
                extraHeightOffset = Mathf.Lerp(extraHeightOffset, 0f, Time.unscaledDeltaTime * 0.9f);
            }

            if (followTerrainHeight && TrySampleGroundY(nextPos, out float groundY))
            {
                float targetY = Mathf.Max(groundY + minGroundClearance, groundY + eyeHeight + extraHeightOffset);
                nextPos.y = Mathf.Lerp(transform.position.y, targetY, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
            }
            else
            {
                nextPos.y = Mathf.Clamp(nextPos.y + moveY * verticalSpeed * Time.unscaledDeltaTime, 1.2f, 18f);
            }

            transform.position = nextPos;
        }

        private static bool TrySampleGroundY(Vector3 pos, out float groundY)
        {
            Vector3 origin = new Vector3(pos.x, pos.y + 12f, pos.z);
            var hits = Physics.RaycastAll(origin, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.NegativeInfinity;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (!col) continue;
                // Skip individual Pick_* fruit sphere colliders so camera doesn't jump onto fruit
                if (col.name.StartsWith("Pick_", System.StringComparison.Ordinal)) continue;
                if (hits[i].point.y > bestY && hits[i].point.y <= pos.y + 3.5f)
                {
                    bestY = hits[i].point.y;
                    found = true;
                }
            }

            groundY = bestY;
            return found;
        }

        private static float NormalizePitch(float angle)
        {
            if (angle > 180f) angle -= 360f;
            return Mathf.Clamp(angle, -85f, 85f);
        }
    }
}
