using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace NeoHookean
{
    sealed class Specimen
    {
        readonly int Columns, Height, Width, Row, Layer;
        readonly float Spacing;
        internal Vector3 Size { get; }
        internal float MaxStep { get; }

        internal Specimen(Vector3Int gridSize, float cellSize)
        {
            Columns = gridSize.x;
            Height = gridSize.y;
            Width = gridSize.z;
            Row = Columns + 1;
            Layer = Row * (Height + 1);
            Spacing = cellSize;
            Size = (Vector3)gridSize * cellSize;
            // 小格的节点质量随边长的三次方减小，拖动弹簧需要更短的积分步长。
            MaxStep = 0.0025f * math.pow(math.min(1f, cellSize / 0.25f), 1.5f);
        }

        internal Entity Create(EntityManager manager)
        {
            var body = manager.CreateEntity(typeof(LoadCycle), typeof(Node), typeof(Tetrahedron));
            manager.SetComponentData(body, new LoadCycle { Length = Size.x, MaxStep = MaxStep });
            var nodes = manager.GetBuffer<Node>(body);
            var elements = manager.GetBuffer<Tetrahedron>(body);
            nodes.ResizeUninitialized(Layer * (Width + 1));
            elements.EnsureCapacity(Columns * Height * Width * 6);

            for (int z = 0; z <= Width; z++)
            for (int y = 0; y <= Height; y++)
            for (int x = 0; x <= Columns; x++)
            {
                float3 rest = Spacing * new float3(x, y - Height / 2f, z - Width / 2f);
                nodes[x + y * Row + z * Layer] = new Node { Rest = rest, Position = rest };
            }

            // 沿每格的同一条体对角线切成六个四面体，相邻格共用面上的对角线。
            for (int z = 0; z < Width; z++)
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Columns; x++)
            {
                int a = x + y * Row + z * Layer;
                int d = a + 1 + Row + Layer;
                AddTet(a, a + 1, a + 1 + Row, d);
                AddTet(a, a + 1 + Row, a + Row, d);
                AddTet(a, a + Row, a + Row + Layer, d);
                AddTet(a, a + Row + Layer, a + Layer, d);
                AddTet(a, a + Layer, a + Layer + 1, d);
                AddTet(a, a + Layer + 1, a + 1, d);
            }
            return body;

            void AddTet(int a, int b, int c, int d)
            {
                float3 origin = nodes[a].Rest;
                var edges = new float3x3(nodes[b].Rest - origin, nodes[c].Rest - origin, nodes[d].Rest - origin);
                float volume = math.abs(math.determinant(edges)) / 6f;
                var ids = new int4(a, b, c, d);
                elements.Add(new Tetrahedron { Nodes = ids, RestInverse = math.inverse(edges), Volume = volume });
                // 密度取 1，单元质量均分给四个顶点。
                for (int i = 0; i < 4; i++) nodes.ElementAt(ids[i]).Mass += volume * 0.25f;
            }
        }

        // 六个面分别建顶点，保留棱边法线。渲染顶点只保存到物理节点的映射。
        internal int[] BuildSurface(Mesh mesh)
        {
            var indices = new List<int>();
            var uv = new List<Vector3>();
            var triangles = new List<int>();
            Face(0, Layer, Row, Width, Height);
            Face(Columns, Row, Layer, Height, Width);
            Face(0, 1, Layer, Columns, Width);
            Face(Height * Row, Layer, 1, Width, Columns);
            Face(0, Row, 1, Height, Columns);
            Face(Width * Layer, 1, Row, Columns, Height);
            mesh.vertices = new Vector3[indices.Count];
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            return indices.ToArray();

            void Face(int start, int du, int dv, int cols, int rows)
            {
                for (int v = 0; v <= rows; v++)
                for (int u = 0; u <= cols; u++)
                {
                    int i = indices.Count;
                    int node = start + du * u + dv * v;
                    indices.Add(node);
                    uv.Add(new Vector3(u, v, (node % Row) / (float)Columns));
                    if (v == rows || u == cols) continue;
                    int next = i + cols + 1;
                    triangles.Add(i);
                    triangles.Add(i + 1);
                    triangles.Add(next + 1);
                    triangles.Add(i);
                    triangles.Add(next + 1);
                    triangles.Add(next);
                }
            }
        }
    }
}
