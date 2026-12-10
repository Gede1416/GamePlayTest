using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    /// <summary>
    /// Dictionary 对象池，用于减少 GC 开销
    /// 线程不安全，仅适用于单线程环境（如 Unity 主线程）；战斗服多线程下按线程各持一份，并发约束见 BattleMap.BattleMaps
    /// </summary>
    public static class DictionaryPool<TKey, TValue> where TKey : notnull
    {
#if SERVER
        [System.ThreadStatic] private static Stack<Dictionary<TKey, TValue>> _threadPool;
        private static Stack<Dictionary<TKey, TValue>> _pool => _threadPool ??= new Stack<Dictionary<TKey, TValue>>();
#else
        private static readonly Stack<Dictionary<TKey, TValue>> _pool = new Stack<Dictionary<TKey, TValue>>();
#endif
        private static readonly int _maxPoolSize = 100; // 最大池容量，防止内存无限增长

        /// <summary>
        /// 从池中获取一个 Dictionary，如果池为空则创建新的
        /// </summary>
        public static Dictionary<TKey, TValue> Get()
        {
            if (_pool.Count > 0)
            {
                return _pool.Pop();
            }
            return new Dictionary<TKey, TValue>();
        }

        /// <summary>
        /// 将 Dictionary 归还到池中，会自动清空内容
        /// </summary>
        public static void Release(Dictionary<TKey, TValue> dict)
        {
            if (dict == null)
                return;

            dict.Clear();

            // 限制池的大小，避免占用过多内存
            if (_pool.Count < _maxPoolSize)
            {
                _pool.Push(dict);
            }
        }

        /// <summary>
        /// 清空对象池
        /// </summary>
        public static void Clear()
        {
            _pool.Clear();
        }

        /// <summary>
        /// 获取当前池中的对象数量
        /// </summary>
        public static int PoolCount => _pool.Count;
    }
}
