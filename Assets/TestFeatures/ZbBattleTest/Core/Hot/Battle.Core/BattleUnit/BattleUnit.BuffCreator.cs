using System;
using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    public partial class BattleUnit
    {
        public readonly List<BuffCreator> BuffCreators = new();

        // 添加BuffCreator
        private void AddBuffCreator(CastSkillParams @params, EffectDefinition buffItem, int buffIndex, long actionTime)
        {
            var buffCreator = new BuffCreator
            {
                Uuid = BattleMap.NextBuffCreatorUuid,
                BattleMap = BattleMap,
                BuffItem = buffItem,
                BuffIndex = buffIndex,
                CastSkillParams = @params,
                IsValid = true,
                TriggerType = (BuffCreatorTriggerType)Enum.Parse(typeof(BuffCreatorTriggerType), buffItem.GetBuffCreatorTriggerParam(@params.Skill, 0)),
                EndTime = actionTime + buffItem.TriggerDuration
            };

            if (buffItem.TriggerDuration is -1 or 0)
            {
                buffCreator.EndTime = buffItem.TriggerDuration;
            }

            BuffCreators.Add(buffCreator);
            buffCreator.ScheduleInvalidTask();

            if (buffCreator.EndTime == 0) // 立即触发
            {
                buffCreator.OnTrigger(new BuffTriggerContext(), actionTime);
            }
        }

        private void AddNextBuffCreator(BuffCreator buffCreator, long actionTime)
        {
            var nextBuffIndexList = buffCreator.GetNextBuffIndexList();
            var skillItem = buffCreator.CastSkillParams.Skill.SkillItem;

            foreach (var nextBuffIndex in nextBuffIndexList)
            {
                var buffId = skillItem.SkillsBasicList[nextBuffIndex];
                var buffItem = LocalBattleData.GetEffect((uint)buffId);
                if (buffItem == null) continue;

                AddBuffCreator(buffCreator.CastSkillParams, buffItem, nextBuffIndex, actionTime);
            }
        }

        public void TriggerBuffCreators(BuffCreatorTriggerType triggerType, BuffTriggerContext ctx, long actionTime)
        {
            foreach (var buffCreator in BuffCreators)
            {
                if (buffCreator.TriggerType != triggerType) continue;

                if (!buffCreator.IsValid) continue;

                buffCreator.OnTrigger(ctx, actionTime);
            }
        }
    }
}