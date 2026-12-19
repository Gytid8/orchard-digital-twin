using System;
using UnityEngine;
using UnityEngine.UI;

namespace JinChengZhiNong.Orchard.Shared
{
    public enum Grade { Premium = 0, First = 1, Second = 2, Processing = 3, Reject = 4 }
    public enum Page { Orchard, Annotation, Classification, AI, Factory, Settlement }

    [Serializable] public class Fruit
    {
        public string fruitId, treeId, imageId;
        public float x, y, w, h;
        public Grade grade;
        public int variant;
        public Sprite cutout;
    }
    [Serializable] public class Round
    {
        public string treeId, imageId;
        public Sprite photo;
        public Fruit[] fruits;
    }
    [Serializable] public class Choice
    {
        public string fruitId;
        public Grade firstGrade, finalGrade;
        public int attempts;
    }
    [Serializable] public class Result
    {
        public int[] counts;
        public int correct, total;
        public float seconds;
        public long revenueFen;
        public bool simulated;
    }
    [Serializable] public class Batch
    {
        public string batchId, treeId;
        public Round[] rounds;
        public Choice[] manual, ai;
        public Result manualResult, aiResult;
    }
    public class Slots
    {
        public RectTransform body, side, overlay;
        public Button primary, secondary;
        public Action<string> setTitle, setHint;
        public Action<int, int> setProgress;
    }
    public interface IOrchardUI
    {
        Slots Open(Page page, string primaryText, string secondaryText);
        void Close();
    }
    public class Session
    {
        public Transform orchardRoot;
        public Camera camera;
        public Slots slots;
    }
    public interface IStage { void Stop(); }
    public interface ITreeStage : IStage
    {
        void Begin(Session session, string[] allowedTreeIds, Action<string> onFocused);
    }
    public interface IAnnotationStage : IStage
    {
        void Begin(Session session, Round round, Action<string[]> onMarked);
    }
    public interface IClassificationStage : IStage
    {
        void Begin(Session session, Fruit[] fruits, Action<Choice[]> onSorted);
    }
    public interface IDetectionStage : IStage
    {
        void Begin(Session session, Round[] rounds, Action<Choice[]> onDetected);
    }
}
