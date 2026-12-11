using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace ElementGrid
{
    [BurstCompile]
    internal struct SpreadJob : IJob
    {
        [ReadOnly] public NativeArray<Tile> source;
        public NativeArray<Tile> result;
        public int width;
        public bool fireStep, react;

        public void Execute()
        {
            // 独立累加所有来源的份额，同一步刚收到的电和火不会继续传递。
            for (int i = 0; i < source.Length; i++)
            {
                var tile = source[i];
                tile.fire = tile.charge = 0;
                result[i] = tile;
            }
            for (int i = 0; i < source.Length; i++)
            {
                int4 neighbors = GetNeighbors(i);
                ConductElectricity(i, neighbors);
                SpreadFire(i, neighbors);
            }
            if (!react) return;
            for (int i = 0; i < result.Length; i++)
            {
                var tile = result[i];
                tile.React();
                result[i] = tile;
            }
        }

        int4 GetNeighbors(int i)
        {
            return new int4(i % width > 0 ? i - 1 : -1,
                i % width + 1 < width ? i + 1 : -1, i - width,
                i + width < source.Length ? i + width : -1);
        }

        // 导电：源格和有水的四邻各得一份电。
        void ConductElectricity(int i, int4 neighbors)
        {
            var targets = new FixedList32Bytes<int> { i };
            for (int d = 0; d < 4; d++)
            {
                int n = neighbors[d];
                if (n >= 0 && source[n].water > 0) targets.Add(n);
            }

            float share = source[i].charge / targets.Length;
            for (int t = 0; t < targets.Length; t++)
            {
                int n = targets[t];
                var tile = result[n];
                tile.charge += share;
                result[n] = tile;
            }
        }

        // 扩散：源格和有木的四邻均分火。未到扩散步且没有风助时，源格保留全部火。
        void SpreadFire(int i, int4 neighbors)
        {
            var targets = new FixedList32Bytes<int> { i };
            for (int d = 0; d < 4; d++)
            {
                int n = neighbors[d];
                if (n >= 0 && source[n].wood > 0) targets.Add(n);
            }
            if (!fireStep && !TryAccelerateFireSpread(i, targets.Length > 1))
                targets.Length = 1;

            float share = source[i].fire / targets.Length;
            for (int t = 0; t < targets.Length; t++)
            {
                int n = targets[t];
                var tile = result[n];
                tile.fire += share;
                result[n] = tile;
            }
        }

        // 移火：间隔步有火、有相邻木格且风足够时，消耗 1 风让本步也能扩散。
        bool TryAccelerateFireSpread(int i, bool hasWoodNeighbor)
        {
            var origin = source[i];
            if (hasWoodNeighbor && origin.fire > 0 && origin.wind >= 1)
            {
                var tile = result[i];
                tile.wind -= 1;
                result[i] = tile;
                return true;
            }
            return false;
        }
    }
}
