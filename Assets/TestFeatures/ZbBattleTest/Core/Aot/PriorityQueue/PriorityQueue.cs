using System;
using System.Collections.Generic;
namespace ZbBattleTest.Core
{
    public class PriorityQueue<TElement, TPriority> where TPriority : IComparable<TPriority>
    {
        // 内部使用列表存储二叉堆（小顶堆）
        private List<(TElement Element, TPriority Priority)> _nodes = new List<(TElement, TPriority)>();

        public int Count => _nodes.Count;

        public void Enqueue(TElement element, TPriority priority)
        {
            _nodes.Add((element, priority));
            int childIndex = _nodes.Count - 1;

            // 向上堆化 (Up-Heap)
            while (childIndex > 0)
            {
                int parentIndex = (childIndex - 1) / 2;
                if (_nodes[childIndex].Priority.CompareTo(_nodes[parentIndex].Priority) >= 0)
                    break;

                Swap(childIndex, parentIndex);
                childIndex = parentIndex;
            }
        }

        public TElement Dequeue()
        {
            if (_nodes.Count == 0)
                throw new InvalidOperationException("Queue is empty.");

            TElement root = _nodes[0].Element;
            int lastIndex = _nodes.Count - 1;
            _nodes[0] = _nodes[lastIndex];
            _nodes.RemoveAt(lastIndex);

            if (_nodes.Count > 0)
            {
                int parentIndex = 0;
                // 向下堆化 (Down-Heap)
                while (true)
                {
                    int leftChild = parentIndex * 2 + 1;
                    int rightChild = parentIndex * 2 + 2;
                    if (leftChild >= _nodes.Count) break;

                    int smallestChild = leftChild;
                    if (rightChild < _nodes.Count && _nodes[rightChild].Priority.CompareTo(_nodes[leftChild].Priority) < 0)
                    {
                        smallestChild = rightChild;
                    }

                    if (_nodes[parentIndex].Priority.CompareTo(_nodes[smallestChild].Priority) <= 0)
                        break;

                    Swap(parentIndex, smallestChild);
                    parentIndex = smallestChild;
                }
            }

            return root;
        }

        private void Swap(int i, int j)
        {
            var temp = _nodes[i];
            _nodes[i] = _nodes[j];
            _nodes[j] = temp;
        }
    }
}