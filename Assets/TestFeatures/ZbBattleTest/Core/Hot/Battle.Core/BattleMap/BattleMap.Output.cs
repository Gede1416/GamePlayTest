using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    // 用 BridgeEvent.cs 
    public partial class BattleMap
    {
        private readonly IBridgeEvent _bridgeEvent;

        public void OutputBattleUnitDead(BattleUnit unit, long actionTime)
        {
            _bridgeEvent.OnDead(Id, unit.Uuid, unit.Killer, unit.AttackerUuidList);
        }

        // 单位移动
        public void OutputBattleUnitMoveData(BattleUnit unit)
        {
            var fromIndexX = unit.MoveData.Source.X;
            var fromIndexY = unit.MoveData.Source.Y;
            var toIndexX = unit.MoveData.Target.X;
            var toIndexY = unit.MoveData.Target.Y;

            var startTime = unit.MoveData.MoveTime;
            var endTime = unit.MoveData.ArrivalTime;

            _bridgeEvent.OnMove(Id, unit.Uuid, fromIndexX, fromIndexY, toIndexX, toIndexY, startTime, endTime);
        }

        // 单位血量变化
        public void OutputBattleUnitHpChange(BattleUnit unit, long actionTime, HpChangeArgs args)
        {
            _bridgeEvent.OnHpChange(Id, unit.Uuid, unit.Hp, IsMonsterExtraBonusEffecting, args);
        }
        
        public void OutputBattleUnitMaxHpChange(BattleUnit unit, long actionTime)
        {
            _bridgeEvent.OnMaxHpChange(Id, unit.Uuid, unit.FinalAttribute.GetValue(AttributeId.MaxHp), IsMonsterExtraBonusEffecting);
        }

        // 单位目标设置/变化
        public void OutputBattleUnitTargetChange(BattleUnit unit, long actionTime)
        {
            _bridgeEvent.OnTargetChange(Id, unit.Uuid, unit.Target?.Uuid ?? new BattleUnitUuid(0, 0));
        }

        // 战斗回合/状态变化
        public void OutputBattleRoundUpdate(BattleUnit unit, long actionTime)
        {
            _bridgeEvent.OnBattleRoundUpdate(Id, unit.Uuid, unit.Round);
        }

        // 单位释放技能
        public void OutputBattleUnitCastSkill(BattleUnit unit, BattleUnitUuid targetUnitUuid, uint skillId, long actionTime)
        {
            _bridgeEvent.OnCastSkill(Id, unit.Uuid, targetUnitUuid, skillId);
        }

        public void OutputBattleUnitLeaveBattleMap(BattleUnit unit, long actionTime)
        {
            _bridgeEvent.OnBattleUnitLeaveBattleMap(Id, unit.Uuid);
        }

        public void OutputPlayBuffEffect(BattleUnitUuid sourceUnitUuid, BattleUnitUuid targetUnitUuid, uint buffId, long flyTime, long actionTime)
        {
            _bridgeEvent.OnPlayBuffEffect(Id, sourceUnitUuid, targetUnitUuid, flyTime, buffId);
        }

        public void OutputTriggerBuffCreator(BattleUnitUuid sourceUnitUuid, uint buffId, long actionTime)
        {
            _bridgeEvent.OnTriggerBuffCreator(Id, sourceUnitUuid, buffId);
        }
        
        public void OutputAddBuff(BattleUnitUuid targetUnitUuid, Buff buff, long actionTime)
        {
            _bridgeEvent.OnAddBuff(Id, targetUnitUuid, buff);
        }

        public void OutputRemoveBuff(BattleUnitUuid targetUnitUuid, long buffUuid, long actionTime)
        {
            _bridgeEvent.OnRemoveBuff(Id, targetUnitUuid, buffUuid);
        }

        public void OutputBattleMapShowFinish()
        {
            _bridgeEvent.OnBattleMapShowFinish(Id);
        }
    }
}