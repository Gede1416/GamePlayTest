using System.Collections.Generic;
using System.Numerics;

namespace ZbBattleTest.Core
{
    public class BattleUnitData
    {
        public BattleUnitUuid Uuid; // 单位唯一ID

        public int X; // X坐标
        public int Y; // Y坐标

        public int UnitType; // Deprecated, 使用 BattleUnitUuid 标识
        public int Career; // 职业  hero 表里的 camp


        public BigInteger Hp; // 生命值

        public Dictionary<uint, BigInteger> BaseAttributeMap; // 基础属性 key: enum AttributeId, value: 属性值
        public Dictionary<uint, BigInteger> BaseBonusMap; // 基础加成 key: enum BonusId, value: 加成值

        public List<uint> SkillIdList; // 技能列表
        public List<uint> SkillLevelList; // 技能等级列表

        public uint NormalAttackSkillId; // 普通攻击技能ID

        public int Sight; // 视野范围
        
        public List<BattleUnitCellOffset> OccupiedCellOffsetList; // 单位最外圈占格相对于中心点的偏移
    }

    /// <summary>
    /// 战斗单位占格偏移
    /// </summary>
    public struct BattleUnitCellOffset
    {
        public int X; // X轴偏移
        public int Y; // Y轴偏移
    }

    public enum BattleUnitType
    {
        None = 0,
        Hero,
        Monster,
        Boss,
        DefenseTarget,
    }
}