using System;
using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    public interface IScheduledTask
    {
        void Execute(long expireTime);
    }

    // 包装器：将 任务 和 时间 视为一个整体
    public struct TaskWrapper : IEquatable<TaskWrapper>
    {
        public IScheduledTask Task; // 实际任务实例
        public long ExecuteTime;    // 期望的执行时间戳

        public bool Equals(TaskWrapper other)
        {
            // 只有当 任务内容一致 且 执行时间一致 时，才认为是同一个元素
            return ExecuteTime == other.ExecuteTime && Task.Equals(other.Task);
        }

        public override bool Equals(object obj)
        {
            return obj is TaskWrapper other && Equals(other);
        }

        public override int GetHashCode()
        {
            // 哈希值结合两者
            return HashCode.Combine(Task, ExecuteTime);
        }

        // 方便调试
        public override string ToString() => $"[{ExecuteTime}] {Task}";
    }

    /// <summary>
    /// 复合优先级：先按 ExecuteTime 排序，时间相同则按 Sequence 排序，保证同优先级 FIFO
    /// </summary>
    public readonly struct TaskPriority : IComparable<TaskPriority>, IEquatable<TaskPriority>
    {
        public readonly long ExecuteTime; // 期望执行的时间戳
        public readonly long Sequence;    // 入队的全局序号，单调递增

        public TaskPriority(long executeTime, long sequence)
        {
            ExecuteTime = executeTime;
            Sequence = sequence;
        }

        public int CompareTo(TaskPriority other)
        {
            // 先按时间戳比较，时间相同再按入队顺序比较
            int cmp = ExecuteTime.CompareTo(other.ExecuteTime);
            return cmp != 0 ? cmp : Sequence.CompareTo(other.Sequence);
        }

        public bool Equals(TaskPriority other) => ExecuteTime == other.ExecuteTime && Sequence == other.Sequence;

        public override bool Equals(object obj) => obj is TaskPriority other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(ExecuteTime, Sequence);

        public override string ToString() => $"({ExecuteTime},#{Sequence})";
    }

    /// <example>
    /// <code>
    /// // Struct 必须正确实现 IEquatable
    /// public struct MyMsg : IScheduledTask, IEquatable<MyMsg>
    /// {
    ///     public string Msg;
    ///     public void Execute() => Console.WriteLine(Msg);
    ///     public bool Equals(MyMsg other) => Msg == other.Msg;
    ///     public override bool Equals(object obj) => obj is MyMsg o && Equals(o);
    ///     public override int GetHashCode() => Msg.GetHashCode();
    /// }
    /// class Program
    /// {
    ///     static void Main(string[] args)
    ///     {
    ///         var scheduler = new TaskScheduler();
    ///         scheduler.Update(0);
    ///
    ///         var msg = new MyMsg { Msg = "Fireball" };
    ///
    ///         Console.WriteLine("--- 1. 添加任务 ---");
    ///         
    ///         // 添加 A: 500ms
    ///         scheduler.Schedule(msg, 500);
    ///         
    ///         // 添加 B: 800ms (虽然 Task 内容一样，但时间不同，Wrapper 不同 -> 允许共存)
    ///         scheduler.Schedule(msg, 800);
    ///         
    ///         // 添加 C: 500ms (完全一样 -> 重复添加，会被队列忽略)
    ///         scheduler.Schedule(msg, 500);
    ///
    ///         Console.WriteLine("已添加 (Fireball, 500) 和 (Fireball, 800)");
    ///
    ///         Console.WriteLine("\n--- 2. 取消测试 ---");
    ///         
    ///         // 尝试取消 (Fireball, 999) -> 失败，不存在
    ///         bool removed = scheduler.Cancel(msg, 999); 
    ///         Console.WriteLine($"取消 (Fireball, 999): {removed}"); // False
    ///
    ///         // 尝试取消 (Fireball, 500) -> 成功
    ///         removed = scheduler.Cancel(msg, 500);
    ///         Console.WriteLine($"取消 (Fireball, 500): {removed}"); // True
    ///
    ///         Console.WriteLine("\n--- 3. 执行 ---");
    ///         scheduler.Update(1000);
    ///         
    ///         // 预期输出：
    ///         // 只会打印一次 "Fireball" (来自那个 800ms 的任务)
    ///         // 500ms 的被取消了
    ///     }
    /// }
    /// </code>
    /// </example>
    public class TaskScheduler
    {
        // 使用 (时间戳, 入队序号) 组合作为优先级，保证同时刻任务按 FIFO 顺序执行
        private readonly ItemIndexedPriorityQueue<TaskWrapper, TaskPriority> _queue = new();

        // 全局递增的入队序号，作为同时刻任务的次级排序键
        private long _nextSequence = 0;

        // 记录当前帧的时间 (由 Update 更新)
        private long _lastProcessedTime = -1;

        // --- 死循环检测 ---
        // Key: TaskWrapper -> Value: 执行次数
        private readonly Dictionary<TaskWrapper, int> _executionCounts = new();
        private const int LoopThreshold = 5; // 同一帧、同一任务允许执行的最大次数

        /// <summary>
        /// 每一帧调用
        /// </summary>
        /// <param name="currentTime">当前绝对时间</param>
        public void Update(long currentTime)
        {
            _executionCounts.Clear(); // 每帧开始清空计数，防止误伤下一帧的合法逻辑

            while (_queue.Count > 0)
            {
                _queue.TryPeek(out TaskWrapper wrapper, out TaskPriority priority);

                long nextRunTime = priority.ExecuteTime;
                if (nextRunTime > currentTime) break;

                _lastProcessedTime = nextRunTime;

                _queue.Dequeue();

                int count = _executionCounts.GetValueOrDefault(wrapper, 0);
                count++;
                _executionCounts[wrapper] = count;

                // 阈值判断
                if (count > LoopThreshold)
                {
                    LogAdapter.Error($"Detected infinite loop task: {wrapper.Task.GetType().Name} at {wrapper.ExecuteTime}");
                    return;
                }

                try
                {
                    wrapper.Task.Execute(nextRunTime);
                }
                catch (Exception ex)
                {
                    LogAdapter.Error($"Execute task error: {ex.Message}, {ex.StackTrace}");
                }
            }

            _lastProcessedTime = currentTime;
        }

        public void Schedule<T>(T task, long executeTime) where T : struct, IScheduledTask
        {
            if (executeTime <= _lastProcessedTime)
            {
                try
                {
                    task.Execute(executeTime);
                }
                catch (Exception ex)
                {
                    LogAdapter.Error($"Execute task error: {ex.Message}");
                }

                return;
            }

            // 构造 Wrapper (包含时间)
            var wrapper = new TaskWrapper
            {
                Task = task,
                ExecuteTime = executeTime
            };

            // 入队
            // 如果 (Task + Time) 完全一致，Queue 会忽略这次添加（天然去重）
            // 如果 (Task + 不同Time)，Queue 会视为新元素添加
            // 同时刻的不同任务，靠 Sequence 保证 FIFO 顺序
            _queue.Enqueue(wrapper, new TaskPriority(executeTime, _nextSequence++));
        }

        /// <summary>
        /// 取消任务
        /// </summary>
        public bool Cancel<T>(T task, long executeTime) where T : struct, IScheduledTask
        {
            // 构造一个同样的 Wrapper 进行查找删除
            var searchKey = new TaskWrapper
            {
                Task = task,
                ExecuteTime = executeTime
            };

            // 物理删除 O(logN)
            return _queue.Remove(searchKey);
        }

        /// <summary>
        /// 瞬间结算所有任务，带死循环检测
        /// </summary>
        /// <param name="loopThreshold">单个任务允许的最大重复次数</param>
        public void RunAllPendingTasks(int loopThreshold = 5)
        {
            // 记录器：[TaskWrapper] -> [出现次数]
            var loopDetector = new Dictionary<TaskWrapper, int>();

            while (_queue.Count > 0)
            {
                // 获取队头任务信息
                var (taskWrapper, priority) = _queue.Dequeue();
                long executeTime = priority.ExecuteTime;

                // 检测循环
                loopDetector.TryAdd(taskWrapper, 0);
                loopDetector[taskWrapper]++;

                if (loopDetector[taskWrapper] > loopThreshold)
                {
                    // 判定为死循环！
                    LogAdapter.Error($"Detected infinite loop task: {taskWrapper.Task.GetType().Name} at {executeTime}");

                    // 策略：抛出异常打断，或者直接跳过该任务防止卡死
                    // throw new InvalidOperationException("Detected infinite loop task.");
                    continue; // 这里选择跳过执行，保护程序不卡死
                }

                // 执行任务
                try
                {
                    taskWrapper.Task.Execute(executeTime);
                }
                catch (Exception ex)
                {
                    LogAdapter.Error($"Execute task error: {ex.Message}");
                }
            }
        }
    }
}