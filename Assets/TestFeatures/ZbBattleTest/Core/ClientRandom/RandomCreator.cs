namespace ZbBattleTest.Core
{
    public class RandUtilCreator
    {
        public static RandUtil NewLCGRandomWithSafeNumberDefault(ulong seed)
        {
            return NewLCGRandomWithSafeNumber(seed, 6364136223846793005, 1, ((ulong)1) << 63);
        }

        public static RandUtil NewLCGRandomWithSafeNumber(ulong seed, ulong multiplier, ulong increment, ulong modulus)
        {
            var source = new LcgRandomSourceWithSafeNumber(seed, multiplier, increment, modulus);
            return new RandUtil(source);
        }
    }
}