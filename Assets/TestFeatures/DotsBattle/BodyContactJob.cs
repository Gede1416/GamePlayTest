using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

namespace DotsBattle
{
    // 移动后、子弹检测前，在 XZ 平面解算所有存活单位之间的 OBB 接触，友军也参与推挤。
    [BurstCompile]
    struct BodyContactJob : IJob
    {
        public NativeArray<TargetPose> Bodies;
        public BattleGrid Grid;
        public bool UseGrid;
        public ComponentLookup<Position> Positions;
        public ComponentLookup<BodyMotion> Motions;

        public void Execute()
        {
            using var candidates = new NativeList<int>(Allocator.Temp);
            if (UseGrid) Grid.Rebuild(Bodies);
            // 每轮按快照下标从小到大处理，每对单位只处理一次。后一对会读到前一对修正后的位置和速度。
            // 一次推挤可能让相邻单位重新重叠，因此最多扫描 6 轮；整轮都无需修正时提前结束。
            for (int pass = 0; pass < 6; pass++)
            {
                bool corrected = false;
                for (int i = 0; i < Bodies.Length; i++)
                {
                    var a = Bodies[i];
                    if (!a.Alive) continue;
                    if (UseGrid)
                    {
                        corrected |= ResolveNearby(i, ref a, candidates);
                    }
                    else
                    {
                        for (int j = i + 1; j < Bodies.Length; j++)
                        {
                            var b = Bodies[j];
                            if (!b.Alive || !Resolve(ref a, ref b)) continue;
                            Bodies[j] = b;
                            corrected = true;
                        }
                    }
                    Bodies[i] = a;
                }
                if (!corrected) break;
            }
            // 后续子弹检测直接读修正后的 Bodies。把同一结果写回 ECS，供渲染和下一物理步使用。
            foreach (var body in Bodies)
            {
                if (!body.Alive) continue;
                Positions[body.Entity] = new Position { Value = body.Position };
                Motions[body.Entity] = body.Motion;
            }
        }

        bool ResolveNearby(int i, ref TargetPose a, NativeList<int> candidates)
        {
            bool corrected = false;
            // 网格按中心点登记单位。查询范围要加上场上最大的包围盒半尺寸，才能覆盖中心在邻格的大单位。
            float2 reach = a.BoundsHalfSize + Grid.MaxHalfSize;
            int2 originalCell = BattleGrid.Cell(a.Position);
            int last = i;
            while (true)
            {
                int2 lo = BattleGrid.Cell(a.Position - reach), hi = BattleGrid.Cell(a.Position + reach);
                candidates.Clear();
                for (int x = lo.x; x <= hi.x; x++)
                for (int y = lo.y; y <= hi.y; y++)
                    foreach (int j in Grid.Cells.GetValuesForKey(new int2(x, y)))
                        if (j > last) candidates.Add(j);

                // 哈希网格的遍历顺序不固定。按下标排序，保证接触对的处理顺序与全量扫描一致。
                candidates.Sort();
                bool crossed = false;
                foreach (int j in candidates)
                {
                    var b = Bodies[j];
                    int2 oldCell = BattleGrid.Cell(b.Position);
                    if (!Resolve(ref a, ref b)) continue;
                    Bodies[j] = b;
                    // b 的新位置要立即入格，后续查询才能找到它。
                    Grid.Relocate(j, oldCell, BattleGrid.Cell(b.Position));
                    corrected = true;
                    if (math.all(BattleGrid.Cell(a.Position - reach) == lo) &&
                        math.all(BattleGrid.Cell(a.Position + reach) == hi)) continue;
                    // 即使 a 的中心仍在原格，查询边界也可能跨格。从 j 之后重新收集，避免漏查或重复推挤。
                    last = j;
                    crossed = true;
                    break;
                }
                if (!crossed) break;
            }
            // 本轮查询只取下标大于 i 的单位，a 自己的网格登记可以在这里一次更新。
            Grid.Relocate(i, originalCell, BattleGrid.Cell(a.Position));
            return corrected;
        }

        static bool Resolve(ref TargetPose a, ref TargetPose b)
        {
            float2 delta = b.Position - a.Position;
            // 先用世界坐标轴上的包围盒排除明显分离的单位，再对旋转矩形做分离轴检测（SAT）。
            if (math.any(math.abs(delta) > a.BoundsHalfSize + b.BoundsHalfSize)) return false;

            float2 rightA = new float2(a.Forward.y, -a.Forward.x);
            float2 rightB = new float2(b.Forward.y, -b.Forward.x);
            // c、s 是两个朝向夹角的余弦和正弦的绝对值，用来把一个矩形的半尺寸投影到另一个矩形的轴上。
            float c = math.abs(math.dot(a.Forward, b.Forward));
            float s = math.abs(math.dot(rightA, b.Forward));
            float2 halfA = a.Body.HalfSize;
            float2 halfB = b.Body.HalfSize;
            float4 centers = new float4(math.dot(delta, rightA), math.dot(delta, a.Forward),
                                        math.dot(delta, rightB), math.dot(delta, b.Forward));
            // 四个分量依次对应 a 的右轴、前轴和 b 的右轴、前轴。
            // 每条轴的重叠深度 = 两个投影半径之和 − 投影中心距。任一轴为负就说明两矩形分离。
            float4 depths = new float4(halfA + c * halfB + s * halfB.yx,
                                       halfB + c * halfA + s * halfA.yx) - math.abs(centers);
            float depth = math.cmin(depths);
            if (depth < 0) return false;

            // 沿重叠最浅的轴分开所需位移最小。用中心差的投影确定正负，使两侧沿相反方向退开。
            float2 normal;
            if (depth == depths.x) normal = centers.x < 0 ? -rightA : rightA;
            else if (depth == depths.y) normal = centers.y < 0 ? -a.Forward : a.Forward;
            else if (depth == depths.z) normal = centers.z < 0 ? -rightB : rightB;
            else normal = centers.w < 0 ? -b.Forward : b.Forward;

            // closingSpeed 为正表示两者正沿法向靠近。等质量、无反弹，双方各抵消一半接近速度，保留切向滑动。
            float closingSpeed = math.dot(a.Motion.LinearVelocity - b.Motion.LinearVelocity, normal);
            // 穿透和接近速度都小于容差时视为稳定接触，避免微小误差反复触发下一轮。
            if (depth <= 0.0001f && closingSpeed <= 0.0001f) return false;
            float2 impulse = normal * (0.5f * math.max(0, closingSpeed));
            a.Motion.LinearVelocity -= impulse;
            b.Motion.LinearVelocity += impulse;
            // 即使速度已经指向分离方向，现有的位置重叠仍由双方各退一半来消除。
            float2 correction = normal * (0.5f * depth);
            a.Position -= correction;
            b.Position += correction;
            return true;
        }
    }
}
