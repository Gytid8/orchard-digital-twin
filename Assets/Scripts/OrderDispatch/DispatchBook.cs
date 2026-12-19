using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static JinChengZhiNong.Dispatch.DispatchBookView;
using static JinChengZhiNong.Dispatch.MerchantOrderConfig;

namespace JinChengZhiNong.Dispatch
{
    public sealed partial class OrderDispatchPanelController
    {
        DispatchBookView book;
        DispatchCamera filmCamera;
        Texture2D backdrop;
        int step;
        bool paused, fast, finished, replayOptimal;
        Text phase, speedCaption, pauseCaption;
        RectTransform filmProgress;
        readonly bool[] introduced = new bool[6];
        static readonly string[] ArtKeys = {"C","B","A","D"};
        static readonly string[] Markers = {"BC581B","407B9C","168164","795D3E"};
        static readonly string[] GradeArt = {"special","normal","process","reject"};
        static readonly string[] Grades = {"精品果","普通果","加工果","不合格果"};
        static readonly string[] Titles = {"装箱交接","配送订单","手动排单","发车试跑","智能调度","配送结算"};
        static readonly string[] Goals = {"核对本批库存","读懂收货条件","安排两辆货车","观察装车发运","比较两套方案","复盘本次调度"};
        static readonly string[] Briefs = {
            "核对分级数量，剔除不合格果。\n可配送的果子将分给四家商户。",
            "留意每家商户的收货等级、单价\n和时间窗。晚到会产生罚金。",
            "调节配果量，切换车辆和站序。\n在不超载的前提下提高净收益。",
            "查看码垛、装车和出库过程。\n核对每辆车的预计到达时间。",
            "对照两车的路线与配果明细，\n找出哪些调整能提高净收益。",
            "看看运输费和迟到罚金的变化，\n再试一次，或完成本关。"
        };
        static readonly string[] Actions = {"核对库存","查看订单","开始排单","开始发运","查看对比","查看结算"};
        string Unit => activeInventory.unitLabel;
        bool CanShip => manualEval.totalAllocatedFruit>0 && !manualEval.hasCapacityViolation && !manualEval.hasUnroutedAllocation;
        static string Money(float n) => $"¥{n:0.00}";
        static float Fines(PlanEvaluation e) => e.vehicleRoutes.Sum(v=>v.latePenaltyFee);
        static int Timely(PlanEvaluation e) => e.vehicleRoutes.Sum(v=>v.stops.Count(s=>s.lateMinutes<=0));
        static string Stops(VehicleRouteEvaluation v) => !v.isDispatched ? "待命" : string.Join(" → ",v.stops.Select(s=>s.merchantName.Substring(0,2)));
        static string Qty(OrderAssignment a) => $"A {a.allocA}   B {a.allocB}   C {a.allocC}";

        void OpenDispatchBook(bool show)
        {
            if(book==null)
            {
                var go=new GameObject("DispatchBook",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
                go.transform.SetParent(transform,false);
                rootCanvas=go.GetComponent<Canvas>();
                rootCanvas.renderMode=RenderMode.ScreenSpaceOverlay;
                rootCanvas.sortingOrder=canvasSortingOrder;
                var scaler=go.GetComponent<CanvasScaler>();
                scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution=new Vector2(1920,1080);
                scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
                book=new DispatchBookView(rootCanvas,()=>onButtonClickSfx?.Invoke());
                if(dispatchBridge.HasDispatchScene && Camera.main)
                    filmCamera=new DispatchCamera(Camera.main,dispatchBridge.Origin);
            }
            Array.Clear(introduced,0,introduced.Length);
            introduced[0]=!show;
            finished=false;
            manualPlan=OrchardJointOptimizer.CreateTypicalHumanPlan(scenario,activeInventory);
            TurnPage(0);
        }

        void TurnPage(int index)
        {
            if(isPlaying3DDispatch) dispatchBridge.StopAndReset();
            filmCamera?.Restore();
            isPlaying3DDispatch=false;
            isViewingAlgorithm=index==3 && replayOptimal;
            step=index;
            manualEval=OrchardJointOptimizer.EvaluatePlan(scenario,activeInventory,manualPlan);
            var p=book.Begin();
            if(step!=0 && step!=3)
            {
                if(!backdrop && Camera.main)
                {
                    var cam=Camera.main;
                    var tmp=RenderTexture.GetTemporary(48,27,24);
                    var old=cam.targetTexture;
                    var active=RenderTexture.active;
                    try
                    {
                        cam.targetTexture=tmp;
                        cam.Render();
                        RenderTexture.active=tmp;
                        backdrop=new Texture2D(48,27,TextureFormat.RGB24,false);
                        backdrop.ReadPixels(new Rect(0,0,48,27),0,0);
                        backdrop.wrapMode=TextureWrapMode.Clamp;
                        backdrop.Apply(false,true);
                    }
                    finally { cam.targetTexture=old; RenderTexture.active=active; RenderTexture.ReleaseTemporary(tmp); }
                }
                book.Fill(p,-1920,-1080,5760,3240,"10352F");
                if(backdrop)
                {
                    var bg=Box(p,"Factory",0,0,1920,1080).gameObject.AddComponent<RawImage>();
                    bg.texture=backdrop;
                    bg.color=Tint(step==4?"105354":"315954");
                    bg.raycastTarget=false;
                }
                book.Fill(p,0,0,1920,1080,step==4?"00373B8C":"072D2678");
            }
            switch(index)
            {
                case 0: InventoryPage(p); break;
                case 1: OrdersPage(p); break;
                case 2: DraftPage(p); break;
                case 3: FilmPage(p); break;
                case 4: ComparePage(p); break;
                case 5: ReceiptPage(p); break;
            }
            var title=book.Art(p,"step"+index,0,10,550,154);
            book.Bind(title,Titles[index],Mission);
            if(!introduced[index] && (index==0 || showTaskCardOnStart)) Mission();
            introduced[index]=true;
        }

        void Mission()
        {
            if(isPlaying3DDispatch) dispatchBridge.Pause(true);
            var layer=book.Shade();
            var r=book.Art(layer,"Card",410,252,1100,576).rectTransform;
            book.Label(r,Titles[step],80,73,160,55,28,Green);
            book.Fill(r,220,89,1,28,"C99961");
            book.Label(r,$"0{step+1}  /  06",246,73,190,55,25,"976124");
            book.Label(r,Goals[step],80,145,512,110,64,Ink,TextAnchor.MiddleLeft,true);
            book.Label(r,Briefs[step],80,260,520,126,30,Muted);
            book.Btn(r,Actions[step]+"   →",80,426,280,80,CloseSheet,Green,White,30);
            book.Btn(r,"×",1015,18,66,66,CloseSheet,Cream,Ink,42);
        }

        void CloseSheet()
        {
            book.Dismiss();
            if(isPlaying3DDispatch && !paused && !dispatchBridge.IsFinished) dispatchBridge.Pause(false);
        }

        void Top(RectTransform p,string text)
        {
            book.Label(p,text,694,49,1156,74,27,White,Right);
        }

        void Pair(Transform r,string left,string right,float y,float w,string color=Ink,int size=26)
        {
            book.Label(r,left,36,y,w*.48f,52,size,color);
            book.Label(r,right,w*.45f,y,w*.55f-36,52,size,color,Right);
        }

        void InventoryPage(RectTransform p)
        {
            book.Fill(p,0,0,1920,171,"08282162");
            book.Fill(p,0,902,1920,178,"062924BC");
            Top(p,"第二关    /    智能分选中心    /    统筹优化");
            var r=book.Panel(p,66,166,538,656);
            book.Heading(r,"crate","本批装箱清单",38,32);
            book.Label(r,(activeInventory.isFromLevel1?"第一关入库":"演示库存")+$"    ·    已分级 {activeInventory.TotalAll} {Unit}",38,92,460,48,25,Muted);
            for(int i=0;i<4;i++)
            {
                int y=159+i*78;
                book.Art(r,GradeArt[i],31,y-5,74,74);
                book.Label(r,(FruitGrade)i+"   "+Grades[i],118,y,210,62,28,i==3?Muted:Ink);
                book.Label(r,activeInventory.GetCount((FruitGrade)i)+" "+Unit,330,y,168,62,29,i==3?Muted:Ink,Right);
            }
            book.Fill(r,38,482,462,2,"EAD3A5");
            Pair(r,"可配送",activeInventory.TotalSellable+" "+Unit,500,538,Orange,36);
            string mapping=activeInventory.isFromLevel1 && activeInventory.scaleFactor>1
                ? $"抽样 {activeInventory.rawSampleCount} 颗  ×  {activeInventory.scaleFactor}    ·    一级、二级合为 B"
                : "A、B、C 级可配货，D 级已剔除。";
            book.Label(r,mapping,38,575,480,52,24,Muted);
            book.Label(p,"先看商户的收货要求，再决定好果分给谁、由哪辆车送。",70,948,1220,66,27,White);
            book.Main(p,"查看订单   →",1584,934,266,()=>TurnPage(1));
        }

        void OrdersPage(RectTransform p)
        {
            Top(p,"08:00 发车     /     2 辆车     /     4 笔订单");
            var tip=book.Panel(p,66,165,1788,96);
            book.Art(tip,"truck",31,19,58,58,Orange);
            book.Label(tip,"每笔订单只派一辆车。可连续配送多站，提前到达需等候开门。",108,14,1230,66,28);
            book.Label(tip,$"迟到每分钟罚 {scenario.latePenaltyPerMin} 元",1330,14,420,66,27,Orange,Right);
            float earliest=scenario.orders.Min(o=>o.windowEndMin);
            for(int i=0;i<4;i++)
            {
                var o=scenario.orders[i];
                var r=book.Panel(p,66+i*453,300,429,578);
                book.Btn(r,o.code,30,32,62,54,Fees,Markers[i],White,27);
                if(o.windowEndMin==earliest) book.Label(r,"最早截止",221,31,174,56,24,Orange,Right);
                book.Art(r,ArtKeys[i],90,60,249,172);
                book.Label(r,o.merchantName,10,235,409,67,39,Ink,Center);
                book.Label(r,o.channelTag+"    ·    "+o.GetAcceptedGradesText(),10,309,409,47,25,Muted,Center);
                book.Fill(r,32,376,365,2,"ECD7AE");
                Pair(r,"需求上限",o.demand+" "+Unit,390,429);
                Pair(r,"收购单价",Money(o.unitPrice),448,429);
                Pair(r,"收货时间",o.GetTimeWindowText(),506,429,o.windowEndMin==earliest?Orange:Ink,25);
            }
            book.Label(p,"目标是提高净收益。优先考虑每枚果的毛利，再看送达时间和运费。",68,939,1050,70,24,White);
            book.Btn(p,"计费规则",1135,941,201,70,Fees,Teal);
            book.Btn(p,"装箱清单",1352,941,207,70,()=>TurnPage(0),Cream,Green);
            book.Main(p,"开始排单",1584,934,266,()=>TurnPage(2));
        }

        void Fees()
        {
            if(isPlaying3DDispatch)dispatchBridge.Pause(true);
            var r=book.Panel(book.Shade(),373,160,1174,760);
            book.Heading(r,"list","统筹计费规则",60,43);
            book.Label(r,"净收益 = 销售收入 − 分拣包装费 − 发车费 − 里程费 − 迟到罚金",60,112,1050,68,30,Orange);
            for(int i=0;i<4;i++)
            {
                var o=scenario.orders[i];
                Pair(r,o.merchantName+"   ·   每枚包装费",Money(o.sortingCostA),200+57*i,1174);
            }
            book.Fill(r,40,444,1094,2,"EEDAB9");
            foreach(var v in scenario.vehicles)
                book.Label(r,$"{v.vehicleName}     限载 {v.capacity} {Unit}      发车 {v.baseDispatchFee} 元      每公里 {v.costPerKm} 元      时速 {v.speedKmPerHour} 公里      每站停 {v.stopServiceMin} 分钟",40,461+(v.vehicleId-1)*62,1094,53,26);
            book.Label(r,$"里程包含返仓。迟到每分钟罚 {scenario.latePenaltyPerMin} 元，按实际用时计算，界面时钟取整到分钟。",40,592,1094,54,24,Muted);
            book.Btn(r,"知道了",465,661,244,66,CloseSheet);
        }

        void SetDraft(bool preset)
        {
            manualPlan=preset ? OrchardJointOptimizer.CreateTypicalHumanPlan(scenario,activeInventory)
                              : OrchardJointOptimizer.CreateEmptyPlan(scenario);
            TurnPage(2);
        }

        void Bruise()
        {
            activeInventory=OrchardJointOptimizer.ApplyTransitBruiseEvent(activeInventory,out string msg);
            scenario=DispatchScenarioConfig.CreateDefault(activeInventory);
            ClampPlanToInventory(manualPlan,activeInventory);
            foreach(var a in manualPlan.assignments)
            {
                for(int i=2;i>=0;i--)
                {
                    var grade=(FruitGrade)i;
                    int overflow=Math.Max(0,a.TotalAllocated-scenario.orders[a.orderIndex].demand);
                    a.SetAlloc(grade,Math.Max(0,a.GetAlloc(grade)-overflow));
                }
            }
            TurnPage(2);
            onAlertSfx?.Invoke();
            var r=book.Panel(book.Shade(),440,320,1040,440);
            book.Heading(r,"crate","库存变化",58,44);
            book.Label(r,msg,55,126,924,159,30);
            book.Btn(r,"重新配货",388,310,264,74,CloseSheet);
        }

        List<OrderAssignment> VehicleList(int id) => manualPlan.assignments.Where(a=>a.vehicleId==id)
            .OrderBy(a=>a.stopOrder).ThenBy(a=>a.orderIndex).ToList();

        static void Rank(List<OrderAssignment> list)
        {
            for(int i=0;i<list.Count;i++)list[i].stopOrder=i+1;
        }

        void Move(OrderAssignment a,int id,int position)
        {
            var old=VehicleList(a.vehicleId);
            old.Remove(a);
            Rank(old);
            var next=id==a.vehicleId ? old : VehicleList(id);
            a.vehicleId=id;
            next.Insert(Mathf.Clamp(position,0,next.Count),a);
            Rank(next);
            TurnPage(2);
        }

        void DraftPage(RectTransform p)
        {
            Top(p,"拖动插画或点击箭头调序    /    点击车号换车");
            var r=book.Panel(p,66,165,1188,841);
            book.Heading(r,"list","我的发车顺序",38,33);
            book.Label(r,"剩余库存     "+string.Join("      ",Enumerable.Range(0,3).Select(i=>
                $"{(FruitGrade)i}  {activeInventory.GetCount((FruitGrade)i)-manualPlan.GetUsedGrade((FruitGrade)i)}")),455,30,680,55,26,Muted,Right);
            var rows=VehicleList(1).Concat(VehicleList(2)).ToList();
            int row=0;
            foreach(var v in manualEval.vehicleRoutes)
            {
                var list=VehicleList(v.vehicleId);
                foreach(var a in list)
                {
                    int index=list.IndexOf(a);
                    int i=a.orderIndex;
                    var o=scenario.orders[i];
                    var stop=v.stops.Find(s=>s.orderIndex==i);
                    var line=book.Fill(r,36,116+row++*147,1116,132,"FFFDF5",21).rectTransform;
                    var handle=book.Art(line,ArtKeys[i],9,17,136,94);
                    handle.raycastTarget=true;
                    var drag=handle.gameObject.AddComponent<DispatchRowDrag>();
                    drag.index=row-1;
                    drag.drop=target=>{
                        var other=rows[target];
                        int insert=VehicleList(other.vehicleId).IndexOf(other);
                        if(a.vehicleId!=other.vehicleId && target>drag.index)insert++;
                        Move(a,other.vehicleId,insert);
                    };
                    book.Label(line,o.merchantName,155,12,257,54,31);
                    book.Label(line,"需求 "+o.demand+"   ·   "+o.GetAcceptedGradesText(),155,68,251,48,22,Muted);
                    book.Btn(line,"配果  "+a.TotalAllocated,410,13,192,55,()=>EditFruit(a),Pale,Ink);
                    book.Label(line,Qty(a),386,69,243,45,22,Muted,Center);
                    book.Btn(line,v.vehicleName+" ⇄",640,13,146,55,()=>Move(a,3-v.vehicleId,4),v.vehicleId==1?Green:"356987");
                    book.Label(line,"第 "+(index+1)+" 站",640,69,146,45,23,Muted,Center);
                    book.Label(line,stop==null?"未配货":FormatClock(stop.arrivalMin)+" 到",801,13,208,50,28,stop!=null && stop.lateMinutes>0?Orange:Ink,Center);
                    book.Label(line,FormatClock(o.windowEndMin)+" 截止",801,69,208,45,23,Muted,Center);
                    book.Btn(line,"↑",1022,9,65,53,()=>Move(a,v.vehicleId,index-1),Pale,Ink,32).interactable=index>0;
                    book.Btn(line,"↓",1022,70,65,53,()=>Move(a,v.vehicleId,index+1),Pale,Ink,32).interactable=index<list.Count-1;
                }
            }
            book.Btn(r,"返回订单",36,737,196,66,()=>TurnPage(1),Pale,Ink);
            book.Btn(r,"清空配货",255,737,196,66,ResetManualPlan,Pale,Ink);
            book.Btn(r,"恢复示例",474,737,196,66,FillTypicalHumanPlan,Pale,Ink);
            book.Btn(r,"模拟碰伤",693,737,196,66,TriggerTransitBruiseEvent,Pale,Orange).interactable=activeInventory.countA>0;
            book.Btn(r,"计费规则",912,737,231,66,Fees,Pale,Ink);
            var side=book.Panel(p,1284,165,570,841);
            book.Heading(side,"clock","预计发车时间",36,33);
            book.Label(side,"08:00",360,31,172,52,31,Orange,Right);
            foreach(var v in manualEval.vehicleRoutes)
            {
                int y=106+(v.vehicleId-1)*128;
                Pair(side,v.vehicleName+"   ·   装载",$"{v.load} / {v.capacity} {Unit}",y,570,v.isOverCapacity?Orange:Ink);
                book.Label(side,Stops(v),35,y+51,499,50,25,Muted);
                book.Fill(side,36,y+110,498,2,"EDD8AE");
            }
            Pair(side,"分拣毛利",Money(manualEval.grossMargin),370,570);
            Pair(side,"出车及里程",Money(manualEval.totalTransportCost-Fines(manualEval)),427,570);
            Pair(side,"迟到罚金",Money(Fines(manualEval)),484,570,Orange);
            Pair(side,"预计净收益",Money(manualEval.netProfit),562,570,Green,35);
            string note=CanShip?$"已配 {manualEval.totalAllocatedFruit} {Unit}    ·    预计准时 {Timely(manualEval)} 单":
                manualEval.hasCapacityViolation?"车辆超载，请减量或换车":"请至少为一笔订单配货";
            book.Label(side,note,23,630,524,52,24,CanShip?Muted:Orange,Center);
            book.Main(side,"试运行   →",86,707,398,()=>Preview(false)).interactable=CanShip;
        }

        void EditFruit(OrderAssignment target)
        {
            var o=scenario.orders[target.orderIndex];
            var draft=target.Clone();
            var r=book.Panel(book.Shade(),375,192,1170,696);
            book.Heading(r,"crate",o.merchantName+"  ·  配果",46,44);
            var total=book.Label(r,"",640,42,468,54,28,Orange,Right);
            var amounts=new Text[3];
            var remains=new Text[3];
            var controls=new List<Action>();
            void Refresh()
            {
                total.text=$"已配 {draft.TotalAllocated} / {o.demand} {Unit}";
                foreach(var update in controls)update();
            }
            for(int i=0;i<3;i++)
            {
                int n=i;
                var grade=(FruitGrade)i;
                int y=145+i*123;
                book.Art(r,GradeArt[i],47,y-6,88,88);
                book.Label(r,grade+"  "+Grades[i],148,y,200,72,28);
                if(!o.Accepts(grade))
                {
                    book.Label(r,"该商户不收此等级",364,y,560,72,26,Muted);
                    continue;
                }
                int available=activeInventory.GetCount(grade)-manualPlan.GetUsedGrade(grade)+target.GetAlloc(grade);
                int Limit()=>Math.Min(available,o.demand-draft.TotalAllocated+draft.GetAlloc(grade));
                amounts[i]=book.Label(r,"",575,y,128,72,34,Ink,Center);
                remains[i]=book.Label(r,"",920,y,208,72,24,Muted,Right);
                controls.Add(()=>{
                    amounts[n].text=draft.GetAlloc(grade).ToString();
                    remains[n].text=$"库存余 {available-draft.GetAlloc(grade)}";
                });
                void Adjust(int x,int change)
                {
                    var b=book.Btn(r,change.ToString("+0;-0"),x,y,94,72,()=>{
                        draft.SetAlloc(grade,Mathf.Clamp(draft.GetAlloc(grade)+change,0,Limit()));
                        Refresh();
                    },Pale,Ink,28);
                    controls.Add(()=>b.interactable=change<0?draft.GetAlloc(grade)>0:draft.GetAlloc(grade)<Limit());
                }
                Adjust(364,-10); Adjust(469,-1); Adjust(706,1); Adjust(811,10);
            }
            Refresh();
            book.Btn(r,"取消",296,563,240,78,CloseSheet,Pale,Ink);
            book.Main(r,"确认配果",578,560,274,()=>{
                target.allocA=draft.allocA; target.allocB=draft.allocB; target.allocC=draft.allocC;
                TurnPage(2);
            });
        }

        void Preview(bool optimal)
        {
            if(!CanShip) { TurnPage(2); return; }
            if(optimal) Solve();
            replayOptimal=optimal;
            TurnPage(3);
        }

        void FilmPage(RectTransform p)
        {
            bool demo=dispatchBridge.HasDispatchScene;
            isPlaying3DDispatch=demo;
            fast=paused=false;
            if(demo) dispatchBridge.StartPlayback(defaultDispatchPlaybackSpeed);
            var e=CurrentEvaluation;
            book.Fill(p,0,0,1920,165,"04272583");
            Top(p,(isViewingAlgorithm?"推荐方案":"手动方案")+$"    /    配送 {e.totalAllocatedFruit} {Unit}    /    工厂发运演示");
            var side=book.Panel(p,66,172,465,539);
            book.Heading(side,"truck","预计到站",32,30);
            int y=93;
            foreach(var v in e.vehicleRoutes)
            {
                book.Label(side,v.vehicleName+(v.isDispatched?"   ·   "+FormatClock(v.returnTimeMin)+" 返仓":"   ·   待命"),34,y,397,57,27,Green);
                y+=61;
                foreach(var s in v.stops)
                {
                    book.Label(side,s.merchantName,34,y,180,50,23);
                    book.Label(side,FormatClock(s.arrivalMin)+(s.lateMinutes>0?"  迟到":"  准时"),200,y,225,50,24,s.lateMinutes>0?Orange:Green,Right);
                    y+=56;
                }
                y+=13;
            }
            book.Btn(side,"查看路线",40,453,385,60,RouteMap);
            book.Fill(p,0,821,1920,259,"032825DD");
            phase=book.Label(p,demo?dispatchBridge.GetCurrentPhaseLabel():"当前场景仅预览配送时间表",70,840,1230,69,32,White);
            book.Fill(p,70,919,1780,10,"FFFFFF40",5);
            filmProgress=book.Fill(p,70,919,1,10,Gold,5).rectTransform;
            pauseCaption=book.Btn(p,"暂停",70,963,166,65,()=>{
                paused=!paused;
                dispatchBridge.Pause(paused);
            },Cream,Ink).GetComponentInChildren<Text>();
            speedCaption=book.Btn(p,"加速",256,963,166,65,()=>{
                fast=!fast;
                dispatchBridge.SetPlaybackSpeed(defaultDispatchPlaybackSpeed*(fast?2:1));
            },Cream,Ink).GetComponentInChildren<Text>();
            if(!demo) {pauseCaption.transform.parent.gameObject.SetActive(false);speedCaption.transform.parent.gameObject.SetActive(false);}
            book.Label(p,"工厂动画展示一次装车，配送时间由两车路线分别计算。",467,961,992,64,24,White);
            book.Main(p,isViewingAlgorithm?"查看结算":"智能调度",1570,949,278,()=>Exit3DDispatchShow(false));
        }

        void LateUpdate()
        {
            if(useCitrusPages && isPlaying3DDispatch && followDispatchCamera)
                filmCamera?.Sample(dispatchBridge.ElapsedSeconds);
        }

        void TickFilm()
        {
            if(!isPlaying3DDispatch || book.sheet) return;
            if(dispatchBridge.IsFinished) { Exit3DDispatchShow(true); return; }
            phase.text=dispatchBridge.GetCurrentPhaseLabel();
            pauseCaption.text=paused?"继续":"暂停";
            speedCaption.text=fast?"恢复速度":"加速";
            filmProgress.sizeDelta=new Vector2(1780*dispatchBridge.NormalizedProgress,10);
        }

        void RouteMap()
        {
            dispatchBridge.Pause(true);
            var r=book.Panel(book.Shade(),342,86,1236,908);
            book.Heading(r,"route","配送路线",43,37);
            var map=Box(r,"Map",48,123,1140,566).gameObject.AddComponent<OrchardDeliveryMapGraphic>();
            map.SetData(scenario,CurrentEvaluation);
            void Pin(Vector2 pos,string name)
            {
                var badge=book.Fill(map.transform,1140*pos.x-86,566*(1-pos.y)-57,172,42,Green,20);
                book.Label(badge.transform,name,0,0,172,42,22,White,Center);
            }
            Pin(scenario.depotMapPos,"仓库");
            foreach(var o in scenario.orders)Pin(o.mapNormalizedPos,o.merchantName);
            foreach(var v in CurrentEvaluation.vehicleRoutes)
                book.Label(r,$"{v.vehicleName}     {v.totalDistanceKm:0.0} km     {Stops(v)}",58,716+(v.vehicleId-1)*64,860,56,26,v.vehicleId==1?Green:Orange);
            book.Btn(r,"返回发运",940,752,230,75,CloseSheet);
        }

        void Solve()
        {
            optimalPlan=OrchardJointOptimizer.SolveJointOptimal(scenario,activeInventory);
            optimalEval=OrchardJointOptimizer.EvaluatePlan(scenario,activeInventory,optimalPlan);
        }

        void ComparePage(RectTransform p)
        {
            Solve();
            onOptimizeSuccessSfx?.Invoke();
            Top(p,"联合优化    /    果品分配   ×   车辆路径    /    同一批库存");
            var r=book.Panel(p,66,165,1210,842,true);
            book.Heading(r,"route","发车顺序对比",44,40,White);
            book.Label(r,"色块宽度表示行驶、等待及卸货用时，灰色为返仓。",44,105,1114,52,25,Mint);
            float end=Mathf.Max(1,manualEval.vehicleRoutes.Concat(optimalEval.vehicleRoutes).Max(v=>v.returnTimeMin));
            for(int i=0;i<2;i++)
            {
                var e=i==0?manualEval:optimalEval;
                int y=183+i*287;
                book.Label(r,i==0?"我的方案":"推荐方案",44,y,350,55,31,White);
                book.Label(r,$"准时 {Timely(e)} 单     ·     迟到 {e.totalLateMinutes:0.0} 分钟     ·     净收益 {Money(e.netProfit)}",368,y,794,55,26,i==0?Gold:Mint,Right);
                foreach(var v in e.vehicleRoutes)
                {
                    int top=y+76+90*(v.vehicleId-1);
                    book.Label(r,v.vehicleName,44,top,113,74,25,White);
                    book.Fill(r,171,top,992,74,"032C2E",13);
                    float cursor=0;
                    if(!v.isDispatched)book.Label(r,"待命",198,top,900,74,24,Mint);
                    foreach(var s in v.stops)
                    {
                        var o=scenario.orders[s.orderIndex];
                        float start=cursor;
                        cursor=(Mathf.Max(s.arrivalMin,o.windowStartMin)+scenario.vehicles[v.vehicleId-1].stopServiceMin)/end*992;
                        float width=Math.Max(1,cursor-start-3);
                        var block=book.Fill(r,171+start,top,width,74,Markers[s.orderIndex],10);
                        string name=width>156?o.merchantName.Substring(0,2):o.code;
                        if(width>66)name+="\n"+FormatClock(s.arrivalMin)+(s.lateMinutes>0?" !":"");
                        book.Label(block.transform,name,0,0,width,74,22,White,Center);
                    }
                    float back=992*v.returnTimeMin/end-cursor;
                    if(back>0)
                    {
                        book.Fill(r,171+cursor,top,back,74,"476769",10);
                        if(back>=82)book.Label(r,FormatClock(v.returnTimeMin),171+cursor,top,back,74,22,White,Center);
                    }
                }
            }
            book.Label(r,"08:00  发车",170,735,343,60,25,Mint);
            book.Label(r,"!  迟到",552,735,260,60,24,Gold,Center);
            book.Label(r,FormatClock(end)+"  全部返仓",820,735,340,60,25,Mint,Right);
            var side=book.Panel(p,1306,165,548,842,true);
            book.Heading(side,"flag","推荐配果",39,37,White);
            book.Label(side,"商户",37,108,171,54,24,Mint);
            for(int i=0;i<3;i++)book.Label(side,((FruitGrade)i).ToString(),208+i*104,108,80,54,24,Mint,Center);
            foreach(var a in optimalPlan.assignments)
            {
                int y=175+a.orderIndex*64;
                book.Label(side,scenario.orders[a.orderIndex].merchantName,37,y,171,50,25,White);
                for(int i=0;i<3;i++)book.Label(side,a.GetAlloc((FruitGrade)i).ToString(),208+i*104,y,80,50,26,White,Center);
            }
            book.Fill(side,39,437,466,2,"35716F");
            Pair(side,"配送里程",$"{optimalEval.totalDistanceKm:0.0} km",463,548,White);
            Pair(side,"迟到罚金",Money(Fines(optimalEval)),520,548,White);
            Pair(side,"净收益变化",Delta(),582,548,Mint,32);
            book.Main(side,"回放推荐方案",58,654,432,()=>Preview(true));
            book.Btn(side,"直接查看结算   →",74,757,400,61,()=>TurnPage(5),Teal,Mint);
        }

        string Delta() => (optimalEval.netProfit-manualEval.netProfit).ToString("+0.00;-0.00;0.00")+" 元";

        void ReceiptPage(RectTransform p)
        {
            book.Label(p,"配送结算",500,57,920,108,72,Cream,Center,true);
            book.Label(p,$"第二关    ·    统筹优化    ·    可配送 {activeInventory.TotalSellable} {Unit}",500,172,920,52,28,White,Center);
            for(int i=0;i<2;i++)
            {
                var e=i==0?manualEval:optimalEval;
                var r=book.Panel(p,207+i*772,267,734,568);
                if(i==1)book.Fill(r,5,5,724,558,"DEF8EF",24);
                book.Label(r,i==0?"我的排单":"智能调度",46,29,422,75,43);
                book.Art(r,i==0?"A":"C",461,-44,235,162);
                book.Label(r,"净收益",46,108,160,73,28,Muted);
                book.Label(r,Money(e.netProfit),188,100,475,83,55,i==0?Orange:Green);
                book.Fill(r,40,206,654,2,"BFCBB8");
                Pair(r,"销售收入",Money(e.grossRevenue),222,734);
                Pair(r,"分拣包装费",Money(e.sortingPackagingCost),276,734);
                Pair(r,"出车及里程",Money(e.totalTransportCost-Fines(e)),330,734);
                Pair(r,"迟到罚金",Money(Fines(e)),384,734);
                Pair(r,"准时 / 已配送",$"{Timely(e)} / {e.vehicleRoutes.Sum(v=>v.stops.Count)} 单",438,734);
                Pair(r,"订单满足率",$"{e.orderFulfillmentRate:P1}",492,734);
            }
            int extra=optimalPlan.assignments[0].allocA-manualPlan.assignments[0].allocA;
            string insight=extra>0 ? $"礼盒坊只收 A 级果，推荐方案多供 {extra} {Unit}，每枚毛利 {scenario.orders[0].GetUnitMargin(FruitGrade.A):0.00} 元。" :
                $"配送里程 {manualEval.totalDistanceKm:0.0} → {optimalEval.totalDistanceKm:0.0} 公里，迟到 {manualEval.totalLateMinutes:0.0} → {optimalEval.totalLateMinutes:0.0} 分钟。";
            book.Label(p,$"净收益变化  {Delta()}      ·      {insight}",110,853,1700,69,31,Gold,Center);
            book.Btn(p,"重新排单",655,949,275,78,()=>{finished=false;TurnPage(2);},Cream,Green,30);
            book.Main(p,finished?"返回装箱清单":"完成任务",966,944,299,()=>{
                if(finished) { finished=false; TurnPage(0); return; }
                finished=true;
                TurnPage(5);
                var r=book.Panel(book.Shade(),505,314,910,452);
                book.Label(r,"第二关已完成",0,69,910,93,53,Ink,Center,true);
                book.Label(r,"本批净收益变化  "+Delta(),0,184,910,67,30,Green,Center);
                book.Btn(r,"查看结算",152,298,280,79,CloseSheet,Pale,Ink,29);
                book.Btn(r,"返回首页",478,298,280,79,()=>{
                    OrchardLevelHandoff.Clear();
                    UnityEngine.SceneManagement.SceneManager.LoadScene("PrologueScene");
                },Green,White,29);
            });
        }
    }
}
