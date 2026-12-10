using System;

namespace FlowFieldTest
{
    internal sealed class GridAStar
    {
        private readonly FlowGrid grid;
        private readonly int[] cost = new int[FlowGrid.Cells];
        private readonly int[] parent = new int[FlowGrid.Cells];
        private readonly int[] heap = new int[FlowGrid.Cells];
        private readonly int[] slot = new int[FlowGrid.Cells];
        private readonly int[] visited = new int[FlowGrid.Cells];
        private int search, count, goal;

        internal GridAStar(FlowGrid grid) => this.grid = grid;

        internal int[] Find(int start, int target)
        {
            // 复用搜索空间，每个代理独立搜索并保留自己的路线。
            search++;
            goal = target;
            count = 0;
            Offer(start, start, 0);
            while (count > 0)
            {
                int cell = Pop();
                if (cell == goal)
                {
                    int[] path = new int[cost[cell]];
                    for (int i = path.Length - 1; i >= 0; i--)
                    {
                        path[i] = cell;
                        cell = parent[cell];
                    }
                    return path;
                }
                for (int d = 0; d < 4; d++)
                {
                    int next = FlowGrid.Neighbor(cell, d);
                    if (next < 0 || grid.Walls[next] != 0) continue;
                    int g = cost[cell] + 1;
                    if (visited[next] != search || g < cost[next]) Offer(next, cell, g);
                }
            }
            return Array.Empty<int>();
        }

        private bool Before(int a, int b)
        {
            int f = cost[a] + FlowGrid.Distance(a, goal);
            int other = cost[b] + FlowGrid.Distance(b, goal);
            return f < other || (f == other && cost[a] > cost[b]);
        }

        private void Offer(int cell, int from, int g)
        {
            int i = visited[cell] == search ? slot[cell] : count++;
            visited[cell] = search;
            parent[cell] = from;
            cost[cell] = g;
            while (i > 0 && Before(cell, heap[(i - 1) / 2]))
            {
                int p = (i - 1) / 2;
                heap[i] = heap[p];
                slot[heap[i]] = i;
                i = p;
            }
            heap[i] = cell;
            slot[cell] = i;
        }

        private int Pop()
        {
            int first = heap[0];
            int last = heap[--count];
            int i = 0;
            while (i * 2 + 1 < count)
            {
                int child = i * 2 + 1;
                if (child + 1 < count && Before(heap[child + 1], heap[child])) child++;
                if (!Before(heap[child], last)) break;
                heap[i] = heap[child];
                slot[heap[i]] = i;
                i = child;
            }
            heap[i] = last;
            slot[last] = i;
            return first;
        }
    }
}
