using System;
using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    public partial class BattleMap
    {
        public readonly List<MapCellForPathFinding> EntranceList;
        public readonly List<BattleGridRegion> Regions;

        public bool IsOutOfBounds(int x, int y)
        {
            foreach (var region in Regions)
            {
                if (region.Lb.X <= x && x <= region.Rt.X && region.Lb.Y <= y && y <= region.Rt.Y)
                {
                    return false;
                }
            }

            return true;
        }

        public void IncCellOccupiedTimes(MapCellForPathFinding cell)
        {
            cell.blockNum++;
        }

        public void DecCellOccupiedTimes(MapCellForPathFinding cell)
        {
            cell.blockNum--;
        }

        /// <summary>
        /// 增加战斗单位中心及外围占格的占用次数
        /// </summary>
        public void IncUnitOccupiedTimes(BattleUnit unit, MapCellForPathFinding center)
        {
            // 法阵允许其他单位站立和穿行，跳过中心及外围占格。
            if (unit.Uuid.Type == BattleUnitType.DefenseTarget) return;

            IncCellOccupiedTimes(center);
            foreach (var offset in unit.OccupiedCellOffsetList)
            {
                if (offset.X == 0 && offset.Y == 0)
                {
                    continue;
                }

                int x = center.X + offset.X;
                int y = center.Y + offset.Y;
                if (!IsOutOfBounds(x, y))
                {
                    IncCellOccupiedTimes(LogicMap.Cells[x, y]);
                }
            }
        }

        /// <summary>
        /// 减少战斗单位中心及外围占格的占用次数
        /// </summary>
        public void DecUnitOccupiedTimes(BattleUnit unit, MapCellForPathFinding center)
        {
            // 与增加占格保持对称，避免法阵离场扣减其他单位的占用。
            if (unit.Uuid.Type == BattleUnitType.DefenseTarget) return;

            DecCellOccupiedTimes(center);
            foreach (var offset in unit.OccupiedCellOffsetList)
            {
                if (offset.X == 0 && offset.Y == 0)
                {
                    continue;
                }

                int x = center.X + offset.X;
                int y = center.Y + offset.Y;
                if (!IsOutOfBounds(x, y))
                {
                    DecCellOccupiedTimes(LogicMap.Cells[x, y]);
                }
            }
        }

        public static int GetDistance(MapCellForPathFinding from, MapCellForPathFinding to)
        {
            var dx = from.X - to.X;
            var dy = from.Y - to.Y;
            return Math.Max(Math.Abs(dx), Math.Abs(dy));
        }

        /// <summary>判断逻辑格是否在来袭守护或索敌半圆内，包含圆心行及 Y 较小的一侧。</summary>
        public static bool IsInsideCircle(int x, int y, int centerX, int centerY, int radius)
        {
            if (y > centerY)
            {
                return false;
            }
            long dx = (long)x - centerX;
            long dy = (long)y - centerY;
            return dx * dx + dy * dy <= (long)radius * radius;
        }

        /// <summary>判断逻辑格是否位于英雄守护区域内。</summary>
        public bool IsInsideDefenseArea(MapCellForPathFinding pos)
        {
            return IsInsideCircle(pos.X, pos.Y, DefenseTargetPos.X, DefenseTargetPos.Y, DefenseRadius);
        }

        /// <summary>仅限制正在战斗的单位，撤离恢复和其他单位仍使用原有地图通行规则。</summary>
        public bool HasHeroDefenseLimit(BattleUnit unit)
        {
            return IsInMonsterStrike && unit != null && unit.Uuid.Type == BattleUnitType.Hero &&
                   unit.State == BattleUnitState.None;
        }

        /// <summary>检查英雄的移动边界；圈外返场允许绕障碍，进入圆内后不能再向外走。</summary>
        public bool CanMoveWithinDefenseArea(BattleUnit unit, MapCellForPathFinding current, MapCellForPathFinding next)
        {
            // 非战斗状态 || 下一步在守护区域内 || 当前不在守护区域内 的情况都允许移动
            return !HasHeroDefenseLimit(unit) || IsInsideDefenseArea(next) || !IsInsideDefenseArea(current);
        }

        /// <summary>
        /// 遍历指定偏移范围内的所有位置
        /// </summary>
        /// <param name="startX"></param>
        /// <param name="startY"></param>
        /// <param name="offset"></param>
        /// <param name="handler"></param>
        public static void TraversePositionsWithSpecificOffsetFromStartPos(int startX, int startY, int offset, Action<int, int> handler)
        {
            for (int x = -offset; x <= offset; x++)
            {
                handler(startX + x, startY + offset);
                handler(startX + x, startY - offset);
            }

            for (int y = -offset + 1; y < offset; y++)
            {
                handler(startX + offset, startY + y);
                handler(startX - offset, startY + y);
            }
        }

        /// <summary>获取攻击候选格，守护英雄和来袭怪物只保留守护圆内的格子。</summary>
        public List<MapCellForPathFinding> GetPendingTargetPosList(MapCellForPathFinding targetPos, int attackDistance, BattleUnit unit = null)
        {
            var ret = new List<MapCellForPathFinding>();
            var limitDefenseArea = HasHeroDefenseLimit(unit) ||
                (IsInMonsterStrike && unit != null &&
                 (unit.Uuid.Type == BattleUnitType.Monster || unit.Uuid.Type == BattleUnitType.Boss));
            if (attackDistance > 0)
            {
                for (var offset = attackDistance; offset > 0; offset--)
                {
                    TraversePositionsWithSpecificOffsetFromStartPos(targetPos.X, targetPos.Y, offset, (x, y) =>
                    {
                        if (IsOutOfBounds(x, y))
                        {
                            return;
                        }

                        var pos = LogicMap.Cells[x, y];
                        if (limitDefenseArea && !IsInsideDefenseArea(pos)) return;
                        if (GetDistance(pos, targetPos) > attackDistance)
                        {
                            return;
                        }

                        if (IsWalkable(pos))
                        {
                            ret.Add(pos);
                        }
                    });
                    // 守护区域边缘的外圈可能不可达，继续收集内圈，供寻路选择可达落脚点。
                    if (ret.Count > 0 && !limitDefenseArea)
                    {
                        return ret;
                    }
                }
            }
            else
            {
                if (IsWalkable(targetPos) && (!limitDefenseArea || IsInsideDefenseArea(targetPos)))
                {
                    ret.Add(targetPos);
                }
            }

            return ret;
        }

        public bool IsWalkable(MapCellForPathFinding cell)
        {
            return !IsOutOfBounds(cell.X, cell.Y) && cell.canPass;
        }

        public bool IsPassable(MapCellForPathFinding cur, MapCellForPathFinding next)
        {
            return !IsOutOfBounds(next.X, next.Y) && next.canPass;
        }

        /// <summary>按单位限制整条寻路路径，其他单位与普通战斗保留原有通行判断。</summary>
        public List<MapCellForPathFinding> FindPath(MapCellForPathFinding start, MapCellForPathFinding goal, List<MapCellForPathFinding> targetPosList, BattleUnit unit = null)
        {
            if (HasHeroDefenseLimit(unit))
            {
                return LogicMap.aStar.FindPath(start, goal,
                    (current, next) => IsPassable(current, next) && CanMoveWithinDefenseArea(unit, current, next),
                    pos => IsInsideDefenseArea(pos) && targetPosList.Contains(pos));
            }

            return LogicMap.aStar.FindPath(start, goal, IsPassable, targetPosList.Contains);
        }

        public MapCellForPathFinding GetRandomPositionInRange(MapCellForPathFinding center, int range)
        {
            var candidates = new List<MapCellForPathFinding>();
            TraversePositionsWithSpecificOffsetFromStartPos(center.X, center.Y, range, (x, y) =>
            {
                if (IsOutOfBounds(x, y))
                {
                    return;
                }

                var pos = LogicMap.Cells[x, y];
                if (GetDistance(pos, center) > range)
                {
                    return;
                }

                if (IsWalkable(pos))
                {
                    candidates.Add(pos);
                }
            });

            if (candidates.Count == 0)
            {
                return null;
            }

            return candidates[RandUtil.RandomInt(0, candidates.Count)];
        }

        public static bool IsDiagonalDirection((int X, int Y) direction)
        {
            return Math.Abs(direction.X) == 1 && Math.Abs(direction.Y) == 1;
        }
    }
}
