
namespace ZbBattleTest.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    public class RandUtil
    {
        public static RandUtil Default = new RandUtil(new DefaultRandomSource());

        private readonly IRandomSource _source;

        public RandUtil(IRandomSource source)
        {
            _source = source;
        }

        public int RandomInt32(int b1, int b2)
        {
            return (int)RandomInt64(b1, b2);
        }

        public ushort RandomNextUInt16()
        {
            return (ushort)RandomInt64(0, 0xffff);
        }

        // [0, 4294967295) const MaxInt32 = 0xffffffff // DEC 4294967295
        public uint RandomNextUInt32()
        {
            return (uint)RandomInt64(0, 0xffffffff);
        }

        // return [min, max)
        public int RandomInt(int min, int max)
        {
            return (int)RandomInt64(min, max);
        }

        // return [min, max)
        public long RandomInt64(long b1, long b2)
        {
            if (b1 == b2)
                return b1;

            long min = b1, max = b2;
            if (min > max)
                (min, max) = (max, min);

            // 和客户端保持一致
            if (min == max - 1)
                return min;

            double nRand = Math.Floor(_source.Float64() * (max - min));
            return min + (long)nRand;
        }

        public float RandomFloat32(float b1, float b2)
        {
            if (b1.Equals(b2))
                return b1;

            float min = b1, max = b2;
            if (min > max)
                (min, max) = (max, min);

            return ((float)_source.Float64()) * (max - min) + min;
        }
        
        // return [min, max)
        public double RandomFloat64(double b1, double b2)
        {
            if (b1.Equals(b2))
                return b1;

            double min = b1, max = b2;
            if (min > max)
                (min, max) = (max, min);

            return _source.Float64() * (max - min) + min;
        }

        // 返回 N个 不重复的 在[min, max)中的值
        public int[] RandomMulti(int nBegin, int nEnd, int nNum)
        {
            List<int> retNumList = new List<int>();
            if (nBegin == nEnd)
                return retNumList.ToArray();

            if (nBegin > nEnd)
                (nBegin, nEnd) = (nEnd, nBegin);

            if (nNum >= (nEnd - nBegin))
            {
                LogAdapter.Error($"number of random is too large: {nNum}, {nBegin}, {nEnd}");
                for (int i = nBegin; i < nEnd; i++)
                    retNumList.Add(i);
                return retNumList.ToArray();
            }

            int nRandLen = nEnd - nBegin;
            int[] vAll = new int[nRandLen];
            for (int i = 0; i < nRandLen; i++)
                vAll[i] = i;

            for (int i = 0; i < nNum; i++)
            {
                int randNum = RandomInt32(0, nRandLen);
                retNumList.Add(nBegin + vAll[randNum]);
                vAll[randNum] = vAll[nRandLen - 1];
                nRandLen--;
            }

            return retNumList.ToArray();
        }

        // 根据权值，返回 count 个，允许重复的 Idx（注意是Idx，不是ID）
        public int[] RandomWithWeightRepeat(int[] originWeight, int n)
        {
            int allWeight = originWeight.Sum();

            List<int> randomIds = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int w = RandomInt32(0, allWeight);
                int totalWeight = 0;
                for (int sel = 0; sel < originWeight.Length; sel++)
                {
                    totalWeight += originWeight[sel];
                    if (totalWeight > w)
                    {
                        randomIds.Add(sel);
                        break;
                    }
                }
            }

            return randomIds.ToArray();
        }

        // rate: [0, 1]
        // 随机 n 次，返回 小于 rate 的 次数
        public int RandomNTimesByRate(double rate, int n)
        {
            if (n > 5000)
                LogAdapter.Error($"RandomNTimesByRate err Low performance: {n}");

            int ret = 0;
            for (int i = 0; i < n; i++)
            {
                if (RandomFloat64(0, 1) < rate)
                    ret++;
            }

            return ret;
        }

        // 根据权值，返回 count 个，不重复的 Idx（注意是Idx，不是ID）
        public List<int> RandomWithWeightNoRepeat(int[] originWeight, int n)
        {
            int[] weightCopy = (int[])originWeight.Clone();
            int[] initialIdx = new int[weightCopy.Length];
            for (int i = 0; i < weightCopy.Length; i++)
                initialIdx[i] = i;

            if (weightCopy.Length < n)
            {
                LogAdapter.Error($"RandomWithWeightNoRepeat err: {weightCopy.Length}, {n}");
                n = weightCopy.Length;
            }

            List<int> randomIds = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int allWeight = 0;
                for (int j = 0; j < weightCopy.Length - i; j++)
                    allWeight += weightCopy[j];

                int w = RandomInt32(0, allWeight);
                int totalWeight = 0;
                for (int sel = 0; sel < weightCopy.Length - i; sel++)
                {
                    totalWeight += weightCopy[sel];
                    if (totalWeight > w)
                    {
                        randomIds.Add(initialIdx[sel]);
                        weightCopy[sel] = weightCopy[weightCopy.Length - i - 1];
                        initialIdx[sel] = initialIdx[initialIdx.Length - i - 1];
                        break;
                    }
                }
            }

            return randomIds;
        }

        // 把一个总量，分成多份（允许有 0 值项）
        public List<long> RandomMultiPartAllowZero(long totalCount, int part)
        {
            if (part <= 0)
                return new List<long>();

            if (part == 1)
                return new List<long>{totalCount};

            List<long> randomNumberList = new List<long>();
            for (int i = 0; i < part - 1; i++)
                randomNumberList.Add(RandomInt64(0, totalCount + 1));

            randomNumberList.Sort();

            List<long> ret = new List<long>();
            for (int i = 0; i < part; i++)
            {
                if (i == 0)
                    ret.Add(randomNumberList[i]);
                else if (i == part - 1)
                    ret.Add(totalCount - randomNumberList[i - 1]);
                else
                    ret.Add(randomNumberList[i] - randomNumberList[i - 1]);
            }

            // long xx = ret.Sum();
            return ret;
        }

        // 把一个总量，分成多份(不允许有 0 值项)
        public List<long> RandomMultiPartNoZero(long totalCount, int part)
        {
            if (totalCount < part)
                return new List<long>();

            if (part == 0)
                return new List<long>();

            if (part == 1)
                return new List<long> { totalCount };

            long maxRandomNumber = totalCount - part;
            List<long> randomNumberList = new List<long>();
            for (int i = 0; i < part - 1; i++)
                randomNumberList.Add(RandomInt64(0, maxRandomNumber + 1));

            randomNumberList.Sort();

            List<long> ret = new List<long>();
            for (int i = 0; i < randomNumberList.Count; i++)
            {
                if (i == 0)
                    ret.Add(randomNumberList[i] + 1);
                else
                    ret.Add(randomNumberList[i] - randomNumberList[i - 1] + 1);
            }

            ret.Add(maxRandomNumber - randomNumberList[randomNumberList.Count - 1] + 1);
            return ret;
        }

        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = RandomInt(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        public bool CheckAllElements<T>(IList<T> list, Func<T, bool> check)
        {
            return list.All(check);
        }

        public void ReverseSlice<T>(IList<T> list)
        {
            int n = list.Count;
            for (int i = 0; i < n / 2; i++)
            {
                T temp = list[i];
                list[i] = list[n - 1 - i];
                list[n - 1 - i] = temp;
            }
        }

        // 返回[a, b)不重复的n个数 ([a, b)范围很小时使用)
        public uint[] RandomNumbersWithNoRepeat(uint a, uint b, uint n)
        {
            if (a >= b || (b - a) < n)
            {
                LogAdapter.Error($"param error {a} {b} {n} [RandomNumbersWithNoRepeat]");
                return Array.Empty<uint>();
            }

            List<uint> ret = new List<uint>();
            for (uint i = a; i < b; i++)
                ret.Add(i);

            Shuffle(ret);
            return ret.Take((int)n).ToArray();
        }

        // 纯数字
        public string RandomSimpleNumber(int strLen)
        {
            string letterBytes = "0123456789";
            char[] b = new char[strLen];
            for (int i = 0; i < strLen; i++)
                b[i] = letterBytes[RandomInt32(0, letterBytes.Length)];
            return new string(b);
        }

        // 纯英文
        public string RandomSimpleEnglish(int strLen)
        {
            string letterBytes = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
            char[] b = new char[strLen];
            for (int i = 0; i < strLen; i++)
                b[i] = letterBytes[RandomInt32(0, letterBytes.Length)];
            return new string(b);
        }

        // 数字加英文组合
        public string RandomSimpleString(int strLen)
        {
            string letterBytes = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            char[] b = new char[strLen];
            for (int i = 0; i < strLen; i++)
                b[i] = letterBytes[RandomInt32(0, letterBytes.Length)];
            return new string(b);
        }

        // 加入符号
        public string RandomComplexString(int strLen)
        {
            // 不要有冒号！！！
            string letterBytes = "!@#$%&*()-_=+|abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            char[] b = new char[strLen];
            for (int i = 0; i < strLen; i++)
                b[i] = letterBytes[RandomInt32(0, letterBytes.Length)];
            return new string(b);
        }

        public byte[] RandomBytes(int n)
        {
            byte[] b = new byte[n];
            for (int i = 0; i < n; i++)
                b[i] = (byte)RandomInt(0, 256);
            return b;
        }
    }
}