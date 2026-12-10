using System;
using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    public class MapCellForPathFinding
    {
        public bool canPass
        {
            get { return blockNum <= 0; }
        }

        public int X;
        public int Y;
        public int blockNum; // 阻塞同行的障碍物数量（会有各种叠加，比如一个cell ，同时被 建筑、废墟之类的东西给阻塞了）
    }

    // 寻路数据
    public class LogicMap
    {
        public MapCellForPathFinding[,] Cells;
        public int xCount;
        public int yCount;
        public AStar<MapCellForPathFinding> aStar;

        public LogicMap(int xCount, int yCount)
        {
            this.xCount = xCount;
            this.yCount = yCount;
            Cells = new MapCellForPathFinding[xCount, yCount];
            InitAStar();
        }

        private void InitAStar()
        {
            aStar = new AStar<MapCellForPathFinding>(
                // 获取邻居节点 (上下左右斜边)
                getNeighbors: p =>
                {
                    var ret = ListPool<MapCellForPathFinding>.Get();
                    if (p.X + 1 < this.xCount) ret.Add(Cells[p.X + 1, p.Y]);
                    if (p.X - 1 >= 0) ret.Add(Cells[p.X - 1, p.Y]);
                    if (p.Y + 1 < this.yCount) ret.Add(Cells[p.X, p.Y + 1]);
                    if (p.Y - 1 >= 0) ret.Add(Cells[p.X, p.Y - 1]);
                    if (p.X + 1 < this.xCount && p.Y + 1 < this.yCount) ret.Add(Cells[p.X + 1, p.Y + 1]);
                    if (p.X - 1 >= 0 && p.Y + 1 < this.yCount) ret.Add(Cells[p.X - 1, p.Y + 1]);
                    if (p.X + 1 < this.xCount && p.Y - 1 >= 0) ret.Add(Cells[p.X + 1, p.Y - 1]);
                    if (p.X - 1 >= 0 && p.Y - 1 >= 0) ret.Add(Cells[p.X - 1, p.Y - 1]);
                    return ret;
                },
                // 计算移动代价 (G: 直走为 1)
                getCost: (curr, next) =>
                {
                    if (curr.X == next.X || curr.Y == next.Y) return 1f;
                    return 1.414f; // 根号2
                },
                // 启发式函数 (H: 曼哈顿距离)
                getHeuristic: (goal, next) => Math.Abs(goal.X - next.X) + Math.Abs(goal.Y - next.Y),
                // 连通性/可行性判断
                isWalkable: (curr, next) =>
                {
                    if (next.X < 0 || next.X >= this.xCount || next.Y < 0 || next.Y >= this.yCount) return false;
                    return Cells[next.X, next.Y].canPass;
                }
            );
        }

        // 选择一个空的位置
        public MapCellForPathFinding SelectEmptyCell()
        {
            int minRangeX = xCount / 4;
            int maxRangeX = xCount * 3 / 4;
            int minRangeY = yCount / 4;
            int maxRangeY = yCount * 3 / 4;
            return SelectEmptyCellInRange(new BattleGridPoint { X = minRangeX, Y = minRangeY }, new BattleGridPoint { X = maxRangeX, Y = maxRangeY });
        }

        // 找指定范围内的一个空位置[0, n)
        public MapCellForPathFinding SelectEmptyCellInRange(BattleGridPoint minXY, BattleGridPoint maxXY)
        {
            int minRangeX = minXY.X;
            int maxRangeX = maxXY.X;
            int minRangeY = minXY.Y;
            int maxRangeY = maxXY.Y;
            for (int i = 0; i < 10000; i++)
            {
                int x = RandomAdapter.Default.RandomInt(minRangeX, maxRangeX);
                int y = RandomAdapter.Default.RandomInt(minRangeY, maxRangeY);
                if (Cells[x, y].canPass)
                {
                    LogAdapter.Trace($"SelectEmptyCell found empty cell at ({x}, {y})");
                    return Cells[x, y];
                }
            }

            LogAdapter.Error("SelectEmptyCell failed");
            return Cells[xCount / 2, yCount / 2];
        }


        // 获取两个点的路径
        // [0, n)
        // return null 表示不可达到
        public List<MapCellForPathFinding> GetPath(int startX, int startY, int endX, int endY)
        {
            if (startX >= xCount || startY >= yCount || endX >= xCount || endY >= yCount)
            {
                return null;
            }

            if (!Cells[endX, endY].canPass)
            {
                return null;
            }

            return aStar.FindPath(Cells[startX, startY], Cells[endX, endY], (curr, next) =>
            {
                if (next.X < 0 || next.X >= this.xCount || next.Y < 0 || next.Y >= this.yCount) return false;
                return Cells[next.X, next.Y].canPass;
            }, cell => cell.Equals(Cells[endX, endY]));
        }
    }
}