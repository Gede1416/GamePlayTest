using System;
using System.Collections.Generic;
using System.Linq;

namespace ZbBattleTest.Core
{
    /// <summary>
    /// 战斗单位的预置属性替换数据, 只填写需要覆盖的属性和加成。
    /// </summary>
    public sealed class BattleUnitReplaceData
    {
        public long ReplaceTimeMs; // 从本场战斗开始经过的毫秒数, 0 表示注册时立即替换
        public BattleUnitData BattleUnitData; // 目标 UUID 和待覆盖的属性, 不替换血量、技能及位置
    }

    /// <summary>
    /// 在战斗逻辑时间轴上执行预置的单位属性替换计划。
    /// </summary>
    public partial class BattleMap
    {
        private readonly long _battleStartTime; // 本场战斗开始的逻辑毫秒时间戳
        private BattleUnitReplaceData[] _unitReplacePlans = Array.Empty<BattleUnitReplaceData>(); // 待执行计划, 已执行项置空以释放数据
        private long _unitReplacePlanVersion; // 本地图内的计划批次, 防止旧任务执行新计划
        private bool _unitReplacePlansStopped; // 地图销毁后停止注册和执行替换计划

        /// <summary>
        /// 单位创建后、推进战斗前设置计划; 重复设置会取消旧计划, 空列表用于清空。
        /// 按时间排序且同刻保持传入顺序, 0 毫秒计划立即执行; 非法数据在替换旧计划前抛出异常。
        /// </summary>
        public void SetUnitReplacePlans(IReadOnlyList<BattleUnitReplaceData> replaceList)
        {
            if (replaceList == null) throw new ArgumentNullException(nameof(replaceList));
            if (_unitReplacePlansStopped || BattleResult != BattleResult.None)
            {
                throw new InvalidOperationException($"Cannot set unit replace plans for finished battle map:{Id}");
            }

            // 先校验整批数据并复制属性, 避免部分注册或调用方后续修改影响战斗结果。
            var plans = new BattleUnitReplaceData[replaceList.Count];
            for (var i = 0; i < replaceList.Count; i++)
            {
                var plan = replaceList[i];
                if (plan?.BattleUnitData == null || plan.ReplaceTimeMs < 0)
                {
                    throw new ArgumentException($"Invalid unit replace plan, map:{Id}, index:{i}", nameof(replaceList));
                }

                var data = plan.BattleUnitData;
                plans[i] = new BattleUnitReplaceData
                {
                    ReplaceTimeMs = plan.ReplaceTimeMs,
                    BattleUnitData = new BattleUnitData
                    {
                        Uuid = data.Uuid,
                        BaseAttributeMap = data.BaseAttributeMap == null ? new() : new(data.BaseAttributeMap),
                        BaseBonusMap = data.BaseBonusMap == null ? new() : new(data.BaseBonusMap),
                    },
                };
            }

            // OrderBy 保留同刻计划的输入顺序, 配合调度器的 FIFO 顺序保证覆盖结果一致。
            plans = plans.OrderBy(plan => plan.ReplaceTimeMs).ToArray();
            var version = checked(_unitReplacePlanVersion + 1);
            CancelUnitReplacePlans();
            _unitReplacePlans = plans;
            _unitReplacePlanVersion = version;

            for (var i = 0; i < plans.Length; i++)
            {
                // 立即执行的回调可能销毁地图或重新设置计划, 此时不能继续注册旧批次。
                if (_unitReplacePlansStopped || _unitReplacePlanVersion != version) return;
                var plan = plans[i];
                if (plan == null) continue;

                var task = new BattleUnitReplaceTask(this, version, i);
                var executeTime = _battleStartTime + plan.ReplaceTimeMs;
                if (plan.ReplaceTimeMs == 0)
                {
                    task.Execute(executeTime);
                }
                else
                {
                    TaskScheduler.Schedule(task, executeTime);
                }
            }
        }

        /// <summary>
        /// 消费一次计划并更新存活单位, 单位不存在、已死亡或战斗已结束时跳过。
        /// </summary>
        private void ExecuteUnitReplacePlan(long version, int planIndex, long actionTime)
        {
            if (_unitReplacePlansStopped || version != _unitReplacePlanVersion) return;
            var plan = _unitReplacePlans[planIndex];
            if (plan == null) return;
            _unitReplacePlans[planIndex] = null;

            if (BattleResult != BattleResult.None || (EndTime > 0 && actionTime >= EndTime)) return;
            var unit = GetUnit(plan.BattleUnitData.Uuid, true);
            if (unit == null || unit.Hp <= 0 || unit.State != BattleUnitState.None) return;

            unit.ReplaceAttributes(plan.BattleUnitData, actionTime);
            _bridgeEvent.OnUnitAttributeChange(Id, unit.Uuid);
        }

        /// <summary>
        /// 取消尚未执行的任务并释放计划数据。
        /// </summary>
        private void CancelUnitReplacePlans()
        {
            for (var i = 0; i < _unitReplacePlans.Length; i++)
            {
                var plan = _unitReplacePlans[i];
                if (plan == null) continue;
                TaskScheduler.Cancel(new BattleUnitReplaceTask(this, _unitReplacePlanVersion, i),
                    _battleStartTime + plan.ReplaceTimeMs);
            }
            _unitReplacePlans = Array.Empty<BattleUnitReplaceData>();
        }

        /// <summary>
        /// 地图销毁时关闭计划入口并取消全部待执行任务。
        /// </summary>
        private void StopUnitReplacePlans()
        {
            _unitReplacePlansStopped = true;
            CancelUnitReplacePlans();
        }

        /// <summary>
        /// 以地图实例、计划批次和下标标识任务, 同单位同刻的多个计划也能独立执行。
        /// </summary>
        private readonly struct BattleUnitReplaceTask : IScheduledTask, IEquatable<BattleUnitReplaceTask>
        {
            private readonly BattleMap _battleMap; // 所属地图实例, 防止地图 ID 复用后影响新战斗
            private readonly long _version; // 注册时的计划批次
            private readonly int _planIndex; // 当前批次内的计划下标

            /// <summary>
            /// 绑定本次计划的地图实例和唯一标识。
            /// </summary>
            public BattleUnitReplaceTask(BattleMap battleMap, long version, int planIndex)
            {
                _battleMap = battleMap;
                _version = version;
                _planIndex = planIndex;
            }

            /// <summary>
            /// 按调度器传入的逻辑毫秒时间执行替换。
            /// </summary>
            public void Execute(long expireTime)
            {
                _battleMap.ExecuteUnitReplacePlan(_version, _planIndex, expireTime);
            }

            public bool Equals(BattleUnitReplaceTask other)
            {
                return ReferenceEquals(_battleMap, other._battleMap) &&
                       _version == other._version && _planIndex == other._planIndex;
            }

            public override bool Equals(object obj)
            {
                return obj is BattleUnitReplaceTask other && Equals(other);
            }

            public override int GetHashCode()
            {
                return HashCode.Combine(_battleMap, _version, _planIndex);
            }
        }
    }
}
