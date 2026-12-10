using System;
using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    public struct BattleGridPoint
    {
        public int X { get; set; }
        public int Y { get; set; }
    }

    public struct BattleGridRegion
    {
        public BattleGridPoint Lb { get; set; }
        public BattleGridPoint Rt { get; set; }
    }

    internal static class LogAdapter
    {
        internal static Action<string> Trace = _ => { };
        internal static Action<string> Debug = _ => { };
        internal static Action<string> Error = Console.Error.WriteLine;
    }

    public sealed class SkillDefinition
    {
        public uint ID { get; set; }
        public int Type { get; set; }
        public int Cd { get; set; }
        public int MaxLevel { get; set; } = 1;
        public IReadOnlyList<int> SkillsBasicList { get; set; }
    }

    public sealed class EffectDefinition
    {
        public uint ID { get; set; }
        public int SkillsBasicEffect { get; set; }
        public int TakeEffectTime { get; set; }
        public int Target { get; set; }
        public int Range { get; set; }
        public int TargetNum { get; set; }
        public int TriggerDuration { get; set; }
        public int Duration { get; set; }
        public int MaxLevelDuration { get; set; }
        public int SkillCastTime { get; set; }
        public int InitialLayers { get; set; }
        public int MaxLayers { get; set; }
        public IReadOnlyList<string> BasicSkillParamList { get; set; }
        public IReadOnlyList<string> MaxBasicSkillParamList { get; set; }
        public IReadOnlyList<string> BasicSkillTriggerParamList { get; set; }
        public IReadOnlyList<string> MaxLevelBasicSkillTriggerParamList { get; set; }
    }

    internal static class LocalBattleData
    {
        // 测试场参数。沿用原战斗公式的毫秒、千分位和万分位单位。
        internal const int CareerCounterRate = 0;
        internal const int DamageDivisor = 1000;
        internal const int MinAttackIntervalMs = 350;
        internal const int AttackIntervalNumerator = 100;
        internal const int AttackSpeedOffset = 0;
        internal const int AttackWindupPermille = 500;
        internal const int MoveIntervalNumerator = 100;
        internal const int ProjectileMsPerCell = 90;
        internal const int MonsterPatrolRadius = 2;

        internal const uint NormalAttackId = 1;

        private static readonly SkillDefinition NormalAttack = new()
        {
            ID = NormalAttackId,
            Type = (int)SkillType.NormalAttack,
            SkillsBasicList = new[] { 1 },
        };

        private static readonly EffectDefinition Strike = new()
        {
            ID = 1,
            SkillsBasicEffect = (int)BuffType.Damage,
            TakeEffectTime = (int)BuffCreateOccasionType.Immediately,
            Target = (int)BuffSelectTargetType.Target,
            TargetNum = 1,
            BasicSkillParamList = new[] { "10000" },
            MaxBasicSkillParamList = new[] { "10000" },
            BasicSkillTriggerParamList = new[] { "0" },
            MaxLevelBasicSkillTriggerParamList = new[] { "0" },
        };

        internal static SkillDefinition GetSkill(uint id)
        {
            return id == NormalAttackId
                ? NormalAttack
                : throw new ArgumentOutOfRangeException(nameof(id), id, "未知的测试技能");
        }

        internal static EffectDefinition GetEffect(uint id)
        {
            return id == Strike.ID
                ? Strike
                : throw new ArgumentOutOfRangeException(nameof(id), id, "未知的测试效果");
        }
    }
}