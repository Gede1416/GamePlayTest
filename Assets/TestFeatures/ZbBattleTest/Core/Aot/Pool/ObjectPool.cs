using System;
using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    /// <summary>
    /// 通用对象池，支持任意类型
    /// 线程不安全，仅适用于单线程环境（如 Unity 主线程）
    /// </summary>
    public class ObjectPool<T> where T : class
    {
        private readonly Stack<T> _pool;
        private readonly Func<T> _createFunc;
        private readonly Action<T> _onGet;
        private readonly Action<T> _onRelease;
        private readonly int _maxPoolSize;

        /// <summary>
        /// 创建对象池
        /// </summary>
        /// <param name="createFunc">创建新对象的工厂方法</param>
        /// <param name="onGet">从池中获取对象时的回调（可选）</param>
        /// <param name="onRelease">归还对象到池中时的回调（可选，用于重置对象状态）</param>
        /// <param name="maxPoolSize">最大池容量，防止内存无限增长</param>
        public ObjectPool(
            Func<T> createFunc,
            Action<T> onGet = null,
            Action<T> onRelease = null,
            int maxPoolSize = 100)
        {
            _pool = new Stack<T>();
            _createFunc = createFunc ?? throw new ArgumentNullException(nameof(createFunc));
            _onGet = onGet;
            _onRelease = onRelease;
            _maxPoolSize = maxPoolSize;
        }

        /// <summary>
        /// 从池中获取对象
        /// </summary>
        public T Get()
        {
            T obj;
            if (_pool.Count > 0)
            {
                obj = _pool.Pop();
            }
            else
            {
                obj = _createFunc();
            }

            _onGet?.Invoke(obj);
            return obj;
        }

        /// <summary>
        /// 归还对象到池中
        /// </summary>
        public void Release(T obj)
        {
            if (obj == null)
                return;

            _onRelease?.Invoke(obj);

            if (_pool.Count < _maxPoolSize)
            {
                _pool.Push(obj);
            }
        }

        /// <summary>
        /// 清空对象池
        /// </summary>
        public void Clear()
        {
            _pool.Clear();
        }

        /// <summary>
        /// 获取当前池中的对象数量
        /// </summary>
        public int PoolCount => _pool.Count;
    }
}
