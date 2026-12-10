using System;

namespace ZbBattleTest.Core
{
    public partial class BattleUnit
    {
        public BattleRound Round = new();

        public void RoundAction(long actionTime)
        {
            if (IsCastingSkill || Round.IsPaused || !Round.IsAttacking) return;

            // 出手任务已被消费，后续变速或施法恢复不能再次安排本轮出手。
            Round.IsAttacking = false;
            if (BattleMap.IsInMonsterStrike)
            {
                var previousTarget = Target;
                RefreshMonsterStrikeTarget(actionTime);
                if (Target != previousTarget || Target == null || !CanAttackUnit(Target)) return;
            }

            NormalAttack(actionTime);
        }

        public bool CanBeginRound()
        {
            if (IsCastingSkill || State != BattleUnitState.None || Hp <= 0) return false;
            if (Target == null) return false;
            if (BattleMap.IsInMonsterStrike && !CanAttackUnit(Target)) return false;

            return Round.Interval == 0;
        }

        public void BeginRound(long actionTime)
        {
            if (!CanBeginRound()) return;

            var interval = GetRoundTime();

            Round.StartTime = actionTime;
            Round.Interval = interval;
            Round.StopTime = Round.StartTime + Round.Interval;
            Round.IsAttacking = true;
            Round.CalActionTime(LocalBattleData.AttackWindupPermille);

            ScheduleRoundActionTask();
            ScheduleNextRoundTask();


            BattleMap.OutputBattleRoundUpdate(this, actionTime);
        }

        private void UpdateRoundTimeAfterAsChanged(long actionTime)
        {
            // 服务端首回合从 0 毫秒开始, 用回合间隔区分尚未开战的空回合。
            if (Round.Interval == 0) return;

            var newInterval = GetRoundTime();

            if (newInterval == Round.Interval) return;

            // 锁定期间进度停留在暂停时刻，只更新攻速，不恢复任何普攻任务。
            if (Round.IsPaused)
            {
                Round.SpeedUp(newInterval, LocalBattleData.AttackWindupPermille, Round.PauseTime);
                return;
            }

            CancelNextRoundTask();

            if (Round.IsAttacking)
            {
                CancelRoundActionTask();
            }

            Round.SpeedUp(newInterval, LocalBattleData.AttackWindupPermille, actionTime);

            var currentRound = Round;
            ScheduleNextRoundTask();

            if (ReferenceEquals(Round, currentRound) && Round.IsAttacking)
            {
                ScheduleRoundActionTask();
            }

            BattleMap.OutputBattleRoundUpdate(this, actionTime);
        }


        public void ScheduleRoundActionTask()
        {
            if (IsCastingSkill || Round.IsPaused || !Round.IsAttacking) return;

            BattleMap.TaskScheduler.Schedule(new RoundActionTask { MapId = BattleMap.Id, UnitUuid = Uuid }, Round.ActionTime);
        }

        public void CancelRoundActionTask()
        {
            BattleMap.TaskScheduler.Cancel(new RoundActionTask { MapId = BattleMap.Id, UnitUuid = Uuid }, Round.ActionTime);
        }

        public void ScheduleNextRoundTask()
        {
            if (IsCastingSkill || Round.IsPaused) return;

            BattleMap.TaskScheduler.Schedule(new NextRoundTask { MapId = BattleMap.Id, UnitUuid = Uuid }, Round.StopTime);
        }

        public void CancelNextRoundTask()
        {
            BattleMap.TaskScheduler.Cancel(new NextRoundTask { MapId = BattleMap.Id, UnitUuid = Uuid }, Round.StopTime);
        }

        /**
         * 攻击频率公式
        普通攻击的攻击间隔basicAtkInterval(每隔这么多秒进行一次普通攻击) = param1 / ( Attacker.asp + param2 )
        其中：
            basicAtkInterval有阈值，配置在property.1202
            param1和param2为常量，配置在property.1203、property.1204
         */
        private long GetRoundTime()
        {
            long param1 = LocalBattleData.AttackIntervalNumerator;
            long param2 = LocalBattleData.AttackSpeedOffset;
            long minInterval = LocalBattleData.MinAttackIntervalMs;
            var asValue = (long)FinalAttribute.GetValue(AttributeId.As);

            if (asValue <= 0)
            {
                return minInterval;
            }

            var interval = param1 * 1000 / (asValue + param2);

            if (interval < minInterval)
            {
                interval = minInterval;
            }

            return interval;
        }

        public void CleanBattleRound(long actionTime)
        {
            if (Round.Interval == 0) return;

            if (Round.IsAttacking)
            {
                CancelRoundActionTask();
            }

            if (Round.StopTime != 0)
            {
                CancelNextRoundTask();
            }

            Round = new BattleRound();

            BattleMap.OutputBattleRoundUpdate(this, actionTime);
        }

        /// <summary>暂停当前普攻循环，保留尚未消耗的出手和回合进度。</summary>
        private void PauseBattleRound(long actionTime)
        {
            if (Round.Interval == 0 || Round.IsPaused) return;

            if (Round.IsAttacking) CancelRoundActionTask();
            CancelNextRoundTask();
            Round.IsPaused = true;
            Round.PauseTime = actionTime;
        }

        /// <summary>按剩余进度继续普攻；暂停期间清理过目标或回合则重新开轮。</summary>
        private void ResumeBattleRound(long actionTime)
        {
            if (!Round.IsPaused)
            {
                if (CanBeginRound()) BeginRound(actionTime);
                return;
            }

            var currentRound = Round;
            currentRound.Resume(actionTime);
            if (currentRound.IsAttacking)
            {
                BattleMap.OutputBattleRoundUpdate(this, actionTime);
                ScheduleRoundActionTask();
            }

            // 剩余时间为零时，出手可能同步触发新回合或新施法，不能再安排旧任务。
            if (ReferenceEquals(Round, currentRound) && !IsCastingSkill && !currentRound.IsPaused)
            {
                ScheduleNextRoundTask();
            }
        }
    }

    /**
     * 普攻循环
     */
    public class BattleRound
    {
        public long StartTime { get; set; } // 普攻循环开始时间
        public long StopTime { get; set; } // 普攻循环结束时间
        public long ActionTime { get; set; } // 普攻打出去的时间
        public long Interval { get; set; } // 普攻间隔时间
        public bool IsAttacking { get; set; } // 本轮是否还有尚未消费的出手
        public bool IsPaused { get; set; } // 是否因施法锁定而暂停
        public long PauseTime { get; set; } // 暂停时的逻辑时间，零毫秒也有效
        public SpeedChangeInfo SpeedChangeInfo { get; set; } // 攻速变化

        /// <summary>整体平移回合时间，施法耗时不计入普攻进度。</summary>
        public void Resume(long actionTime)
        {
            var pausedDuration = actionTime - PauseTime;
            StartTime += pausedDuration;
            StopTime += pausedDuration;
            ActionTime += pausedDuration;
            if (SpeedChangeInfo != null) SpeedChangeInfo.SpeedChangeTime += pausedDuration;
            IsPaused = false;
            PauseTime = 0;
        }

        // 根据 actionTimeThousands 计算 ActionTime
        public void CalActionTime(long actionTimeThousands)
        {
            if (SpeedChangeInfo == null)
            {
                ActionTime = StartTime + Interval * actionTimeThousands / 1000;
            }
            else if (SpeedChangeInfo.PastThousands < actionTimeThousands)
            {
                ActionTime = SpeedChangeInfo.SpeedChangeTime
                             + (actionTimeThousands - SpeedChangeInfo.PastThousands) * Interval / 1000;
            }
        }

        // 提速/变速处理
        public void SpeedUp(long interval, long actionTimeThousands, long actionTime)
        {
            if (Interval == 0)
            {
                // 避免除以零（与 Go 原始实现假定 Interval 非零，保守处理）
                Interval = interval;
                SpeedChangeInfo = new SpeedChangeInfo { SpeedChangeTime = actionTime, PastThousands = 0 };
                StopTime = SpeedChangeInfo.SpeedChangeTime + (1000 - SpeedChangeInfo.PastThousands) * Interval / 1000;
                CalActionTime(actionTimeThousands);
                return;
            }

            if (SpeedChangeInfo != null)
            {
                SpeedChangeInfo.PastThousands += (actionTime - SpeedChangeInfo.SpeedChangeTime) * 1000 / Interval;
            }
            else
            {
                SpeedChangeInfo = new SpeedChangeInfo
                {
                    PastThousands = (actionTime - StartTime) * 1000 / Interval
                };
            }

            Interval = interval;
            SpeedChangeInfo.SpeedChangeTime = actionTime;
            StopTime = SpeedChangeInfo.SpeedChangeTime + (1000 - SpeedChangeInfo.PastThousands) * Interval / 1000;
            CalActionTime(actionTimeThousands);
        }
    }

    public class SpeedChangeInfo
    {
        public long SpeedChangeTime { get; set; } // 攻速变化时间点
        public long PastThousands { get; set; } // 攻速变化时, 循环走了多少(千分比)
    }

    public struct RoundActionTask : IScheduledTask, IEquatable<RoundActionTask>
    {
        public uint MapId;
        public BattleUnitUuid UnitUuid;

        public void Execute(long expireTime)
        {
            var battleMap = BattleMap.GetBattleMap(MapId);
            var battleUnit = battleMap?.GetUnit(UnitUuid);
            battleUnit?.RoundAction(expireTime);
        }

        public bool Equals(RoundActionTask other)
        {
            return MapId == other.MapId && UnitUuid.Equals(other.UnitUuid);
        }

        public override bool Equals(object obj)
        {
            return obj is RoundActionTask other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(MapId, UnitUuid);
        }
    }

    public struct NextRoundTask : IScheduledTask, IEquatable<NextRoundTask>
    {
        public uint MapId;
        public BattleUnitUuid UnitUuid;

        public void Execute(long expireTime)
        {
            var battleMap = BattleMap.GetBattleMap(MapId);
            var battleUnit = battleMap?.GetUnit(UnitUuid);
            if (battleUnit == null || battleUnit.IsCastingSkill || battleUnit.Round.IsPaused) return;

            battleUnit.Round = new BattleRound();
            if (battleUnit.CanBeginRound())
            {
                battleUnit.BeginRound(expireTime);
            }
        }

        public bool Equals(NextRoundTask other)
        {
            return MapId == other.MapId && UnitUuid.Equals(other.UnitUuid);
        }

        public override bool Equals(object obj)
        {
            return obj is NextRoundTask other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(MapId, UnitUuid);
        }
    }
}
