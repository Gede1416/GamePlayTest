using System.Collections.Generic;
using System.Numerics;

namespace ZbBattleTest.Core
{
    // 战斗里的各种事件，都通过这个传递给 表现层
    // 服务端用 服务端用 NullBridgeEvent 来表示空实现
    public interface IBridgeEvent
    {
        // 单位移动了
        // fromIndexX [0, n)
        public void OnMove(uint mapId, BattleUnitUuid battleUintUuid, int fromIndexX, int fromIndexY, int toIndexX,
            int toIndexY, long startTime, long endTime);

        // 单位死亡了
        public void OnDead(uint mapId, BattleUnitUuid battleUintUuid, BattleUnitUuid killerUuid, List<BattleUnitUuid> attackerUuidList);

        // 单位血量变化了
        public void OnHpChange(uint mapId, BattleUnitUuid battleUintUuid, BigInteger newHp, bool forMonsterBonus, HpChangeArgs args);

        public void OnMaxHpChange(uint mapId, BattleUnitUuid battleUintUuid, BigInteger newMaxHp, bool forMonsterBonus);
        
        // 单位设置了目标
        public void OnTargetChange(uint mapId, BattleUnitUuid battleUintUuid, BattleUnitUuid targetBattleUnitUuid);

        // 战斗回合变化了
        public void OnBattleRoundUpdate(uint mapId, BattleUnitUuid battleUintUuid, BattleRound battleRound);

        // 单位释放技能了
        public void OnCastSkill(uint mapId, BattleUnitUuid battleUintUuid, BattleUnitUuid targetUnitUuid, uint skillId);

        // 播放 EffectDefinition 里的 buff 效果
        public void OnPlayBuffEffect(uint mapId, BattleUnitUuid battleUintUuid, BattleUnitUuid targetUnitUuid, long flyingTime, uint buffId);

        public void OnTriggerBuffCreator(uint mapId, BattleUnitUuid battleUintUuid, uint buffId);

        // 单位离开了战斗地图 (进入生活区)
        public void OnBattleUnitLeaveBattleMap(uint mapId, BattleUnitUuid battleUintUuid);
        
        // 添加buff
        public void OnAddBuff(uint mapId, BattleUnitUuid battleUintUuid, Buff buff);

        // 移除buff
        public void OnRemoveBuff(uint mapId, BattleUnitUuid battleUintUuid, long buffUuid);
        
        public void OnBattleMapShowFinish(uint mapId);

        //目前只给联盟boss用，当替换属性的定时器到了就会触发此事件
        public void OnUnitAttributeChange(uint mapId, BattleUnitUuid battleUintUuid);

        //怪物突袭开始，传入守卫目标的uuid
        public void OnMonsterStrikeStart(uint mapId, BattleUnitUuid DefenceUnitUuid);

        //怪物突袭结束
        public void OnMonsterStrikeEnd(uint mapId);
    }

    public class NullBridgeEvent : IBridgeEvent
    {
        public virtual void OnMove(uint mapId, BattleUnitUuid battleUintUuid, int fromIndexX, int fromIndexY, int toIndexX, int toIndexY, long startTime, long endTime)
        {
        }

        public virtual void OnDead(uint mapId, BattleUnitUuid battleUintUuid, BattleUnitUuid killerUuid, List<BattleUnitUuid> attackerUuidList)
        {
        }

        public virtual void OnHpChange(uint mapId, BattleUnitUuid battleUintUuid, BigInteger newHp, bool forMonsterBonus, HpChangeArgs args)
        {
        }
        
        public virtual void OnMaxHpChange(uint mapId, BattleUnitUuid battleUintUuid, BigInteger newMaxHp, bool forMonsterBonus)
        {
        }
        
        public virtual void OnTargetChange(uint mapId, BattleUnitUuid battleUintUuid, BattleUnitUuid targetBattleUnitUuid)
        {
        }

        public virtual void OnBattleRoundUpdate(uint mapId, BattleUnitUuid battleUintUuid, BattleRound battleRound)
        {
        }

        public virtual void OnCastSkill(uint mapId, BattleUnitUuid battleUintUuid, BattleUnitUuid targetUnitUuid, uint skillId)
        {
        }

        public virtual void OnPlayBuffEffect(uint mapId, BattleUnitUuid battleUintUuid, BattleUnitUuid targetUnitUuid, long flyingTime, uint buffId)
        {
        }

        public virtual void OnTriggerBuffCreator(uint mapId, BattleUnitUuid battleUintUuid, uint buffId)
        {
        }

        public virtual void OnBattleUnitLeaveBattleMap(uint mapId, BattleUnitUuid battleUintUuid)
        {
        }

        public virtual void OnAddBuff(uint mapId, BattleUnitUuid battleUintUuid, Buff buff)
        {
        }

        public virtual void OnRemoveBuff(uint mapId, BattleUnitUuid battleUintUuid, long buffUuid)
        {
        }

        public virtual void OnBattleMapShowFinish(uint mapId)
        {
        }

        public virtual void OnUnitAttributeChange(uint mapId, BattleUnitUuid battleUintUuid)
        {
        }

        public virtual void OnMonsterStrikeStart(uint mapId, BattleUnitUuid DefenceUnitUuid)
        {
        }

        public virtual void OnMonsterStrikeEnd(uint mapId)
        {
        }
    }
}