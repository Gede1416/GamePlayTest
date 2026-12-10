using System;
using System.Collections.Generic;
using System.Linq;


namespace ZbBattleTest.Core
{
    public partial class BattleMap
    {
        public uint Id;
        public BattleMapType BattleMapType;

        public long BuffUuid;
        public long BuffCreatorUuid;

        public TaskScheduler TaskScheduler;
        public LogicMap LogicMap;

        public long NextUpdateTime;

        public long EndTime;

        public BattleResult BattleResult = BattleResult.None;

        public long AttackTimes;

        public RandUtil RandUtil =  RandUtilCreator.NewLCGRandomWithSafeNumberDefault(123);

        // 并发约束 (仅服务端): 战斗服多线程并发处理验算请求, 每场战斗在单个线程内同步执行完毕, 故按线程隔离战斗地图表
        // 1. 战斗流程中禁止 await 等异步等待, 否则同一场战斗可能切换线程继续执行, 读到其它线程的战斗地图表与对象池
        // 2. ZbBattleTest.Core 中新增可变的 static 字段 (表/池/缓存/计数器等) 时, 须同样在 #if SERVER 下改为 [ThreadStatic] 按线程隔离,
        //    参考此处与 ListPool / DictionaryPool; 客户端为单线程, #else 分支保持原样即可
#if SERVER
        [ThreadStatic] private static Dictionary<uint, BattleMap> _threadBattleMaps;
        private static Dictionary<uint, BattleMap> BattleMaps => _threadBattleMaps ??= new();
#else
        private static readonly Dictionary<uint, BattleMap> BattleMaps = new();
#endif
        
        public bool IsHeroImmuneDamage;

        public bool IsInMonsterStrike; // 是否启用怪物来袭的移动和索敌规则
        public int MonsterStrikeAttackBonusPercent; // 怪物来袭期间英雄最终攻击加成，百分比
        public int MonsterStrikeMoveSpeedBonusPercent; // 怪物来袭期间英雄最终移速加成，百分比
        public Action<BattleUnit> ApplyMonsterStrikeHeroEvent; // 对本场来袭中受到鬼气影响的英雄应用最终属性减益
        public MapCellForPathFinding DefenseTargetPos; // 守护区域的逻辑格圆心
        public int DefenseRadius; // 英雄活动及怪物开始攻击的半径，单位为逻辑格，包含边界
        public int TargetFindingRadius; // 英雄以守护位置为圆心的索敌半径
        /// <summary>
        /// 怪物来袭用，第一次怪物来袭中引导时会开启，守护目标50%血以下免疫伤害
        /// </summary>
        public bool IsDefenseImmuneDamage;

        /*
        actionTime 作为开始的时间，之后的所有时间都以 actionTime 为基准
        */
        public BattleMap(uint id, BattleMapType battleMapType, long duration,
            IBridgeEvent bridgeEvent, TaskScheduler taskScheduler, LogicMap logicMap,
            List<MapCellForPathFinding> entranceList, List<BattleGridRegion> regions,
            long actionTime)
        {
            Id = id;
            BattleMapType = battleMapType;
            _bridgeEvent = bridgeEvent;
            TaskScheduler = taskScheduler;
            LogicMap = logicMap;
            _battleStartTime = actionTime;

            if (duration > 0)
            {
                EndTime = actionTime + duration;
                TaskScheduler.Schedule(new BattleMapEndTask { MapId = id }, EndTime);
            }

            EntranceList = entranceList;
            Regions = regions;

            BattleMaps.Add(id, this);

            NextUpdateTime = actionTime + 10;

            foreach (var entrance in entranceList)
            {
                entrance.blockNum -= 100;
            }

            TaskScheduler.Schedule(new BattleMapUpdateTask { MapId = id }, actionTime + 10);
        }

        public long NextBuffUuid => ++BuffUuid;

        public long NextBuffCreatorUuid => ++BuffCreatorUuid;

        internal static BattleMap FindBattleMap(uint id) => BattleMaps.TryGetValue(id, out var map) ? map : null;

        public static BattleMap GetBattleMap(uint id)
        {
            var battleMap = FindBattleMap(id);
            if (battleMap == null)
            {
                LogAdapter.Error($"[GetBattleMap] can not found battleMap:{id}");
            }

            return battleMap;
        }

        public void Update(long actionTime)
        {
            var deadList = Units.Where(u => u.State == BattleUnitState.Dead).ToList();
            
            for (var i = deadList.Count - 1; i >= 0; i--)
            {
                var battleUnit = deadList[i];
                if (battleUnit.State == BattleUnitState.Removing) // 已经被删掉
                {
                    continue;
                }
                battleUnit.OnDead(actionTime);
            }
            
            for (var i = Units.Count - 1; i >= 0; i--)
            {
                var battleUnit = Units[i];
                battleUnit.RemoveInvalidBuffs(actionTime);
                battleUnit.RemoveInvalidBuffCreators(actionTime);

                if (IsInMonsterStrike)
                {
                    battleUnit.RefreshMonsterStrikeTarget(actionTime);
                }

                if (!battleUnit.IsMoving && battleUnit.Target == null)
                {
                    if (battleUnit.NextMoveTime > actionTime) continue;
                    battleUnit.NextMove(actionTime);
                }
            }

            NextUpdateTime = actionTime + 10;
            ScheduleNextUpdate();

            if (BattleResult != BattleResult.None)
            {
                TaskScheduler.Cancel(new BattleMapEndTask { MapId = Id }, EndTime);
                Destroy(actionTime);
            }
        }

        public void ScheduleNextUpdate()
        {
            TaskScheduler.Schedule(new BattleMapUpdateTask { MapId = Id }, NextUpdateTime);
        }

        public void CancelNextUpdate()
        {
            TaskScheduler.Cancel(new BattleMapUpdateTask { MapId = Id }, NextUpdateTime);
        }
    }

    public struct BattleMapUpdateTask : IScheduledTask, IEquatable<BattleMapUpdateTask>
    {
        public uint MapId;


        public void Execute(long expireTime)
        {
            var battleMap = BattleMap.GetBattleMap(MapId);
            battleMap?.Update(expireTime);
        }

        public bool Equals(BattleMapUpdateTask other)
        {
            return MapId == other.MapId;
        }

        public override bool Equals(object obj)
        {
            return obj is BattleMapUpdateTask other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (int)MapId;
        }
    }

    public enum BattleMapType
    {
        Jungle, // 野区
        Instance, // 副本
        SpiritRealm, // 灵境
        HerbDungeon, // 药圃
        UnionBoss, // 联盟boss
    }

    public enum BattleResult
    {
        None,
        Win,
        Lose,
        Draw,
    }
}
