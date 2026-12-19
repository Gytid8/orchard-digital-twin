using System;
using System.Reflection;
using UnityEngine;

namespace JinChengZhiNong.Dispatch
{
    /// <summary>
    /// 与队友 3D 发运包（CitrusDispatch.DispatchCycle）的零耦合反射桥接层。
    /// 即使目标工程尚未导入 Assets/CitrusDispatch/，本模块仍可零报错编译并优雅降级为纯看板模式；
    /// 一旦场景中存在 DispatchLine（挂有 DispatchCycle 组件），即自动接管播放、加速与进度回调。
    /// </summary>
    public sealed class CitrusDispatchBridge
    {
        public const float CycleLengthSeconds = 29f;
        public const float DepartedSeconds = 21.5f;

        private const string DispatchTypeName = "CitrusDispatch.DispatchCycle";

        private MonoBehaviour targetComponent;
        private Type targetType;
        private FieldInfo speedField;
        private FieldInfo autoplayField;
        private FieldInfo loopField;
        private FieldInfo startSecondsField;
        private PropertyInfo elapsedProp;
        private PropertyInfo finishedProp;
        private PropertyInfo hasDepartedProp;
        private MethodInfo restartMethod;

        public bool HasDispatchScene => targetComponent != null;

        public Transform Origin => targetComponent ? targetComponent.transform : null;

        public void Pause(bool paused)
        {
            if (targetComponent) autoplayField?.SetValue(targetComponent, !paused);
        }

        public bool IsPlaying
        {
            get
            {
                if (!targetComponent || autoplayField == null) return false;
                return (bool)autoplayField.GetValue(targetComponent);
            }
        }

        public float TotalSeconds => CycleLengthSeconds;

        public float ElapsedSeconds
        {
            get
            {
                if (!targetComponent || elapsedProp == null) return 0f;
                return Convert.ToSingle(elapsedProp.GetValue(targetComponent));
            }
        }

        public float NormalizedProgress => Mathf.Clamp01(ElapsedSeconds / TotalSeconds);

        public bool HasDeparted
        {
            get
            {
                if (!targetComponent) return false;
                if (hasDepartedProp != null) return (bool)hasDepartedProp.GetValue(targetComponent);
                return ElapsedSeconds >= DepartedSeconds;
            }
        }

        public bool IsFinished
        {
            get
            {
                if (!targetComponent) return true;
                if (finishedProp != null) return (bool)finishedProp.GetValue(targetComponent);
                return ElapsedSeconds >= TotalSeconds;
            }
        }

        /// <summary>
        /// 在当前场景中查找 CitrusDispatch.DispatchCycle 并重置到 t=0 待命状态（关闭自动播放与循环）
        /// </summary>
        public bool TryBindSceneDispatch(float defaultSpeed = 1.5f)
        {
            ClearBinding();

            MonoBehaviour[] all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            for (int i = 0; i < all.Length; i++)
            {
                var mb = all[i];
                if (!mb) continue;
                var type = mb.GetType();
                if (!string.Equals(type.FullName, DispatchTypeName, StringComparison.Ordinal)) continue;

                targetComponent = mb;
                targetType = type;

                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
                speedField = type.GetField("speed", flags);
                autoplayField = type.GetField("autoplay", flags);
                loopField = type.GetField("loop", flags);
                startSecondsField = type.GetField("startSeconds", flags);
                elapsedProp = type.GetProperty("Elapsed", flags);
                finishedProp = type.GetProperty("Finished", flags);
                hasDepartedProp = type.GetProperty("HasDeparted", flags);
                restartMethod = type.GetMethod("Restart", flags, null, Type.EmptyTypes, null);

                // 确保待命时不会自己抢跑或无限循环
                autoplayField?.SetValue(targetComponent, false);
                loopField?.SetValue(targetComponent, false);
                startSecondsField?.SetValue(targetComponent, 0f);
                speedField?.SetValue(targetComponent, Mathf.Max(0.1f, defaultSpeed));
                restartMethod?.Invoke(targetComponent, null);

                Debug.Log($"[金橙智农·3D发运] 已成功绑定场景中的 {type.FullName}（对象：{mb.name}），待命就绪。");
                return true;
            }

            return false;
        }

        public void StartPlayback(float speed)
        {
            if (!targetComponent) return;
            loopField?.SetValue(targetComponent, false);
            startSecondsField?.SetValue(targetComponent, 0f);
            speedField?.SetValue(targetComponent, Mathf.Max(0.1f, speed));
            restartMethod?.Invoke(targetComponent, null);
            autoplayField?.SetValue(targetComponent, true);
        }

        public void SetPlaybackSpeed(float speed)
        {
            if (!targetComponent) return;
            speedField?.SetValue(targetComponent, Mathf.Max(0.1f, speed));
        }

        public void StopAndReset()
        {
            if (!targetComponent) return;
            autoplayField?.SetValue(targetComponent, false);
            startSecondsField?.SetValue(targetComponent, 0f);
            restartMethod?.Invoke(targetComponent, null);
        }

        public string GetCurrentPhaseLabel()
        {
            float s = ElapsedSeconds;
            if (s < 12f) return "1/3  智能分选中心码垛与托盘汇集…";
            if (s < 19.3f) return "2/3  搬运车举升托盘送入货车车厢…";
            if (s < 21.55f) return "3/3  卷帘门关闭 · 信号转绿准备发车…";
            return "3/3  货车已发车驶离园区！";
        }

        private void ClearBinding()
        {
            targetComponent = null;
            targetType = null;
            speedField = null;
            autoplayField = null;
            loopField = null;
            startSecondsField = null;
            elapsedProp = null;
            finishedProp = null;
            hasDepartedProp = null;
            restartMethod = null;
        }
    }
}
