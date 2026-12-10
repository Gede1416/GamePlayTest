using System;
using System.Collections.Generic;
using System.Numerics;
using ZbBattleTest.Core;

namespace ZbBattleTest
{
    // 对应客户端副本建场及推进入口。本地构造逻辑地图和战斗单位。
    internal sealed class ZbBattleSession : IDisposable
    {
        internal const int Columns = 10;
        internal const int Rows = 6;
        private const long TimeLimitMs = 30000;

        private static uint nextMapId;

        private readonly IBridgeEvent bridge;
        private TaskScheduler scheduler;
        private BattleMap map;

        internal uint MapId { get; } = ++nextMapId;
        internal BattleUnitData Hero { get; } = CreateUnit(BattleUnitType.Hero, 1, 2, 100, 28);
        internal BattleUnitData Monster { get; } = CreateUnit(BattleUnitType.Monster, 8, 3, 80, 12);
        internal long ElapsedMs { get; private set; }
        internal BattleResult Result { get; private set; }
        internal bool IsRunning => map != null;

        internal ZbBattleSession(IBridgeEvent bridge)
        {
            this.bridge = bridge;
        }

        internal void Start()
        {
            if (IsRunning || Result != BattleResult.None) return;

            var grid = new LogicMap(Columns, Rows);
            for (var x = 0; x < Columns; x++)
            {
                for (var y = 0; y < Rows; y++)
                {
                    grid.Cells[x, y] = new MapCellForPathFinding { X = x, Y = y };
                }
            }

            var regions = new List<BattleGridRegion>
            {
                new() { Rt = new BattleGridPoint { X = Columns - 1, Y = Rows - 1 } },
            };

            scheduler = new TaskScheduler();
            map = new BattleMap(MapId, BattleMapType.Instance, TimeLimitMs, bridge, scheduler,
                grid, new List<MapCellForPathFinding>(), regions, ElapsedMs);

            if (!map.CreateBattleUnit(Hero, ElapsedMs) || !map.CreateBattleUnit(Monster, ElapsedMs))
            {
                Reset();
                throw new InvalidOperationException("无法创建测试战斗单位，请检查出生格。");
            }
        }

        internal void Advance(long elapsedMs)
        {
            if (!IsRunning) return;

            ElapsedMs += elapsedMs;
            scheduler.Update(ElapsedMs);
            Result = map.BattleResult;
            if (Result != BattleResult.None)
            {
                // 共享核心在结算时已经销毁并注销地图。
                map = null;
                scheduler = null;
            }
        }

        internal void Reset()
        {
            map?.Destroy(ElapsedMs);
            map = null;
            scheduler = null;
            Result = BattleResult.None;
            ElapsedMs = 0;
        }

        public void Dispose() => Reset();

        private static BattleUnitData CreateUnit(BattleUnitType type, int x, int y, int hp, int attack)
        {
            return new BattleUnitData
            {
                Uuid = new BattleUnitUuid(type, 1),
                X = x,
                Y = y,
                Hp = hp,
                Sight = 100,
                NormalAttackSkillId = LocalBattleData.NormalAttackId,
                SkillIdList = new List<uint>(),
                SkillLevelList = new List<uint>(),
                BaseBonusMap = new Dictionary<uint, BigInteger>(),
                BaseAttributeMap = new Dictionary<uint, BigInteger>
                {
                    [(uint)AttributeId.MaxHp] = hp,
                    [(uint)AttributeId.Atk] = attack,
                    [(uint)AttributeId.Def] = 5,
                    [(uint)AttributeId.As] = 100,
                    [(uint)AttributeId.Ms] = 300,
                    [(uint)AttributeId.Hit] = 100,
                    [(uint)AttributeId.ResCrit] = 100,
                    [(uint)AttributeId.CritDamage] = 15000,
                    [(uint)AttributeId.AttackDistance] = 10,
                },
            };
        }
    }
}