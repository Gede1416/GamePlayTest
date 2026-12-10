using System;
using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    public class AStar<T> where T : notnull
    {
        private readonly Func<T, IEnumerable<T>> _getNeighbors;
        private readonly Func<T, T, float> _getCost;
        private readonly Func<T, T, float> _getHeuristic;
        private readonly Func<T, T, bool> _isWalkable;

        /// <summary>
        /// 初始化 A* 寻路器
        /// </summary>
        /// <param name="getNeighbors">获取相邻节点的委托</param>
        /// <param name="getCost">获取两点间移动代价的委托 (G)</param>
        /// <param name="getHeuristic">启发式估算函数 (H)</param>
        /// <param name="isWalkable">判断两点间是否真正连通/可走的委托</param>
        public AStar(
            Func<T, IEnumerable<T>> getNeighbors,
            Func<T, T, float> getCost, // 当前点 ， 下一个点，返回距离
            Func<T, T, float> getHeuristic, // goal 目标点 ， 下一个节点 返回距离
            Func<T, T, bool> isWalkable)
        {
            _getNeighbors = getNeighbors;
            _getCost = getCost;
            _getHeuristic = getHeuristic;
            _isWalkable = isWalkable;
        }

        public List<T> FindPath(T start, T goal, Func<T, T, bool> isWalkable, Func<T, bool> foundCondition, int stepLimit = 1024)
        {
            // 改成用短一点的长度
            if (stepLimit == 1024)
            {
                stepLimit = (int)(_getHeuristic(start, goal) * 3);
                if (stepLimit < 10)
                {
                    stepLimit = 30;
                }
            }
            var frontier = new ZbBattleTest.Core.PriorityQueue<T, float>();
            frontier.Enqueue(start, 0);

            var cameFrom = DictionaryPool<T, T>.Get();
            var costSoFar = DictionaryPool<T, float>.Get();

            try
            {
                cameFrom[start] = default!;
                costSoFar[start] = 0;

                while (frontier.Count > 0)
                {
                    T current = frontier.Dequeue();

                    // 1. 终点判定
                    if (foundCondition(current))
                        return ReconstructPath(cameFrom, start, current);

                    // 2. 步数/代价限制判定 (如果超过步数限制则不再从该节点向外扩展)
                    if (costSoFar[current] >= stepLimit)
                        continue;

                    var neighbors = _getNeighbors(current);
                    foreach (T next in neighbors)
                    {
                        // 3. 连通性校验 (自定义逻辑，如障碍物、动态开关)
                        if (!isWalkable(current, next))
                            continue;

                        float newCost = costSoFar[current] + _getCost(current, next);

                        if (!costSoFar.ContainsKey(next) || newCost < costSoFar[next])
                        {
                            costSoFar[next] = newCost;
                            float priority = newCost + _getHeuristic(goal, next);
                            frontier.Enqueue(next, priority);
                            cameFrom[next] = current;
                        }
                    }

                    // 如果 neighbors 是 List，归还到池中
                    if (neighbors is List<T> list)
                    {
                        ListPool<T>.Release(list);
                    }
                }

                return null; // 找不到路径
            }
            finally
            {
                DictionaryPool<T, T>.Release(cameFrom);
                DictionaryPool<T, float>.Release(costSoFar);
            }
        }

        private List<T> ReconstructPath(Dictionary<T, T> cameFrom, T start, T goal)
        {
            var path = ListPool<T>.Get();
            T current = goal;

            while (!current.Equals(start))
            {
                path.Add(current);
                current = cameFrom[current];
            }

            path.Add(start);
            path.Reverse();
            return path;
        }
    }
}