using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

namespace DotsBattle
{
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
            // 同一对单位由一个 Job 同时修正。多轮扫描把推力传过密集队列。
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

                // 按原解算顺序推挤；本体被推入新查询区域时补查后续编号。
                candidates.Sort();
                bool crossed = false;
                foreach (int j in candidates)
                {
                    var b = Bodies[j];
                    int2 oldCell = BattleGrid.Cell(b.Position);
                    if (!Resolve(ref a, ref b)) continue;
                    Bodies[j] = b;
                    Grid.Relocate(j, oldCell, BattleGrid.Cell(b.Position));
                    corrected = true;
                    if (math.all(BattleGrid.Cell(a.Position - reach) == lo) &&
                        math.all(BattleGrid.Cell(a.Position + reach) == hi)) continue;
                    last = j;
                    crossed = true;
                    break;
                }
                if (!crossed) break;
            }
            Grid.Relocate(i, originalCell, BattleGrid.Cell(a.Position));
            return corrected;
        }

        static bool Resolve(ref TargetPose a, ref TargetPose b)
        {
            float2 delta = b.Position - a.Position;
            if (math.any(math.abs(delta) > a.BoundsHalfSize + b.BoundsHalfSize)) return false;

            float2 rightA = new float2(a.Forward.y, -a.Forward.x);
            float2 rightB = new float2(b.Forward.y, -b.Forward.x);
            // 两个正交基之间的投影余弦，四条候选轴共用。
            float c = math.abs(math.dot(a.Forward, b.Forward));
            float s = math.abs(math.dot(rightA, b.Forward));
            float2 halfA = a.Body.HalfSize;
            float2 halfB = b.Body.HalfSize;
            float4 centers = new float4(math.dot(delta, rightA), math.dot(delta, a.Forward),
                                        math.dot(delta, rightB), math.dot(delta, b.Forward));
            float4 depths = new float4(halfA + c * halfB + s * halfB.yx,
                                       halfB + c * halfA + s * halfA.yx) - math.abs(centers);
            float depth = math.cmin(depths);
            if (depth < 0) return false;

            float2 normal;
            if (depth == depths.x) normal = centers.x < 0 ? -rightA : rightA;
            else if (depth == depths.y) normal = centers.y < 0 ? -a.Forward : a.Forward;
            else if (depth == depths.z) normal = centers.z < 0 ? -rightB : rightB;
            else normal = centers.w < 0 ? -b.Forward : b.Forward;

            // 等质量、无弹性接触。保留切向速度，两侧均摊法向冲量与穿透修正。
            float closingSpeed = math.dot(a.Motion.LinearVelocity - b.Motion.LinearVelocity, normal);
            if (depth <= 0.0001f && closingSpeed <= 0.0001f) return false;
            float2 impulse = normal * (0.5f * math.max(0, closingSpeed));
            a.Motion.LinearVelocity -= impulse;
            b.Motion.LinearVelocity += impulse;
            float2 correction = normal * (0.5f * depth);
            a.Position -= correction;
            b.Position += correction;
            return true;
        }
    }
}
