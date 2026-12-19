using System;
using System.Collections.Generic;
using UnityEngine;

namespace JinChengZhiNong.Dispatch
{
    /// <summary>
    /// 脐橙品质分级枚举（与第一关视觉识别及项目方案保持一致）
    /// </summary>
    public enum FruitGrade
    {
        /// <summary>精品果 A：外观完整、成熟度高，可供应礼盒/商超/集市/加工</summary>
        A = 0,
        /// <summary>普通果 B：轻微瑕点或中等规格，可供应商超/集市/加工</summary>
        B = 1,
        /// <summary>加工果 C：表面缺陷或偏小，仅进入合规果汁加工渠道</summary>
        C = 2,
        /// <summary>不合格果 D：病虫/腐烂/严重损伤，剔除不可售</summary>
        D = 3
    }

    /// <summary>
    /// 第一关向第二关交接的标准数据包（支持直接传批次库存，或传采摘抽样数并按比例放大）
    /// </summary>
    [Serializable]
    public sealed class Level1BatchResult
    {
        [Header("批次来源标识")]
        public string sourceLabel = "默认演示库存（未接入第一关时启用）";
        public bool isFromLevel1 = false;

        [Header("第二关可用批次库存（经过抽样映射/AI复核后的实际数量）")]
        public int countA = 100;
        public int countB = 150;
        public int countC = 80;
        public int countD = 20;

        [Header("第一关过程指标（可选，用于顶部承接提示与闭环汇报）")]
        public int rawSampleCount = 17;
        public int scaleFactor = 20;
        public int humanMisclassifiedSamples = 2;
        public int aiCorrectedCount = 20;
        public float level1HumanTimeSeconds = 42.5f;
        public float level1AiTimeSeconds = 11.2f;
        public float level1HumanRevenue = 0f;
        public float level1AiRevenue = 0f;

        /// <summary>
        /// 单位展示文案，默认“枚”（可改为“箱”或“kg”）
        /// </summary>
        public string unitLabel = "枚";

        public int TotalSellable => Mathf.Max(0, countA) + Mathf.Max(0, countB) + Mathf.Max(0, countC);
        public int TotalAll => TotalSellable + Mathf.Max(0, countD);

        public int GetCount(FruitGrade grade)
        {
            switch (grade)
            {
                case FruitGrade.A: return Mathf.Max(0, countA);
                case FruitGrade.B: return Mathf.Max(0, countB);
                case FruitGrade.C: return Mathf.Max(0, countC);
                case FruitGrade.D: return Mathf.Max(0, countD);
                default: return 0;
            }
        }

        public void SetCount(FruitGrade grade, int value)
        {
            int clamped = Mathf.Max(0, value);
            switch (grade)
            {
                case FruitGrade.A: countA = clamped; break;
                case FruitGrade.B: countB = clamped; break;
                case FruitGrade.C: countC = clamped; break;
                case FruitGrade.D: countD = clamped; break;
            }
        }

        public Level1BatchResult Clone()
        {
            return new Level1BatchResult
            {
                sourceLabel = sourceLabel,
                isFromLevel1 = isFromLevel1,
                countA = countA,
                countB = countB,
                countC = countC,
                countD = countD,
                rawSampleCount = rawSampleCount,
                scaleFactor = scaleFactor,
                humanMisclassifiedSamples = humanMisclassifiedSamples,
                aiCorrectedCount = aiCorrectedCount,
                level1HumanTimeSeconds = level1HumanTimeSeconds,
                level1AiTimeSeconds = level1AiTimeSeconds,
                level1HumanRevenue = level1HumanRevenue,
                level1AiRevenue = level1AiRevenue,
                unitLabel = unitLabel
            };
        }

        /// <summary>
        /// 标准默认演示库存（A=100, B=150, C=80, D=20）
        /// </summary>
        public static Level1BatchResult CreateDefaultDemo()
        {
            return new Level1BatchResult
            {
                sourceLabel = "默认演示库存（已预留第一关自动接入接口）",
                isFromLevel1 = false,
                countA = 100,
                countB = 150,
                countC = 80,
                countD = 20,
                rawSampleCount = 17,
                scaleFactor = 20,
                humanMisclassifiedSamples = 2,
                aiCorrectedCount = 20,
                level1HumanTimeSeconds = 42.5f,
                level1AiTimeSeconds = 11.2f,
                unitLabel = "枚"
            };
        }
    }

    /// <summary>
    /// 单个商家订单配置（融合：品质准入、售价与分拣成本、地图坐标、收货时间窗）
    /// </summary>
    [Serializable]
    public sealed class MerchantOrderConfig
    {
        public string code;          // 如 "01"
        public string merchantName;  // 如 "西园礼盒坊"
        public string channelTag;    // 如 "精品礼盒"
        public int demand;           // 需求上限
        public float unitPrice;      // 订单单价（元/枚）
        public float sortingCostA;   // 分配 A 级时的单果分拣包装成本
        public float sortingCostB;   // 分配 B 级时的单果分拣包装成本
        public float sortingCostC;   // 分配 C 级时的单果分拣包装成本
        public bool acceptA;
        public bool acceptB;
        public bool acceptC;

        /// <summary>归一化地图坐标 (0..1, 0..1)，左下为(0,0)，右上为(1,1)</summary>
        public Vector2 mapNormalizedPos;

        /// <summary>收货时间窗（相对 08:00 的分钟数，例如 10 表示 08:10）</summary>
        public float windowStartMin;
        public float windowEndMin;

        public bool Accepts(FruitGrade grade)
        {
            switch (grade)
            {
                case FruitGrade.A: return acceptA;
                case FruitGrade.B: return acceptB;
                case FruitGrade.C: return acceptC;
                default: return false;
            }
        }

        public float GetSortingCost(FruitGrade grade)
        {
            switch (grade)
            {
                case FruitGrade.A: return sortingCostA;
                case FruitGrade.B: return sortingCostB;
                case FruitGrade.C: return sortingCostC;
                default: return 0f;
            }
        }

        public float GetUnitMargin(FruitGrade grade)
        {
            return unitPrice - GetSortingCost(grade);
        }

        public string GetAcceptedGradesText()
        {
            var list = new List<string>(3);
            if (acceptA) list.Add("A");
            if (acceptB) list.Add("B");
            if (acceptC) list.Add("C");
            if (list.Count == 1) return "只收 " + list[0];
            return "收 " + string.Join(" / ", list);
        }

        public string GetTimeWindowText()
        {
            return $"{FormatClock(windowStartMin)} - {FormatClock(windowEndMin)}";
        }

        public static string FormatClock(float minutesFromEight)
        {
            int totalMin = 8 * 60 + Mathf.RoundToInt(minutesFromEight);
            int h = (totalMin / 60) % 24;
            int m = totalMin % 60;
            return $"{h:00}:{m:00}";
        }
    }

    /// <summary>
    /// 配送车辆配置（对齐团队“一号车 / 二号车”风格）
    /// </summary>
    [Serializable]
    public sealed class VehicleConfig
    {
        public int vehicleId;        // 1 或 2
        public string vehicleName;   // "一号车" / "二号车"
        public int capacity;         // 最大载果量
        public float speedKmPerHour; // 车速 km/h
        public float baseDispatchFee;// 发车固定费用（仅发车时计费）
        public float costPerKm;      // 里程运费（元/km）
        public float stopServiceMin; // 每站装卸停留（分钟）
        public Color32 themeColor;   // 地图路线主色
    }

    /// <summary>
    /// 整个第二关的场景配置（仓库位置、4 家商户、2 辆配送车、地图里程比例、超时罚金）
    /// </summary>
    [Serializable]
    public sealed class DispatchScenarioConfig
    {
        public string depotName = "合作社仓库";
        public Vector2 depotMapPos = new Vector2(0.55f, 0.49f);
        public float mapWidthKm = 10.0f;
        public float mapHeightKm = 6.2f;
        public float latePenaltyPerMin = 4.0f;
        public List<MerchantOrderConfig> orders = new List<MerchantOrderConfig>();
        public List<VehicleConfig> vehicles = new List<VehicleConfig>();

        public float DistanceKm(Vector2 aNorm, Vector2 bNorm)
        {
            float dx = (aNorm.x - bNorm.x) * mapWidthKm;
            float dy = (aNorm.y - bNorm.y) * mapHeightKm;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// 按库存规模自动生成对齐团队地图布局的 4 商户 + 2 车辆配置
        /// </summary>
        public static DispatchScenarioConfig CreateDefault(Level1BatchResult inventory)
        {
            // 若第一关直接传入极小抽样数（例如未放大，总可售 <= 40），自动同比缩放需求与车容，保证体验始终饱满
            float scale = 1f;
            if (inventory != null && inventory.TotalSellable > 0 && inventory.TotalSellable < 80)
            {
                scale = Mathf.Clamp(inventory.TotalSellable / 330f, 0.04f, 1f);
            }

            int ScaleQty(int baseVal, int minVal) => Mathf.Max(minVal, Mathf.RoundToInt(baseVal * scale));

            var cfg = new DispatchScenarioConfig
            {
                depotName = "合作社仓库",
                depotMapPos = new Vector2(0.56f, 0.48f),
                mapWidthKm = 10.0f,
                mapHeightKm = 6.2f,
                latePenaltyPerMin = 4.0f
            };

            cfg.orders.Add(new MerchantOrderConfig
            {
                code = "01",
                merchantName = "西园礼盒坊",
                channelTag = "精品礼盒",
                demand = ScaleQty(80, 3),
                unitPrice = 5.50f,
                sortingCostA = 0.50f,
                sortingCostB = 0.50f,
                sortingCostC = 0.50f,
                acceptA = true,
                acceptB = false,
                acceptC = false,
                mapNormalizedPos = new Vector2(0.21f, 0.58f),
                windowStartMin = 10f,
                windowEndMin = 30f
            });

            cfg.orders.Add(new MerchantOrderConfig
            {
                code = "02",
                merchantName = "东湖社区超",
                channelTag = "社区商超",
                demand = ScaleQty(110, 4),
                unitPrice = 3.40f,
                sortingCostA = 0.30f,
                sortingCostB = 0.30f,
                sortingCostC = 0.30f,
                acceptA = true,
                acceptB = true,
                acceptC = false,
                mapNormalizedPos = new Vector2(0.83f, 0.23f),
                windowStartMin = 0f,
                windowEndMin = 18f
            });

            cfg.orders.Add(new MerchantOrderConfig
            {
                code = "03",
                merchantName = "北街鲜果集",
                channelTag = "鲜果集市",
                demand = ScaleQty(90, 4),
                unitPrice = 3.10f,
                sortingCostA = 0.20f,
                sortingCostB = 0.20f,
                sortingCostC = 0.20f,
                acceptA = true,
                acceptB = true,
                acceptC = false,
                mapNormalizedPos = new Vector2(0.36f, 0.78f),
                windowStartMin = 0f,
                windowEndMin = 17f
            });

            cfg.orders.Add(new MerchantOrderConfig
            {
                code = "04",
                merchantName = "南苑加工厂",
                channelTag = "果汁加工",
                demand = ScaleQty(100, 3),
                unitPrice = 1.50f,
                sortingCostA = 0.10f,
                sortingCostB = 0.10f,
                sortingCostC = 0.10f,
                acceptA = true,
                acceptB = true,
                acceptC = true,
                mapNormalizedPos = new Vector2(0.69f, 0.35f),
                windowStartMin = 12f,
                windowEndMin = 34f
            });

            cfg.vehicles.Add(new VehicleConfig
            {
                vehicleId = 1,
                vehicleName = "一号车",
                capacity = ScaleQty(210, 8),
                speedKmPerHour = 24f,
                baseDispatchFee = 18f,
                costPerKm = 3.5f,
                stopServiceMin = 3f,
                themeColor = new Color32(17, 109, 82, 255) // 森林绿
            });

            cfg.vehicles.Add(new VehicleConfig
            {
                vehicleId = 2,
                vehicleName = "二号车",
                capacity = ScaleQty(180, 7),
                speedKmPerHour = 18f,
                baseDispatchFee = 14f,
                costPerKm = 2.8f,
                stopServiceMin = 3f,
                themeColor = new Color32(204, 91, 27, 255) // 秭归暖橙
            });

            return cfg;
        }
    }

    /// <summary>
    /// 单个订单的分配决策（分拣数量 + 承运车辆 + 站序）
    /// </summary>
    [Serializable]
    public sealed class OrderAssignment
    {
        public int orderIndex;
        public int allocA;
        public int allocB;
        public int allocC;
        /// <summary>0 = 暂不派车, 1 = 一号车, 2 = 二号车</summary>
        public int vehicleId = 1;
        /// <summary>站序（1..4，同一车辆内按此升序访问）</summary>
        public int stopOrder = 1;

        public int TotalAllocated => allocA + allocB + allocC;

        public int GetAlloc(FruitGrade grade)
        {
            switch (grade)
            {
                case FruitGrade.A: return allocA;
                case FruitGrade.B: return allocB;
                case FruitGrade.C: return allocC;
                default: return 0;
            }
        }

        public void SetAlloc(FruitGrade grade, int value)
        {
            int v = Mathf.Max(0, value);
            switch (grade)
            {
                case FruitGrade.A: allocA = v; break;
                case FruitGrade.B: allocB = v; break;
                case FruitGrade.C: allocC = v; break;
            }
        }

        public OrderAssignment Clone()
        {
            return new OrderAssignment
            {
                orderIndex = orderIndex,
                allocA = allocA,
                allocB = allocB,
                allocC = allocC,
                vehicleId = vehicleId,
                stopOrder = stopOrder
            };
        }
    }

    /// <summary>
    /// 一套完整的分拣 + 配送联合方案（人工方案与算法方案共用同一结构）
    /// </summary>
    [Serializable]
    public sealed class DispatchPlan
    {
        public List<OrderAssignment> assignments = new List<OrderAssignment>();

        public DispatchPlan Clone()
        {
            var copy = new DispatchPlan();
            for (int i = 0; i < assignments.Count; i++)
                copy.assignments.Add(assignments[i].Clone());
            return copy;
        }

        public int GetUsedGrade(FruitGrade grade)
        {
            int sum = 0;
            for (int i = 0; i < assignments.Count; i++)
                sum += assignments[i].GetAlloc(grade);
            return sum;
        }

        public int GetVehicleLoad(int vehicleId)
        {
            int sum = 0;
            for (int i = 0; i < assignments.Count; i++)
            {
                if (assignments[i].vehicleId == vehicleId)
                    sum += assignments[i].TotalAllocated;
            }
            return sum;
        }
    }

    public sealed class RouteStopDetail
    {
        public int orderIndex;
        public string merchantName;
        public int quantity;
        public float arrivalMin;
        public float lateMinutes;
        public float windowEndMin;
    }

    public sealed class VehicleRouteEvaluation
    {
        public int vehicleId;
        public string vehicleName;
        public int load;
        public int capacity;
        public bool isOverCapacity;
        public bool isDispatched;
        public float totalDistanceKm;
        public float returnTimeMin;
        public float totalLateMinutes;
        public float baseFee;
        public float mileageFee;
        public float latePenaltyFee;
        public float totalTransportCost => baseFee + mileageFee + latePenaltyFee;
        public readonly List<RouteStopDetail> stops = new List<RouteStopDetail>();
    }

    /// <summary>
    /// 联合方案的完整财务与运营评估指标
    /// </summary>
    public sealed class PlanEvaluation
    {
        public float grossRevenue;          // 销售总收入
        public float sortingPackagingCost;  // 分拣与包装成本
        public float grossMargin;           // 分拣毛利 = 销售收入 - 分拣成本
        public float totalTransportCost;    // 配送总成本（发车费 + 里程费 + 超时罚金）
        public float netProfit;             // 联合净收益 = 分拣毛利 - 配送总成本

        public float totalDistanceKm;
        public float totalLateMinutes;
        public int totalAllocatedFruit;
        public int totalDemand;
        public int totalSellableInventory;
        public int unallocatedSellableFruit;
        public int downgradedPremiumA;      // 精品果 A 被降级用于非礼盒渠道的数量
        public float orderFulfillmentRate;  // 0..1

        public bool hasCapacityViolation;
        public bool hasUnroutedAllocation;  // 分配了果子但未指派车辆的警告标志
        public readonly List<VehicleRouteEvaluation> vehicleRoutes = new List<VehicleRouteEvaluation>();

        public VehicleRouteEvaluation GetVehicleRoute(int vehicleId)
        {
            for (int i = 0; i < vehicleRoutes.Count; i++)
                if (vehicleRoutes[i].vehicleId == vehicleId)
                    return vehicleRoutes[i];
            return null;
        }
    }

    /// <summary>
    /// 人工方案 vs 智能统筹算法方案的最终对比结果
    /// </summary>
    public sealed class ComparisonSummary
    {
        public DispatchPlan humanPlan;
        public PlanEvaluation humanEval;
        public DispatchPlan optimalPlan;
        public PlanEvaluation optimalEval;

        public float NetProfitDelta => optimalEval.netProfit - humanEval.netProfit;
        public float TransportCostSaved => humanEval.totalTransportCost - optimalEval.totalTransportCost;
        public float FulfillmentDelta => optimalEval.orderFulfillmentRate - humanEval.orderFulfillmentRate;
        public int DowngradeReduced => humanEval.downgradedPremiumA - optimalEval.downgradedPremiumA;
    }
}
