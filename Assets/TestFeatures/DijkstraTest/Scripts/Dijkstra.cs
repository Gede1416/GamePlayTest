using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace DijkstraTest
{
    internal sealed class Point : IEquatable<Point>
    {
        internal readonly int x, y;
        internal readonly long val;

        internal Point(int x, int y, long val = 0)
        {
            this.x = x;
            this.y = y;
            this.val = val;
        }

        // 同一个格子可以有不同的候选代价，位置相等只比较坐标。
        public bool Equals(Point other) => !ReferenceEquals(other, null) && x == other.x && y == other.y;
        public override bool Equals(object obj) => Equals(obj as Point);
        public override int GetHashCode() => unchecked(x * 397 ^ y);
        public static bool operator ==(Point a, Point b) => object.Equals(a, b);
        public static bool operator !=(Point a, Point b) => !(a == b);
    }

    internal sealed class Dijkstra
    {
        internal enum Phase { Search, Trace, Found, NoPath }
        internal enum Mark { Unseen, Open, Closed, Route }

        private static readonly Point[] Moves =
            { new Point(1, 0), new Point(0, 1), new Point(-1, 0), new Point(0, -1) };
        private readonly int[,] map;
        private readonly Point start;
        private readonly Point goal;
        private readonly Point[,] path;
        private readonly long[,] cost;
        private readonly Mark[,] marks;
        private readonly List<Point> open = new List<Point>(); // 按累计代价排列的二叉最小堆
        private readonly List<Point> resPoint = new List<Point>();
        private readonly Action<Dijkstra> draw;
        private readonly Func<Task> waitForNextStep;

        internal Phase Status { get; private set; }
        internal Point Current { get; private set; }
        internal IReadOnlyList<Point> Route => resPoint;

        // map[x,y] 是进入该格的代价，0 表示墙；起点的累计代价为 0。
        internal Dijkstra(int[,] map, Point goal, Point start, Action<Dijkstra> draw, Func<Task> waitForNextStep)
        {
            this.map = map;
            this.goal = goal;
            this.start = new Point(start.x, start.y);
            this.draw = draw;
            this.waitForNextStep = waitForNextStep;
            int width = map.GetLength(0), height = map.GetLength(1);
            path = new Point[width, height];
            cost = new long[width, height];
            marks = new Mark[width, height];
            marks[start.x, start.y] = Mark.Open;
            open.Add(this.start);
        }

        internal Mark MarkAt(int x, int y) => marks[x, y];
        internal long CostAt(int x, int y) => cost[x, y];

        internal async Task<IReadOnlyList<Point>> StartDijkstra()
        {
            while ((Current = PopStartPoint()) != null)
            {
                marks[Current.x, Current.y] = Mark.Closed;
                BuildOpen(Current);
                await Draw();
                if (IsGoal(Current)) return await BuildPath();
            }
            Status = Phase.NoPath;
            await Draw();
            return resPoint;
        }

        private void BuildOpen(Point from)
        {
            foreach (Point move in Moves)
            {
                int x = from.x + move.x, y = from.y + move.y;
                if (x < 0 || y < 0 || x >= map.GetLength(0) || y >= map.GetLength(1)) continue;
                if (map[x, y] <= 0 || marks[x, y] == Mark.Closed) continue;
                long candidate = from.val + map[x, y];
                if (marks[x, y] == Mark.Open && candidate >= cost[x, y]) continue;
                cost[x, y] = candidate;
                path[x, y] = from;
                marks[x, y] = Mark.Open;
                Push(new Point(x, y, candidate));
            }
        }

        private bool IsGoal(Point point) => point == goal;

        private async Task<IReadOnlyList<Point>> BuildPath()
        {
            Status = Phase.Trace;
            Point p = Current;
            while (true)
            {
                Current = p;
                resPoint.Add(p);
                marks[p.x, p.y] = Mark.Route;
                if (p == start)
                {
                    resPoint.Reverse();
                    Status = Phase.Found;
                    await Draw();
                    return resPoint;
                }
                await Draw();
                p = path[p.x, p.y];
            }
        }

        private async Task Draw()
        {
            draw?.Invoke(this);
            if (Status == Phase.Search || Status == Phase.Trace) await waitForNextStep();
        }

        private void Push(Point point)
        {
            int i = open.Count;
            open.Add(point);
            while (i > 0)
            {
                int p = (i - 1) / 2;
                if (open[p].val <= point.val) break;
                open[i] = open[p];
                i = p;
            }
            open[i] = point;
        }

        private Point PopStartPoint()
        {
            while (open.Count > 0)
            {
                Point root = open[0];
                Point last = open[open.Count - 1];
                open.RemoveAt(open.Count - 1);
                if (open.Count > 0)
                {
                    int i = 0;
                    while (2 * i + 1 < open.Count)
                    {
                        int child = 2 * i + 1;
                        if (child + 1 < open.Count && open[child + 1].val < open[child].val) child++;
                        if (last.val <= open[child].val) break;
                        open[i] = open[child];
                        i = child;
                    }
                    open[i] = last;
                }
                // 更短的路线会重新入堆，旧条目在这里跳过。
                if (marks[root.x, root.y] == Mark.Open && root.val == cost[root.x, root.y]) return root;
            }
            return null;
        }
    }
}
