using System;
using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    public partial class BattleMap
    {
        public readonly List<FlyingBuff> FlyingBuffs = new();

        public long FlyingBuffUuid;

        public long NextFlyingBuffUuid => ++FlyingBuffUuid;

        public FlyingBuff GetFlyingBuff(long flyingBuffUuid)
        {
            var flyingBuff = FlyingBuffs.Find(buff => buff.Uuid == flyingBuffUuid);
            if (flyingBuff == null)
            {
                LogAdapter.Error($"[GetFlyingBuff] can not found flyingBuff:{flyingBuffUuid} in battleMap:{Id}");
            }

            return flyingBuff;
        }

        public void AddFlyingBuff(BuffCreator buffCreator, BattleUnit target, long flyEndTime)
        {
            var flyingBuff = new FlyingBuff
            {
                Uuid = NextFlyingBuffUuid,
                BuffCreator = buffCreator,
                TargetUnitUuid = target.Uuid,
                ActionTime = flyEndTime
            };

            FlyingBuffs.Add(flyingBuff);
            ScheduleFlyingBuff(flyingBuff);
        }

        public void ScheduleFlyingBuff(FlyingBuff flyingBuff)
        {
            TaskScheduler.Schedule(new FlyingBuffTask { MapId = Id, FlyingBuffUuid = flyingBuff.Uuid }, flyingBuff.ActionTime);
        }

        public void CancelFlyingBuff(FlyingBuff flyingBuff)
        {
            TaskScheduler.Cancel(new FlyingBuffTask { MapId = Id, FlyingBuffUuid = flyingBuff.Uuid }, flyingBuff.ActionTime);
        }
    }


    public struct FlyingBuffTask : IScheduledTask, IEquatable<FlyingBuffTask>
    {
        public uint MapId;
        public long FlyingBuffUuid;

        public void Execute(long expireTime)
        {
            var battleMap = BattleMap.GetBattleMap(MapId);
            var flyingBuff = battleMap?.GetFlyingBuff(FlyingBuffUuid);
            if (flyingBuff == null) return;

            battleMap.FlyingBuffs.Remove(flyingBuff);

            var sourceUnit = battleMap.GetUnit(flyingBuff.BuffCreator.CastSkillParams.SourceUnitUuid, true);
            var targetUnit = battleMap.GetUnit(flyingBuff.TargetUnitUuid, true);
            if (sourceUnit == null || targetUnit == null) return;
            targetUnit.AddBuff(flyingBuff.BuffCreator, expireTime);
        }

        public bool Equals(FlyingBuffTask other)
        {
            return MapId == other.MapId && FlyingBuffUuid == other.FlyingBuffUuid;
        }

        public override bool Equals(object obj)
        {
            return obj is FlyingBuffTask other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(MapId, FlyingBuffUuid);
        }
    }
}