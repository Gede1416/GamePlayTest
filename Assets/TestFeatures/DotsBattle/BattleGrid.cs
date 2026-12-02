using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace DotsBattle
{
    struct TeamRegion
    {
        public int2 Min, Max;
        public float2 MaxHalfSize;
        public bool Occupied;
    }

    struct BattleGrid : System.IDisposable
    {
        const float CellSize = 2f;
        public NativeParallelMultiHashMap<int2, int> Cells;
        NativeArray<TeamRegion> teams;

        public BattleGrid(Allocator allocator)
        {
            Cells = new NativeParallelMultiHashMap<int2, int>(1, allocator);
            teams = new NativeArray<TeamRegion>(2, allocator);
        }

        public static int2 Cell(float2 position) => (int2)math.floor(position / CellSize);
        public float2 MaxHalfSize => math.max(teams[0].MaxHalfSize, teams[1].MaxHalfSize);

        public void Rebuild(NativeArray<TargetPose> targets)
        {
            Cells.Clear();
            teams[0] = teams[1] = default;
            for (int i = 0; i < targets.Length; i++)
            {
                var body = targets[i];
                if (!body.Alive) continue;
                int2 cell = Cell(body.Position);
                Cells.Add(cell, i);
                var region = teams[body.Squad];
                region.Min = region.Occupied ? math.min(region.Min, cell) : cell;
                region.Max = region.Occupied ? math.max(region.Max, cell) : cell;
                region.MaxHalfSize = math.max(region.MaxHalfSize, body.BoundsHalfSize);
                region.Occupied = true;
                teams[body.Squad] = region;
            }
        }

        public int FindNearest(NativeArray<TargetPose> targets, float2 position, int squad, bool useGrid,
            out float best)
        {
            best = float.PositiveInfinity;
            int nearest = -1;
            if (!useGrid)
            {
                for (int i = 0; i < targets.Length; i++)
                    Consider(targets, i, position, squad, ref nearest, ref best);
                return nearest;
            }

            var enemy = teams[1 - squad];
            if (!enemy.Occupied) return -1;
            int2 center = Cell(position);
            int firstRing = math.cmax(math.abs(math.clamp(center, enemy.Min, enemy.Max) - center));
            int lastRing = math.cmax(math.max(math.abs(center - enemy.Min), math.abs(center - enemy.Max)));
            for (int ring = firstRing; ring <= lastRing; ring++)
            {
                int2 lo = center - ring, hi = center + ring;
                for (int x = math.max(lo.x, enemy.Min.x); x <= math.min(hi.x, enemy.Max.x); x++)
                {
                    if (x == lo.x || x == hi.x)
                    {
                        for (int y = math.max(lo.y, enemy.Min.y); y <= math.min(hi.y, enemy.Max.y); y++)
                            SearchCell(new int2(x, y), targets, position, squad, ref nearest, ref best);
                    }
                    else
                    {
                        if (lo.y >= enemy.Min.y && lo.y <= enemy.Max.y)
                            SearchCell(new int2(x, lo.y), targets, position, squad, ref nearest, ref best);
                        if (hi.y >= enemy.Min.y && hi.y <= enemy.Max.y)
                            SearchCell(new int2(x, hi.y), targets, position, squad, ref nearest, ref best);
                    }
                }
                // 到已查区域最近边界的距离，是所有未查单位距离的下界。
                float outside = math.cmin(math.min(position - (float2)lo * CellSize,
                    (float2)(hi + 1) * CellSize - position));
                if (best < outside * outside) break;
            }
            return nearest;
        }

        public void Relocate(int index, int2 before, int2 after)
        {
            if (math.all(before == after)) return;
            Cells.Remove(before, index);
            Cells.Add(after, index);
        }

        public void Dispose()
        {
            Cells.Dispose();
            teams.Dispose();
        }

        void SearchCell(int2 cell, NativeArray<TargetPose> targets, float2 position, int squad,
            ref int nearest, ref float best)
        {
            foreach (int i in Cells.GetValuesForKey(cell))
                Consider(targets, i, position, squad, ref nearest, ref best);
        }

        static void Consider(NativeArray<TargetPose> targets, int i, float2 position, int squad,
            ref int nearest, ref float best)
        {
            var target = targets[i];
            if (!target.Alive || target.Squad == squad) return;
            float d = math.distancesq(target.Position, position);
            if (d > best || (d == best && i >= nearest)) return;
            nearest = i;
            best = d;
        }
    }

    [BurstCompile]
    struct BuildBattleGridJob : IJob
    {
        public BattleGrid Grid;
        [ReadOnly] public NativeArray<TargetPose> Targets;
        public void Execute() => Grid.Rebuild(Targets);
    }
}
