using System;

namespace ZbBattleTest.Core
{
    public partial class Buff
    {
        public void ScheduleTask()
        {
            if (EndTime > 0) ScheduleInvalidTask();

            if (this is IIntervalAction) ScheduleNextActionTask();
        }


        public void ScheduleInvalidTask()
        {
            TargetUnit.BattleMap.TaskScheduler.Schedule(new BuffInvalidTask
            {
                MapId = TargetUnit.BattleMap.Id,
                UnitUuid = TargetUnit.Uuid,
                BuffUuid = Uuid,
            }, EndTime);
        }

        public void CancelInvalidTask()
        {
            TargetUnit.BattleMap.TaskScheduler.Cancel(new BuffInvalidTask
            {
                MapId = TargetUnit.BattleMap.Id,
                UnitUuid = TargetUnit.Uuid,
                BuffUuid = Uuid,
            }, EndTime);
        }

        public void ScheduleNextActionTask()
        {
            if (this is not IIntervalAction intervalBuff) return;

            TargetUnit.BattleMap.TaskScheduler.Schedule(new NextBuffActionTask
            {
                MapId = TargetUnit.BattleMap.Id,
                UnitUuid = TargetUnit.Uuid,
                BuffUuid = Uuid,
            }, intervalBuff.NextActionTime);
        }

        public void CancelNextActionTask()
        {
            if (this is not IIntervalAction intervalBuff) return;

            TargetUnit.BattleMap.TaskScheduler.Cancel(new NextBuffActionTask
            {
                MapId = TargetUnit.BattleMap.Id,
                UnitUuid = TargetUnit.Uuid,
                BuffUuid = Uuid,
            }, intervalBuff.NextActionTime);
        }
    }

    public struct BuffInvalidTask : IScheduledTask, IEquatable<BuffInvalidTask>
    {
        public uint MapId;
        public BattleUnitUuid UnitUuid;
        public long BuffUuid;

        public void Execute(long expireTime)
        {
            var battleMap = BattleMap.GetBattleMap(MapId);
            var battleUnit = battleMap?.GetUnit(UnitUuid);
            var buff = battleUnit?.GetBuff(BuffUuid);
            buff?.Invalidate1(expireTime);
        }

        public bool Equals(BuffInvalidTask other)
        {
            return MapId == other.MapId && UnitUuid.Equals(other.UnitUuid) && BuffUuid == other.BuffUuid;
        }

        public override bool Equals(object obj)
        {
            return obj is BuffInvalidTask other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(MapId, UnitUuid, BuffUuid);
        }
    }

    public struct NextBuffActionTask : IScheduledTask, IEquatable<NextBuffActionTask>
    {
        public uint MapId;
        public BattleUnitUuid UnitUuid;
        public long BuffUuid;

        public void Execute(long expireTime)
        {
            var battleMap = BattleMap.GetBattleMap(MapId);
            var battleUnit = battleMap?.GetUnit(UnitUuid);
            var buff = battleUnit?.GetBuff(BuffUuid);
            buff?.Action(expireTime);
        }

        public bool Equals(NextBuffActionTask other)
        {
            return MapId == other.MapId && UnitUuid.Equals(other.UnitUuid) && BuffUuid == other.BuffUuid;
        }

        public override bool Equals(object obj)
        {
            return obj is NextBuffActionTask other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(MapId, UnitUuid, BuffUuid);
        }
    }
}