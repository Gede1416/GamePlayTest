using System;

namespace FlowFieldTest
{
    internal sealed class FlowGrid
    {
        internal const int Size = 32;
        internal const int Cells = Size * Size;
        internal const int Far = Cells + 1;
        internal const int Gate = 16 + 16 * Size;
        internal readonly int[] Walls = new int[Cells];
        private readonly int[] queue = new int[Cells];

        internal FlowGrid()
        {
            for (int y = 4; y < 28; y++)
            {
                if (y < 18) Walls[y * Size + 8] = 1;
                Walls[y * Size + 16] = 1;
                if (y > 12) Walls[y * Size + 24] = 1;
            }
            SetGate(false);
        }

        internal void SetGate(bool closed) => Walls[Gate] = closed ? 1 : 0;

        internal static int Distance(int a, int b) =>
            Math.Abs(a % Size - b % Size) + Math.Abs(a / Size - b / Size);

        internal static int Neighbor(int cell, int dir)
        {
            switch (dir)
            {
                case 0: return cell % Size < Size - 1 ? cell + 1 : -1;
                case 1: return cell < Cells - Size ? cell + Size : -1;
                case 2: return cell % Size > 0 ? cell - 1 : -1;
                default: return cell >= Size ? cell - Size : -1;
            }
        }

        // 四邻域等权，从终点反向 BFS，一次写满该组的距离场。
        internal void BuildField(int goal, int[] fields, int offset)
        {
            for (int i = 0; i < Cells; i++) fields[offset + i] = Far;
            fields[offset + goal] = 0;
            queue[0] = goal;
            int tail = 1;
            for (int head = 0; head < tail; head++)
            {
                int cell = queue[head];
                for (int d = 0; d < 4; d++)
                {
                    int next = Neighbor(cell, d);
                    if (next < 0 || Walls[next] != 0 || fields[offset + next] != Far) continue;
                    fields[offset + next] = fields[offset + cell] + 1;
                    queue[tail++] = next;
                }
            }
        }

        internal int Descend(int cell, int[] fields, int offset)
        {
            int best = cell;
            for (int d = 0; d < 4; d++)
            {
                int next = Neighbor(cell, d);
                if (next >= 0 && Walls[next] == 0 && fields[offset + next] < fields[offset + best])
                    best = next;
            }
            return best;
        }
    }
}
