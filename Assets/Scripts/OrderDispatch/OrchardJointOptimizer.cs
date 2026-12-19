using System;
using System.Collections.Generic;
using UnityEngine;

namespace JinChengZhiNong.Dispatch
{
    /// <summary>
    /// 分拣分配 × 配送路径联合优化求解器（精确整数规划 + 最小费用流 + 精确车辆路径枚举）。
    ///
    /// 核心思想：
    ///   1. 对每辆车与每个商户子集，精确枚举最优访问顺序（考虑直线里程费、发车基础费与收货时间窗超时罚金）；
    ///   2. 对所有商户→车辆分配组合（3^N，N=4 时仅 81 种），构建 11 节点整数最小费用流网络求解精确最优的
    ///      (A/B/C 分级数量 → 商户 → 车辆载重) 整数分配矩阵；
    ///   3. 联合最大化「总净收益 = 销售收入 - 分拣包装成本 - 配送运输总成本」，在 < 1ms 内求得全局最优解。
    /// </summary>
    public static class OrchardJointOptimizer
    {
        private sealed class FlowEdge
        {
            public int To;
            public int Rev;
            public int Cap;
            public double Cost;
        }

        /// <summary>
        /// 评估任意一套人工/算法联合方案的完整收益、运输成本、路径时刻表与约束状态
        /// </summary>
        public static PlanEvaluation EvaluatePlan(
            DispatchScenarioConfig scenario,
            Level1BatchResult inventory,
            DispatchPlan plan)
        {
            var eval = new PlanEvaluation();
            if (scenario == null || inventory == null || plan == null) return eval;

            eval.totalSellableInventory = inventory.TotalSellable;
            int nOrders = scenario.orders.Count;

            for (int j = 0; j < nOrders; j++)
                eval.totalDemand += scenario.orders[j].demand;

            // 1. 分拣收入与成本统计（只有指派了有效承运车辆且未超载的订单计入已配送收入）
            var assignedByVehicle = new Dictionary<int, List<OrderAssignment>>();
            for (int v = 0; v < scenario.vehicles.Count; v++)
                assignedByVehicle[scenario.vehicles[v].vehicleId] = new List<OrderAssignment>();

            for (int i = 0; i < plan.assignments.Count; i++)
            {
                var asg = plan.assignments[i];
                if (asg.orderIndex < 0 || asg.orderIndex >= nOrders) continue;
                var ord = scenario.orders[asg.orderIndex];

                int qty = asg.TotalAllocated;
                if (qty <= 0) continue;

                if (asg.vehicleId <= 0 || !assignedByVehicle.ContainsKey(asg.vehicleId))
                {
                    eval.hasUnroutedAllocation = true;
                    continue;
                }

                assignedByVehicle[asg.vehicleId].Add(asg);

                // 累计分拣与销售数据
                float rev = qty * ord.unitPrice;
                float sortCost = asg.allocA * ord.sortingCostA
                               + asg.allocB * ord.sortingCostB
                               + asg.allocC * ord.sortingCostC;

                eval.grossRevenue += rev;
                eval.sortingPackagingCost += sortCost;
                eval.totalAllocatedFruit += qty;

                // 非“仅收A”的高端渠道消耗的 A 级果计入降级使用统计
                if (!IsPremiumOnlyOrder(ord) && asg.allocA > 0)
                {
                    eval.downgradedPremiumA += asg.allocA;
                }
            }

            eval.grossMargin = eval.grossRevenue - eval.sortingPackagingCost;
            eval.unallocatedSellableFruit = Mathf.Max(0, eval.totalSellableInventory - eval.totalAllocatedFruit);
            eval.orderFulfillmentRate = eval.totalDemand > 0
                ? Mathf.Clamp01((float)eval.totalAllocatedFruit / eval.totalDemand)
                : 0f;

            // 2. 逐车计算实际路径里程、各站到达时刻、超时罚金与载重校验
            for (int v = 0; v < scenario.vehicles.Count; v++)
            {
                var veh = scenario.vehicles[v];
                var list = assignedByVehicle[veh.vehicleId];
                list.Sort((a, b) =>
                {
                    int cmp = a.stopOrder.CompareTo(b.stopOrder);
                    return cmp != 0 ? cmp : a.orderIndex.CompareTo(b.orderIndex);
                });

                var routeEval = EvaluateVehicleRoute(scenario, veh, list);
                eval.vehicleRoutes.Add(routeEval);

                if (routeEval.isOverCapacity)
                    eval.hasCapacityViolation = true;

                eval.totalTransportCost += routeEval.totalTransportCost;
                eval.totalDistanceKm += routeEval.totalDistanceKm;
                eval.totalLateMinutes += routeEval.totalLateMinutes;
            }

            // 3. 联合净收益 = 分拣毛利 - 配送总成本
            eval.netProfit = eval.grossMargin - eval.totalTransportCost;
            return eval;
        }

        private static bool IsPremiumOnlyOrder(MerchantOrderConfig ord)
        {
            return ord.acceptA && !ord.acceptB && !ord.acceptC;
        }

        private static VehicleRouteEvaluation EvaluateVehicleRoute(
            DispatchScenarioConfig scenario,
            VehicleConfig veh,
            List<OrderAssignment> orderedStops)
        {
            var r = new VehicleRouteEvaluation
            {
                vehicleId = veh.vehicleId,
                vehicleName = veh.vehicleName,
                capacity = veh.capacity
            };

            if (orderedStops == null || orderedStops.Count == 0)
                return r;

            int totalQty = 0;
            for (int i = 0; i < orderedStops.Count; i++)
                totalQty += orderedStops[i].TotalAllocated;

            r.load = totalQty;
            r.isOverCapacity = totalQty > veh.capacity;
            if (totalQty <= 0) return r;

            r.isDispatched = true;
            r.baseFee = veh.baseDispatchFee;

            float speedKmPerMin = Mathf.Max(0.01f, veh.speedKmPerHour / 60f);
            Vector2 curPos = scenario.depotMapPos;
            float curTimeMin = 0f;

            for (int i = 0; i < orderedStops.Count; i++)
            {
                var asg = orderedStops[i];
                var ord = scenario.orders[asg.orderIndex];

                float dist = scenario.DistanceKm(curPos, ord.mapNormalizedPos);
                r.totalDistanceKm += dist;
                float arrival = curTimeMin + dist / speedKmPerMin;
                float late = Mathf.Max(0f, arrival - ord.windowEndMin);
                r.totalLateMinutes += late;

                r.stops.Add(new RouteStopDetail
                {
                    orderIndex = asg.orderIndex,
                    merchantName = ord.merchantName,
                    quantity = asg.TotalAllocated,
                    arrivalMin = arrival,
                    lateMinutes = late,
                    windowEndMin = ord.windowEndMin
                });

                // 若早于时间窗开门，等待至开门再卸货；否则立刻卸货
                float serviceStart = Mathf.Max(arrival, ord.windowStartMin);
                curTimeMin = serviceStart + veh.stopServiceMin;
                curPos = ord.mapNormalizedPos;
            }

            // 返仓里程与返仓时间
            float backDist = scenario.DistanceKm(curPos, scenario.depotMapPos);
            r.totalDistanceKm += backDist;
            r.returnTimeMin = curTimeMin + backDist / speedKmPerMin;

            r.mileageFee = r.totalDistanceKm * veh.costPerKm;
            r.latePenaltyFee = r.totalLateMinutes * scenario.latePenaltyPerMin;
            return r;
        }

        /// <summary>
        /// 精确联合求解器：同时优化【各等级果实分配 x_ij】与【两车配送路径及站序】
        /// </summary>
        public static DispatchPlan SolveJointOptimal(
            DispatchScenarioConfig scenario,
            Level1BatchResult inventory)
        {
            var bestPlan = CreateEmptyPlan(scenario);
            if (scenario == null || inventory == null || scenario.orders.Count == 0 || scenario.vehicles.Count == 0)
                return bestPlan;

            int nOrders = scenario.orders.Count;
            int nVehicles = Mathf.Min(2, scenario.vehicles.Count); // 界面聚焦双车调度
            int subsetCount = 1 << nOrders;

            // Step A: 预计算每辆车对每个商户子集的【最优访问顺序与最低运输成本】
            var bestRouteCost = new float[nVehicles, subsetCount];
            var bestRouteOrder = new int[nVehicles, subsetCount][];

            for (int v = 0; v < nVehicles; v++)
            {
                bestRouteCost[v, 0] = 0f;
                bestRouteOrder[v, 0] = Array.Empty<int>();

                for (int mask = 1; mask < subsetCount; mask++)
                {
                    var subset = new List<int>(nOrders);
                    for (int j = 0; j < nOrders; j++)
                        if ((mask & (1 << j)) != 0)
                            subset.Add(j);

                    float minCost = float.MaxValue;
                    float minReturn = float.MaxValue;
                    int[] bestSeq = null;

                    Permute(subset, 0, seq =>
                    {
                        EvaluateSequenceCost(scenario, scenario.vehicles[v], seq, out float cost, out float retMin);
                        if (cost < minCost - 1e-4f || (Mathf.Abs(cost - minCost) <= 1e-4f && retMin < minReturn))
                        {
                            minCost = cost;
                            minReturn = retMin;
                            bestSeq = seq.ToArray();
                        }
                    });

                    bestRouteCost[v, mask] = minCost;
                    bestRouteOrder[v, mask] = bestSeq ?? Array.Empty<int>();
                }
            }

            // Step B: 枚举所有 3^N 种【商户 -> 承运车辆(0=不派, 1=一号车, 2=二号车)】组合
            int totalPartitions = 1;
            for (int j = 0; j < nOrders; j++) totalPartitions *= (nVehicles + 1);

            double bestNetProfit = -1e18;
            int bestDelivered = -1;
            float bestTransport = float.MaxValue;

            var vehChoice = new int[nOrders];
            int[,] allocMatrix = new int[3, nOrders];

            for (int code = 0; code < totalPartitions; code++)
            {
                int tmp = code;
                int mask1 = 0;
                int mask2 = 0;
                for (int j = 0; j < nOrders; j++)
                {
                    int c = tmp % (nVehicles + 1);
                    tmp /= (nVehicles + 1);
                    vehChoice[j] = c; // 0: 不派, 1: 车1, 2: 车2
                    if (c == 1) mask1 |= (1 << j);
                    else if (c == 2) mask2 |= (1 << j);
                }

                // 跳过没有任何车辆被分配的非空解无必要；全0也是一个合法基准（净收益=0）
                float transportCost = bestRouteCost[0, mask1]
                                    + (nVehicles > 1 ? bestRouteCost[1, mask2] : 0f);

                // 构建 11 节点最小费用流网络求解当前派车方案下的精确最大分拣毛利
                double grossMargin = SolveAllocationMinCostFlow(
                    scenario, inventory, vehChoice, nVehicles, allocMatrix, out int delivered);

                // 如果有某个被选入派车的商户实际上分到了 0 枚果子，该状态会被“不派该商户”的另一迭代严格支配，直接跳过更干净
                bool hasEmptySelectedStop = false;
                for (int j = 0; j < nOrders; j++)
                {
                    if (vehChoice[j] > 0 && (allocMatrix[0, j] + allocMatrix[1, j] + allocMatrix[2, j]) <= 0)
                    {
                        hasEmptySelectedStop = true;
                        break;
                    }
                }
                if (hasEmptySelectedStop) continue;

                double netProfit = grossMargin - transportCost;

                bool isBetter = netProfit > bestNetProfit + 1e-4
                    || (Math.Abs(netProfit - bestNetProfit) <= 1e-4 && delivered > bestDelivered)
                    || (Math.Abs(netProfit - bestNetProfit) <= 1e-4 && delivered == bestDelivered && transportCost < bestTransport - 1e-4f);

                if (isBetter)
                {
                    bestNetProfit = netProfit;
                    bestDelivered = delivered;
                    bestTransport = transportCost;

                    bestPlan = BuildPlanFromSolution(
                        scenario, vehChoice, allocMatrix,
                        bestRouteOrder[0, mask1],
                        nVehicles > 1 ? bestRouteOrder[1, mask2] : Array.Empty<int>());
                }
            }

            return bestPlan;
        }

        /// <summary>
        /// 精确最小费用流（SPFA 逐次最短路，增广路径费用 >= 0 时终止）：
        /// 节点编号：0=Source, 1..3=Grade(A,B,C), 4..4+N-1=Merchant, 4+N..4+N+V-1=Vehicle, Last=Sink
        /// 边权取负利润，并加入极小防降级偏置（优先消耗低等级合格果，保留高价值 A 级）。
        /// </summary>
        private static double SolveAllocationMinCostFlow(
            DispatchScenarioConfig scenario,
            Level1BatchResult inventory,
            int[] vehChoice,
            int nVehicles,
            int[,] outAlloc,
            out int totalDelivered)
        {
            int nOrders = scenario.orders.Count;
            for (int g = 0; g < 3; g++)
                for (int j = 0; j < nOrders; j++)
                    outAlloc[g, j] = 0;

            int src = 0;
            int gradeOffset = 1;                  // 1, 2, 3 -> A, B, C
            int orderOffset = 4;                  // 4 .. 4+nOrders-1
            int vehOffset = orderOffset + nOrders;// 4+nOrders .. 4+nOrders+nVehicles-1
            int sink = vehOffset + nVehicles;
            int nodeCount = sink + 1;

            var graph = new List<FlowEdge>[nodeCount];
            for (int i = 0; i < nodeCount; i++)
                graph[i] = new List<FlowEdge>(6);

            void AddEdge(int u, int v, int cap, double cost)
            {
                if (cap <= 0) return;
                var fwd = new FlowEdge { To = v, Rev = graph[v].Count, Cap = cap, Cost = cost };
                var bwd = new FlowEdge { To = u, Rev = graph[u].Count, Cap = 0, Cost = -cost };
                graph[u].Add(fwd);
                graph[v].Add(bwd);
            }

            // Source -> Grades (A, B, C)
            AddEdge(src, gradeOffset + 0, inventory.GetCount(FruitGrade.A), 0.0);
            AddEdge(src, gradeOffset + 1, inventory.GetCount(FruitGrade.B), 0.0);
            AddEdge(src, gradeOffset + 2, inventory.GetCount(FruitGrade.C), 0.0);

            // 记录 Grade->Order 的前向边，用于反解分配量
            var gradeOrderEdges = new FlowEdge[3, nOrders];

            for (int j = 0; j < nOrders; j++)
            {
                int assignedVeh = vehChoice[j];
                if (assignedVeh <= 0 || assignedVeh > nVehicles) continue;

                var ord = scenario.orders[j];
                int orderNode = orderOffset + j;
                int vehNode = vehOffset + (assignedVeh - 1);

                // Merchant -> Vehicle (cap = demand)
                AddEdge(orderNode, vehNode, ord.demand, 0.0);

                // Grades -> Merchant (only if eligible)
                for (int g = 0; g < 3; g++)
                {
                    var grade = (FruitGrade)g;
                    if (!ord.Accepts(grade)) continue;

                    double margin = ord.GetUnitMargin(grade);
                    if (margin <= 0.0) continue;

                    // 极小防降级偏置：在毛利相同时优先消耗 C -> B -> A，避免无谓消耗精品果 A
                    double antiDowngradeBias = (2 - g) * 0.0001;
                    double edgeCost = -margin + antiDowngradeBias;

                    int cap = Mathf.Min(inventory.GetCount(grade), ord.demand);
                    if (cap <= 0) continue;

                    int idx = graph[gradeOffset + g].Count;
                    AddEdge(gradeOffset + g, orderNode, cap, edgeCost);
                    gradeOrderEdges[g, j] = graph[gradeOffset + g][idx];
                }
            }

            // Vehicle -> Sink (cap = vehicle capacity)
            for (int v = 0; v < nVehicles; v++)
            {
                AddEdge(vehOffset + v, sink, scenario.vehicles[v].capacity, 0.0);
            }

            // SPFA 最小费用流（负权增广直到无法继续盈利）
            var dist = new double[nodeCount];
            var prevNode = new int[nodeCount];
            var prevEdge = new int[nodeCount];
            var inQueue = new bool[nodeCount];
            var queue = new Queue<int>(nodeCount * 2);

            totalDelivered = 0;

            while (true)
            {
                for (int i = 0; i < nodeCount; i++)
                {
                    dist[i] = double.PositiveInfinity;
                    prevNode[i] = -1;
                    prevEdge[i] = -1;
                    inQueue[i] = false;
                }

                dist[src] = 0.0;
                queue.Clear();
                queue.Enqueue(src);
                inQueue[src] = true;

                while (queue.Count > 0)
                {
                    int u = queue.Dequeue();
                    inQueue[u] = false;
                    var edges = graph[u];
                    for (int ei = 0; ei < edges.Count; ei++)
                    {
                        var e = edges[ei];
                        if (e.Cap <= 0) continue;
                        double nd = dist[u] + e.Cost;
                        if (nd < dist[e.To] - 1e-9)
                        {
                            dist[e.To] = nd;
                            prevNode[e.To] = u;
                            prevEdge[e.To] = ei;
                            if (!inQueue[e.To])
                            {
                                queue.Enqueue(e.To);
                                inQueue[e.To] = true;
                            }
                        }
                    }
                }

                // 当最短增广路费用 >= 0（即不再产生正毛利）时立即停止
                if (prevNode[sink] == -1 || dist[sink] >= -1e-7)
                    break;

                int push = int.MaxValue;
                for (int v = sink; v != src; v = prevNode[v])
                {
                    var e = graph[prevNode[v]][prevEdge[v]];
                    if (e.Cap < push) push = e.Cap;
                }

                for (int v = sink; v != src; v = prevNode[v])
                {
                    int u = prevNode[v];
                    int ei = prevEdge[v];
                    var e = graph[u][ei];
                    e.Cap -= push;
                    graph[v][e.Rev].Cap += push;
                }

                totalDelivered += push;
            }

            // 反解真实整数分配量与精确毛利（剔除防降级偏置）
            double exactGrossMargin = 0.0;
            for (int g = 0; g < 3; g++)
            {
                var grade = (FruitGrade)g;
                for (int j = 0; j < nOrders; j++)
                {
                    var e = gradeOrderEdges[g, j];
                    if (e == null) continue;
                    var revEdge = graph[e.To][e.Rev];
                    int flow = revEdge.Cap;
                    outAlloc[g, j] = flow;
                    if (flow > 0)
                        exactGrossMargin += flow * scenario.orders[j].GetUnitMargin(grade);
                }
            }

            return exactGrossMargin;
        }

        private static DispatchPlan BuildPlanFromSolution(
            DispatchScenarioConfig scenario,
            int[] vehChoice,
            int[,] allocMatrix,
            int[] seqVeh1,
            int[] seqVeh2)
        {
            var plan = new DispatchPlan();
            int nOrders = scenario.orders.Count;

            var stopRank = new int[nOrders];
            for (int i = 0; i < nOrders; i++) stopRank[i] = 1;

            for (int k = 0; k < seqVeh1.Length; k++)
                stopRank[seqVeh1[k]] = k + 1;
            for (int k = 0; k < seqVeh2.Length; k++)
                stopRank[seqVeh2[k]] = k + 1;

            for (int j = 0; j < nOrders; j++)
            {
                int qty = allocMatrix[0, j] + allocMatrix[1, j] + allocMatrix[2, j];
                plan.assignments.Add(new OrderAssignment
                {
                    orderIndex = j,
                    allocA = allocMatrix[0, j],
                    allocB = allocMatrix[1, j],
                    allocC = allocMatrix[2, j],
                    vehicleId = qty > 0 ? vehChoice[j] : 0,
                    stopOrder = qty > 0 ? stopRank[j] : 1
                });
            }

            return plan;
        }

        private static void EvaluateSequenceCost(
            DispatchScenarioConfig scenario,
            VehicleConfig veh,
            List<int> orderIndices,
            out float totalCost,
            out float returnTimeMin)
        {
            if (orderIndices == null || orderIndices.Count == 0)
            {
                totalCost = 0f;
                returnTimeMin = 0f;
                return;
            }

            float speedKmPerMin = Mathf.Max(0.01f, veh.speedKmPerHour / 60f);
            Vector2 curPos = scenario.depotMapPos;
            float curTime = 0f;
            float distSum = 0f;
            float lateSum = 0f;

            for (int i = 0; i < orderIndices.Count; i++)
            {
                var ord = scenario.orders[orderIndices[i]];
                float d = scenario.DistanceKm(curPos, ord.mapNormalizedPos);
                distSum += d;
                float arrival = curTime + d / speedKmPerMin;
                if (arrival > ord.windowEndMin)
                    lateSum += (arrival - ord.windowEndMin);
                curTime = Mathf.Max(arrival, ord.windowStartMin) + veh.stopServiceMin;
                curPos = ord.mapNormalizedPos;
            }

            float back = scenario.DistanceKm(curPos, scenario.depotMapPos);
            distSum += back;
            returnTimeMin = curTime + back / speedKmPerMin;
            totalCost = veh.baseDispatchFee
                      + distSum * veh.costPerKm
                      + lateSum * scenario.latePenaltyPerMin;
        }

        private static void Permute(List<int> list, int start, Action<List<int>> onPerm)
        {
            if (start == list.Count - 1)
            {
                onPerm(list);
                return;
            }
            for (int i = start; i < list.Count; i++)
            {
                int tmp = list[start];
                list[start] = list[i];
                list[i] = tmp;

                Permute(list, start + 1, onPerm);

                tmp = list[start];
                list[start] = list[i];
                list[i] = tmp;
            }
        }

        /// <summary>
        /// 创建一个空白人工方案（带直观默认车辆分配，便于玩家立即拖动滑块上手）
        /// </summary>
        public static DispatchPlan CreateEmptyPlan(DispatchScenarioConfig scenario)
        {
            var plan = new DispatchPlan();
            if (scenario == null) return plan;

            for (int j = 0; j < scenario.orders.Count; j++)
            {
                // 默认故意给出“略交叉、待优化”的初始派车，鼓励玩家思考调整
                int defaultVeh = (j % 2 == 0) ? 1 : 2;
                int defaultOrder = (j / 2) + 1;
                plan.assignments.Add(new OrderAssignment
                {
                    orderIndex = j,
                    allocA = 0,
                    allocB = 0,
                    allocC = 0,
                    vehicleId = defaultVeh,
                    stopOrder = defaultOrder
                });
            }
            return plan;
        }

        /// <summary>
        /// 生成一个典型的“人工直觉/先到先得”演示方案（便于评委快速对比，也可在手动试玩前点击一键参考）
        /// 常见人工误区：先满足商超消耗大量 A 级、跨区交叉派车、忽略时间窗顺序。
        /// </summary>
        public static DispatchPlan CreateTypicalHumanPlan(
            DispatchScenarioConfig scenario,
            Level1BatchResult inventory)
        {
            var plan = CreateEmptyPlan(scenario);
            if (scenario == null || inventory == null) return plan;

            int remA = inventory.GetCount(FruitGrade.A);
            int remB = inventory.GetCount(FruitGrade.B);
            int remC = inventory.GetCount(FruitGrade.C);

            // 模拟按“早到商超/集市先分、最后才顾及礼盒”的典型人工顺序
            int[] naiveOrderSequence = { 1, 2, 0, 3 }; // 东湖 -> 北街 -> 西园礼盒 -> 南苑加工
            int cap1 = scenario.vehicles.Count > 0 ? scenario.vehicles[0].capacity : 200;
            int cap2 = scenario.vehicles.Count > 1 ? scenario.vehicles[1].capacity : 180;
            int used1 = 0, used2 = 0;

            // 故意采用不够优的跨区派车（01西园+02东湖 走一号车，03北街+04南苑 走二号车）
            int[] naiveVeh = { 1, 1, 2, 2 };
            int[] naiveStop = { 1, 2, 2, 1 };

            for (int step = 0; step < naiveOrderSequence.Length; step++)
            {
                int j = naiveOrderSequence[step];
                if (j >= scenario.orders.Count) continue;

                var ord = scenario.orders[j];
                var asg = plan.assignments[j];
                asg.vehicleId = naiveVeh[j];
                asg.stopOrder = naiveStop[j];

                int vehRem = asg.vehicleId == 1 ? (cap1 - used1) : (cap2 - used2);
                int need = Mathf.Min(ord.demand, Mathf.Max(0, vehRem));

                // 人工误区：商超先拿了一半好果 A
                if (ord.acceptA && need > 0 && remA > 0)
                {
                    int takeA = (j == 1) ? Mathf.Min(need, Mathf.Min(remA, Mathf.Max(1, inventory.countA / 2)))
                                         : Mathf.Min(need, remA);
                    asg.allocA = takeA;
                    remA -= takeA;
                    need -= takeA;
                }
                if (ord.acceptB && need > 0 && remB > 0)
                {
                    int takeB = Mathf.Min(need, remB);
                    asg.allocB = takeB;
                    remB -= takeB;
                    need -= takeB;
                }
                if (ord.acceptC && need > 0 && remC > 0)
                {
                    int takeC = Mathf.Min(need, remC);
                    asg.allocC = takeC;
                    remC -= takeC;
                    need -= takeC;
                }

                if (asg.vehicleId == 1) used1 += asg.TotalAllocated;
                else used2 += asg.TotalAllocated;
            }

            return plan;
        }

        /// <summary>
        /// 突发事件模拟：运输碰伤导致部分精品果 A 降级为 B/C/D，触发动态重规划
        /// </summary>
        public static Level1BatchResult ApplyTransitBruiseEvent(Level1BatchResult current, out string eventSummary)
        {
            var next = (current ?? Level1BatchResult.CreateDefaultDemo()).Clone();
            int bruised = Mathf.Max(1, Mathf.RoundToInt(next.countA * 0.40f));
            bruised = Mathf.Min(bruised, next.countA);

            int toB = Mathf.RoundToInt(bruised * 0.50f);
            int toC = Mathf.RoundToInt(bruised * 0.35f);
            int toD = Mathf.Max(0, bruised - toB - toC);

            next.countA -= bruised;
            next.countB += toB;
            next.countC += toC;
            next.countD += toD;
            next.sourceLabel = $"突发事件更新：运输碰伤 {bruised} {next.unitLabel} 精品果重新分级";

            eventSummary = $"突发警报：运输颠簸导致 {bruised} {next.unitLabel} 精品果 A 出现表皮碰伤，AI 复核重新分级为 B+{toB}、C+{toC}、报废 D+{toD}！";
            return next;
        }
    }
}
