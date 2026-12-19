using System;
using System.Linq;
using JinChengZhiNong.Dispatch;
using JinChengZhiNong.Orchard.Shared;
using JinChengZhiNong.Orchard.UI;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using static JinChengZhiNong.Orchard.UI.OrchardUI;

namespace JinChengZhiNong.Orchard.Flow
{
    public sealed class OrchardLevel : MonoBehaviour
    {
        public OrchardUI ui;
        public Camera orchardCamera;
        public Transform orchard;
        public MonoBehaviour treeStage, annotationStage;
        public Round[] rounds;
        [Tooltip("教学单价，按等级顺序，以分为单位")]
        public int[] priceFen = { 350, 260, 180, 80, 0 };
        public Page Current { get; private set; }
        public int PhotoIndex { get; private set; }
        public int Sorted { get; private set; }
        public int Scanned { get; private set; }
        public float ManualSeconds { get; private set; }
        public Slots Slots => session.slots;
        public static readonly string[] Grades = { "特级果", "一级果", "二级果", "加工果", "不合格果" };
        readonly Session session = new Session();
        readonly int[] counts = new int[5];
        Fruit[] batch;
        Choice[] manual;
        int correct;
        long income;
        float playbackTime;
        string TreeId => rounds[0].treeId;
        ITreeStage Trees => (ITreeStage)treeStage;
        IAnnotationStage Annotations => (IAnnotationStage)annotationStage;
        int revision;

        void Awake()
        {
#if ENABLE_INPUT_SYSTEM
            // A teammate may enable the new Input System after importing the scene.
            var events = FindFirstObjectByType<EventSystem>();
            if (events && !events.TryGetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(out _))
            {
                if (events.TryGetComponent<StandaloneInputModule>(out var legacy)) legacy.enabled = false;
                events.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }
#endif
        }

        void Start()
        {
            session.camera = orchardCamera;
            session.orchardRoot = orchard;
            batch = rounds.SelectMany(r => r.fruits).ToArray();
            Restart();
        }

        void Restart()
        {
            ManualSeconds = playbackTime = 0;
            Sorted = Scanned = PhotoIndex = correct = 0;
            income = 0;
            manual = new Choice[batch.Length];
            Array.Clear(counts,0,counts.Length);
            var cam = orchardCamera.transform;
            cam.position = orchard.TransformPoint(new Vector3(14.02f,3.27f,-6.08f));
            cam.LookAt(orchard.TransformPoint(new Vector3(15.28f,2.86f,17)),orchard.up);
            Enter(Page.Orchard);
        }

        void Update()
        {
            if (!ui.Showing && (Current == Page.Annotation || Current == Page.Classification))
                ManualSeconds += Time.unscaledDeltaTime;
        }

        void StopStage()
        {
            revision++;
            StopAllCoroutines();
            if (treeStage) Trees.Stop();
            if (annotationStage) Annotations.Stop();
            if (ui) ui.Close();
        }

        void OnDestroy() => StopStage();

        void Enter(Page page)
        {
            StopStage();
            int epoch = revision;
            Current = page;
            string action = page switch {
                Page.Annotation => "确认本图", Page.Classification => "确认分类",
                Page.Settlement => "前往第二关", _ => ""
            };
            session.slots = ui.Open(page, action, page == Page.Annotation ? "撤销" : page == Page.Settlement ? "重玩第一关" : "");
            Slots.primary.interactable = false;
            Slots.secondary.interactable = false;
            var round = rounds[PhotoIndex];
            string image = $"第 {PhotoIndex+1} / {rounds.Length} 张";
            string amount = $"{batch.Length} 颗";
            switch (page)
            {
                case Page.Orchard:
                    // Keep the user on the entry camera until they accept the orchard objective.
                    ui.Issue($"找到 <color=#B2530C>{TreeId}</color> 号橙树",
                        $"点击带有 {TreeId} 标记的橙树，\n镜头拉近后，逐个标注橙子。","开始游戏",
                        () => {
                            var showHint = Slots.setHint;
                            Slots.setHint = text => {
                                if (epoch != revision) return;
                                showHint(text);
                                if (text.StartsWith("正在靠近")) ui.Reminder.interactable = false;
                            };
                            Trees.Begin(session,new[]{ TreeId }, id => {
                                if (epoch == revision && id == TreeId) Enter(Page.Annotation);
                            });
                        }, () => $"在果园中找到 {TreeId} 标记。\n点击树冠、树干或树上的橙子。");
                    break;
                case Page.Annotation:
                    var showPhoto = Slots.setTitle;
                    Slots.setTitle = _ => showPhoto($"{TreeId} 号橙树    /    {image}");
                    ui.Issue($"标出 <color=#B2530C>{round.fruits.Length}</color> 颗橙子",
                        $"{TreeId} 号橙树 · {image}\n逐个点击橙子，标完后确认本图。",
                        PhotoIndex == 0 ? "开始标注" : "继续标注",
                        () => Annotations.Begin(session,round,ids => {
                            if (epoch != revision || ids.Length != round.fruits.Length) return;
                            if (PhotoIndex + 1 < rounds.Length) { PhotoIndex++; Enter(Page.Annotation); }
                            else Enter(Page.Classification);
                        }),
                        () => $"{image}，已标 {ui.Progress.text}。\n点错可撤销，全部标完后确认。");
                    break;
                case Page.Classification:
                    ui.Issue("将橙子分成五类",
                        $"本批共 {amount}。观察果形和果皮，\n把橙子拖到对应等级的篮子里。","开始分类",
                        () => GetComponent<BatchSorter>().Begin(ui,Slots,batch,(index,choice) => {
                            if (epoch != revision || manual[index] != null) return;
                            manual[index] = choice;
                            if (choice.firstGrade == batch[index].grade) correct++;
                            Sorted++;
                            if (Sorted != batch.Length) return;
                            Slots.primary.interactable = true;
                            Slots.primary.onClick.AddListener(() => {
                                if (epoch == revision) Enter(Page.AI);
                            });
                        }),
                        () => $"已分类 {Sorted} / {amount}。\n特级、一级、二级、加工或不合格。");
                    break;
                case Page.AI:
                    ui.Issue("启动 AI 检测", $"回看同一批 {amount}橙子的识别与分级。\n本次按标注答案模拟检测。",
                        "开始检测",() => StartCoroutine(Scan()),
                        () => $"已模拟检测 {Scanned} / {amount}。\n继续查看识别框和各等级数量。");
                    break;
                case Page.Factory:
                    ui.Issue("观看工厂分选",$"{amount}橙子进入分选线。\n观察鲜果装箱、加工与不合格果剔除。","观看分选",
                        () => StartCoroutine(Factory()),
                        () => $"鲜果 {Fresh} 颗，加工果 {counts[3]} 颗。\n剔除 {counts[4]} 颗，完成后自动结算。");
                    break;
                case Page.Settlement:
                    ui.Issue("对比本批收益",$"本批共分选 {amount}橙子。\n对比人工和 AI 模拟的收入、用时和正确率。",
                        "查看结算",Results,
                        () => $"首次分对 {correct} / {amount}。\n收入按最终分级和演示单价计算。");
                    break;
            }
        }

        int Fresh => counts[0]+counts[1]+counts[2];

        System.Collections.IEnumerator Scan()
        {
            var side = Slots.side;
            Slots.setHint("按样例答案回放，非实测推理。");
            var stats = ui.Label(side,"Grade totals","",40,295,350,470,31,Teal);
            foreach (var round in rounds)
            {
                Slots.setTitle($"AI 检测模拟    /    {round.imageId}");
                var photo = Paint(Fill(Slots.body,"Playback"),Color.white,round.photo);
                var fit = photo.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = round.photo.rect.width / round.photo.rect.height;
                Canvas.ForceUpdateCanvases();
                var rect = photo.rectTransform.rect;
                var line = ui.Panel(photo.transform,"Scan",0,0,5,rect.height,Hex("72FFE6"),0);
                float from = 0;
                foreach (var fruit in round.fruits.OrderBy(f => f.x + f.w/2))
                {
                    float to = rect.width * (fruit.x + fruit.w/2);
                    for (float t=0; t<.42f;)
                    {
                        yield return null;
                        if (ui.Showing) continue;
                        t += Time.unscaledDeltaTime;
                        playbackTime += Time.unscaledDeltaTime;
                        line.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(from,to,t/.42f),-rect.height/2);
                    }
                    from = to;
                    var mark = Box(photo.transform,"Detection",fruit.x*rect.width,fruit.y*rect.height,
                        fruit.w*rect.width,fruit.h*rect.height);
                    var border = Paint(mark,Hex("79FFE2"), ui.round);
                    border.type = Image.Type.Sliced;
                    border.fillCenter = false;
                    border.pixelsPerUnitMultiplier = 14;
                    var badge = ui.Panel(mark,"Grade",0,0,106,31,Teal,8);
                    ui.Label(badge.transform,"Name",Grades[(int)fruit.grade],0,0,106,31,20,Cream,TextAnchor.MiddleCenter);
                    Scanned++;
                    counts[(int)fruit.grade]++;
                    Slots.setProgress(Scanned,batch.Length);
                    stats.text = string.Join("\n\n",Grades.Select((g,i)=> $"{g}     {counts[i]} 颗"));
                }
                Remove(line);
                for (float t=0;t<1;){ yield return null; if (!ui.Showing) t+=Time.unscaledDeltaTime; }
                Remove(photo);
            }
            Enter(Page.Factory);
        }

        System.Collections.IEnumerator Factory()
        {
            var band = ui.Panel(Slots.body,"Conveyor",205,680,1510,194,Hex("092E29CF"),36);
            var text = ui.Label(band.transform,"Process","",10,4,1490,76,35,Cream,TextAnchor.MiddleCenter);
            var belt = ui.Panel(band.transform,"Belt",70,150,1370,8,Hex("B5DACB"),4);
            var load = Paint(Box(band.transform,"Fruit",0,76,77,77),Color.white,ui.orange);
            string[] steps = { $"接收本批 {batch.Length} 颗橙子", $"剔除不合格果 {counts[4]} 颗",
                $"加工果 {counts[3]} 颗送入加工线", $"鲜果 {Fresh} 颗分级装箱" };
            for (int i=0;i<steps.Length;i++)
            {
                text.text = steps[i];
                for (float t=0;t<1.6f;)
                {
                    yield return null;
                    if (ui.Showing) continue;
                    t += Time.unscaledDeltaTime;
                    float p = Mathf.Clamp01(t/1.6f);
                    load.rectTransform.anchoredPosition = new Vector2(72+p*1366,-113);
                    load.rectTransform.localRotation = Quaternion.Euler(0,0,-720*p);
                    belt.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,1370*(i+p)/4);
                    Slots.setHint($"自动分选    ·    {Mathf.RoundToInt((i+p)*25)}%");
                }
            }
            Enter(Page.Settlement);
        }

        void Results()
        {
            income = batch.Sum(f=>(long)Mathf.Max(0,priceFen[(int)f.grade]));
            for(int i=0;i<2;i++)
            {
                var panel = ui.Panel(Slots.body,"Comparison "+i,230+i*750,205,710,545,
                    i==0 ? Cream : Hex("E1FAEF"),35);
                var p = panel.transform;
                ui.Label(p,"Method",i==0?"人工分选":"AI 检测模拟",52,36,610,80,46,Ink,TextAnchor.MiddleLeft,true);
                ui.Label(p,"Revenue",$"¥ {income/100m:F2}",52,124,610,100,68,i==0?Copper:Teal);
                float seconds = i==0 ? ManualSeconds : playbackTime;
                float accuracy = i==0 ? 100f*correct/batch.Length : 100;
                ui.Label(p,"Measures",$"用时     {seconds:F1} 秒\n\n首次分类正确率     {accuracy:F1}%\n\n分选数量     {batch.Length} 颗",
                    55,235,609,280,32,Ink);
            }
            Slots.setTitle("同批橙子    /    人工与 AI 模拟");
            ui.Label(Slots.body,"Pricing","演示单价（元 / 颗）   "+string.Join("     ",Grades.Select((g,i)=>$"{g} {Mathf.Max(0,priceFen[i])/100m:F2}")),
                116,777,1310,78,26,Cream,TextAnchor.MiddleCenter);
            ui.Label(Slots.body,"Note","按最终分级计价，改正后收入相同。AI 按答案模拟，用时为扫描回放时长。",180,890,1250,71,26,Cream);
            Slots.primary.interactable = true;
            Slots.secondary.interactable = true;
            Slots.secondary.onClick.AddListener(Restart);
            Slots.primary.onClick.AddListener(DispatchBatch);
        }

        void DispatchBatch()
        {
            if (!Application.CanStreamedLevelBeLoaded(OrchardLevelHandoff.DefaultLevel2SceneName))
            {
                Slots.setHint("请先将第二关场景加入构建列表。");
                return;
            }
            Slots.primary.interactable = Slots.secondary.interactable = false;
            // The dispatch model combines both retail grades into B. One sample represents 20 fruit.
            OrchardLevelHandoff.SubmitSampledPickingResult(
                counts[0], counts[1] + counts[2], counts[3], counts[4],
                scaleFactor: 20, humanMisclassifiedSamples: batch.Length - correct,
                humanTimeSec: ManualSeconds, aiTimeSec: playbackTime,
                humanRevenue: income / 100f, aiRevenue: income / 100f, loadLevel2Scene: true);
        }
    }
}
