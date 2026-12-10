using System;
using System.Numerics;

namespace ZbBattleTest.Core
{
    public class Bonus
    {
        private const int IdMin = (int)BonusId.IncMaxHp; // 枚举值连续，用定长数组代替 Dictionary，消除哈希查找和装箱
        private const int IdCount = (int)BonusId.DecAttackDistance - IdMin + 1;

        private readonly BigInteger[] _values = new BigInteger[IdCount]; // 默认值即 BigInteger.Zero

        public void AddValue(BonusId id, BigInteger value)
        {
            var index = (int)id - IdMin;
            if (index < 0 || index >= IdCount)
            {
                LogAdapter.Error($"[Bonus] invalid BonusId:{id}");
                return;
            }

            _values[index] += value;
        }

        public BigInteger GetValue(BonusId id)
        {
            return _values[(int)id - IdMin];
        }

        public void SetValue(BonusId id, BigInteger value)
        {
            var index = (int)id - IdMin;
            if (index < 0 || index >= IdCount) // 外部数据（配置/协议）可能传入非法 id，越界时报错并忽略
            {
                LogAdapter.Error($"[Bonus] invalid BonusId:{id}");
                return;
            }

            _values[index] = value;
        }

        public void Clear()
        {
            Array.Clear(_values, 0, IdCount);
        }

        public Bonus Add(Bonus bonus)
        {
            for (var i = 0; i < IdCount; i++)
            {
                if (!bonus._values[i].IsZero)
                {
                    _values[i] += bonus._values[i];
                }
            }

            return this;
        }

        public void Multiply(BigInteger factor)
        {
            for (var i = 0; i < IdCount; i++)
            {
                if (!_values[i].IsZero)
                {
                    _values[i] *= factor;
                }
            }
        }
    }
}