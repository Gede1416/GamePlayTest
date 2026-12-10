using System.Collections.Generic;
using UnityEngine;

namespace BoidsComparison
{
    public sealed class CpuBoidsDemo : MonoBehaviour
    {
        [SerializeField, Min(1), Tooltip("重新启用场景组件后生效")] int count = 400;
        [SerializeField] Material boidMaterial;
        [SerializeField, Range(0, 6), Tooltip("远离过近的邻居")] float separationWeight = 3f;
        [SerializeField, Range(0, 6), Tooltip("朝邻居的平均速度转向")] float alignmentWeight = 1f;
        [SerializeField, Range(0, 6), Tooltip("朝附近邻居的中心转向")] float cohesionWeight = 0.8f;

        [SerializeField, Tooltip("勾选使用分区查询，取消勾选使用全量扫描")] bool useSpatialGrid = true;
        [SerializeField, Min(1), Tooltip("横向分区数，重新启用后生效")] int mv = 10;
        [SerializeField, Min(1), Tooltip("纵向分区数，重新启用后生效")] int nv = 10;
        [UnityEngine.Serialization.FormerlySerializedAs("关心区域范围")]
        [SerializeField, Min(1), Tooltip("查询层数，含自身区域；至少覆盖邻居半径")] int searchLayers = 3;

        const float WorldSize = 18f;
        const float HalfWorld = WorldSize / 2f;
        const float NeighborRadius = 2.5f;

        BoidSample[] current;
        BoidSample[] next;
        BoidDisplay display;
        List<int>[,] regions;
        int columns, rows;

        void OnEnable()
        {
            columns = Mathf.Max(1, mv);
            rows = Mathf.Max(1, nv);
            regions = null;
            current = BoidSample.Create(count);
            next = new BoidSample[count];
            display = new BoidDisplay(count, boidMaterial);
            for (int i = 0; i < count; i++)
                display.Set(i, current[i].position, current[i].velocity);
        }

        void FixedUpdate()
        {
            int radiusX = 0, radiusY = 0;
            if (useSpatialGrid)
            {
                RebuildRegions();
                radiusX = SearchRadius(columns);
                radiusY = SearchRadius(rows);
            }
            for (int i = 0; i < current.Length; i++)
            {
                next[i] = Step(i, Time.fixedDeltaTime, radiusX, radiusY);
                display.Set(i, next[i].position, next[i].velocity);
            }
            (current, next) = (next, current);
        }

        void LateUpdate() => display.Draw();

        void OnDisable() => display.Release();

        void RebuildRegions()
        {
            if (regions == null)
            {
                regions = new List<int>[columns, rows];
                for (int x = 0; x < columns; x++)
                    for (int y = 0; y < rows; y++)
                        regions[x, y] = new List<int>();
            }
            else
            {
                foreach (var region in regions)
                    region.Clear();
            }
            for (int i = 0; i < current.Length; i++)
            {
                var cell = CellOf(current[i].position);
                regions[cell.x, cell.y].Add(i);
            }
        }

        Vector2Int CellOf(Vector2 position) => new Vector2Int(
            Mathf.Clamp(Mathf.FloorToInt((position.x + HalfWorld) * columns / WorldSize), 0, columns - 1),
            Mathf.Clamp(Mathf.FloorToInt((position.y + HalfWorld) * rows / WorldSize), 0, rows - 1));

        int SearchRadius(int cells) => Mathf.Clamp(Mathf.Max(searchLayers - 1,
            Mathf.CeilToInt(NeighborRadius * cells / WorldSize)), 0, cells / 2);

        BoidSample Step(int index, float dt, int radiusX, int radiusY)
        {
            BoidSample self = current[index];
            Vector2 separation = Vector2.zero, velocitySum = Vector2.zero, offsetSum = Vector2.zero;
            int neighbors = 0;
            if (useSpatialGrid)
            {
                var cell = CellOf(self.position);
                // 地图首尾相接；每个轴最多走一圈，避免小网格重复计入同一邻居。
                int startX = cell.x - radiusX + columns;
                int startY = cell.y - radiusY + rows;
                int width = Mathf.Min(columns, 2 * radiusX + 1);
                int height = Mathf.Min(rows, 2 * radiusY + 1);
                for (int x = 0; x < width; x++)
                {
                    int column = (startX + x) % columns;
                    for (int y = 0; y < height; y++)
                    {
                        var region = regions[column, (startY + y) % rows];
                        foreach (int i in region)
                            Accumulate(i);
                    }
                }
            }
            else
            {
                for (int i = 0; i < current.Length; i++)
                    Accumulate(i);
            }

            if (neighbors > 0)
            {
                Vector2 alignment = velocitySum / neighbors - self.velocity;
                Vector2 cohesion = offsetSum / neighbors;
                Vector2 v = self.velocity + dt * (separation * separationWeight
                    + alignment * alignmentWeight + cohesion * cohesionWeight);
                if (v.sqrMagnitude > 1.17549435e-38f)
                    self.velocity = v * (2.5f / Mathf.Sqrt(v.sqrMagnitude));
            }
            self.position += self.velocity * dt;
            self.position.x -= WorldSize * Mathf.Floor(self.position.x / WorldSize + 0.5f);
            self.position.y -= WorldSize * Mathf.Floor(self.position.y / WorldSize + 0.5f);
            return self;

            void Accumulate(int i)
            {
                if (i == index) return;
                Vector2 offset = current[i].position - self.position;
                if (offset.x > HalfWorld) offset.x -= WorldSize;
                if (offset.x < -HalfWorld) offset.x += WorldSize;
                if (offset.y > HalfWorld) offset.y -= WorldSize;
                if (offset.y < -HalfWorld) offset.y += WorldSize;
                float distanceSq = offset.sqrMagnitude;
                if (distanceSq > NeighborRadius * NeighborRadius) return;
                if (distanceSq < 1f) separation -= offset / Mathf.Max(distanceSq, 0.01f);
                velocitySum += current[i].velocity;
                offsetSum += offset;
                neighbors++;
            }
        }
    }
}
