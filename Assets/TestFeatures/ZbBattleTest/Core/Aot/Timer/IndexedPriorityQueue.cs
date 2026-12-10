using System;
using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    // TItem 必须实现 IEquatable 以保证字典性能
    public class ItemIndexedPriorityQueue<TItem, TPriority>
        where TPriority : IComparable<TPriority>
        where TItem : notnull
    {
        private struct Node
        {
            public TItem Item;
            public TPriority Priority;
        }

        private readonly List<Node> _heap = new List<Node>();

        // 用 Item 映射到 数组下标
        private readonly Dictionary<TItem, int> _itemToIndex = new Dictionary<TItem, int>();

        public int Count => _heap.Count;

        /// <summary>
        /// 入队 (如果 Item 已存在，则更新优先级 或 抛出异常)
        /// </summary>
        public void Enqueue(TItem item, TPriority priority)
        {
            // 如果任务已存在，抛出异常
            if (_itemToIndex.ContainsKey(item))
            {
                LogAdapter.Error("Item already exists in the priority queue:");
                // throw new InvalidOperationException("Item already exists in the priority queue");
                return;
            }

            // 新任务，正常入队
            var node = new Node { Item = item, Priority = priority };
            _heap.Add(node);
            int index = _heap.Count - 1;

            _itemToIndex[item] = index; // 记录索引

            HeapifyUp(index);
        }

        /// <summary>
        /// 出队
        /// </summary>
        public (TItem Item, TPriority Priority) Dequeue()
        {
            if (_heap.Count == 0) throw new InvalidOperationException("Queue is empty");

            var head = _heap[0];

            // 移除映射
            _itemToIndex.Remove(head.Item);

            // 移除堆顶
            RemoveAt(0);

            return (head.Item, head.Priority);
        }

        // 查看堆顶（不移除）
        public bool TryPeek(out TItem item, out TPriority priority)
        {
            if (_heap.Count > 0)
            {
                item = _heap[0].Item;
                priority = _heap[0].Priority;
                return true;
            }

            item = default;
            priority = default;
            return false;
        }

        /// <summary>
        /// 直接根据 Item 删除
        /// </summary>
        public bool Remove(TItem item)
        {
            if (!_itemToIndex.Remove(item, out int index))
            {
                return false;
            }

            RemoveAt(index);
            return true;
        }

        /// <summary>
        /// 判断任务是否存在
        /// </summary>
        public bool Contains(TItem item)
        {
            return _itemToIndex.ContainsKey(item);
        }

        private void RemoveAt(int index)
        {
            int lastIndex = _heap.Count - 1;
            if (index == lastIndex)
            {
                _heap.RemoveAt(lastIndex);
                return;
            }

            Swap(index, lastIndex);
            _itemToIndex.Remove(_heap[lastIndex].Item);
            _heap.RemoveAt(lastIndex);

            HeapifyUp(index);
            HeapifyDown(index);
        }

        private void Swap(int i, int j)
        {
            (_heap[i], _heap[j]) = (_heap[j], _heap[i]);

            // 关键：更新 Item 的索引映射
            _itemToIndex[_heap[i].Item] = i;
            _itemToIndex[_heap[j].Item] = j;
        }

        // 上浮操作
        private void HeapifyUp(int index)
        {
            while (index > 0)
            {
                int parentIndex = (index - 1) / 2;

                // 如果当前节点比父节点小，则交换（最小堆）
                if (_heap[index].Priority.CompareTo(_heap[parentIndex].Priority) < 0)
                {
                    Swap(index, parentIndex);
                    index = parentIndex;
                }
                else
                {
                    break;
                }
            }
        }

        // 下沉操作
        private void HeapifyDown(int index)
        {
            int lastIndex = _heap.Count - 1;
            while (true)
            {
                int leftChild = 2 * index + 1;
                int rightChild = 2 * index + 2;
                int smallest = index;

                if (leftChild <= lastIndex && _heap[leftChild].Priority.CompareTo(_heap[smallest].Priority) < 0)
                {
                    smallest = leftChild;
                }

                if (rightChild <= lastIndex && _heap[rightChild].Priority.CompareTo(_heap[smallest].Priority) < 0)
                {
                    smallest = rightChild;
                }

                if (smallest != index)
                {
                    Swap(index, smallest);
                    index = smallest;
                }
                else
                {
                    break;
                }
            }
        }
    }
}