
namespace ZbBattleTest.Core
{
// 定义随机数源接口
    public interface IRandomSource
    {
        long Int64();
        ulong GetCurrentSeed();
        double Float64();
    }

    public class DefaultRandomSource : IRandomSource
    {
        private readonly System.Random _random = new System.Random();

        public ulong GetCurrentSeed()
        {
            LogAdapter.Error("DefaultRandomSource not support GetCurrentSeed");
            return 0;
        }

        public long Int64()
        {
            // 生成两个 32 位随机数并拼成 64 位
            var high = (long)_random.Next(int.MinValue, int.MaxValue);
            var low = (long)_random.Next(int.MinValue, int.MaxValue);
            return (high << 32) ^ (low & 0xFFFFFFFFL);
        }

        public double Float64()
        {
            return _random.NextDouble();
        }
    }

    /// <summary>
    /// 带安全数的线性同余生成器随机数源
    /// </summary>
    public class LcgRandomSourceWithSafeNumber : IRandomSource
    {
        private ulong _seed;
        private readonly ulong _multiplier;
        private readonly ulong _increment;
        private readonly ulong _modulus;

        public LcgRandomSourceWithSafeNumber(ulong seed, ulong multiplier, ulong increment, ulong modulus)
        {
            _seed = seed;
            _multiplier = multiplier;
            _increment = increment;
            _modulus = modulus;
        }

        public ulong GetCurrentSeed()
        {
            return _seed;
        }

        public long Int64()
        {
            _seed = (_multiplier * _seed + _increment) % _modulus;
            return (long)(_seed % 9007199254740991UL);
        }

        public double Float64()
        {
            return (double)Int64() / 9007199254740991.0;
        }
    }
}