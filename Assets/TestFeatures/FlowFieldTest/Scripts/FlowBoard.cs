using System;
using UnityEngine;

namespace FlowFieldTest
{
    // 所有模式共用同一批四边形；高度让目标标记在密集代理上方仍然可见。
    internal sealed class FlowBoard : IDisposable
    {
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly Vector3[] vertices;

        internal FlowBoard(Shader shader, FlowGrid grid, int agents, int groups)
        {
            int walls = 0;
            for (int i = 0; i < FlowGrid.Cells; i++)
                if (grid.Walls[i] != 0 || i == FlowGrid.Gate) walls++;
            int quads = agents + groups + walls;
            vertices = new Vector3[quads * 4];
            var colors = new Color32[vertices.Length];
            var indices = new int[quads * 6];
            for (int i = 0; i < quads; i++)
            {
                bool isWall = i >= agents + groups;
                int group = i < agents ? i % groups : i - agents;
                Color color = isWall ? new Color(.36f, .43f, .5f) :
                    Color.HSVToRGB(Mathf.Repeat(.48f + group * .618034f, 1f), .72f, i < agents ? .82f : 1f);
                for (int j = 0; j < 4; j++) colors[i * 4 + j] = color;
                int v = i * 4, k = i * 6;
                indices[k] = v;
                indices[k + 1] = indices[k + 4] = v + 1;
                indices[k + 2] = indices[k + 3] = v + 2;
                indices[k + 5] = v + 3;
            }
            int wallIndex = agents + groups;
            for (int i = 0; i < FlowGrid.Cells; i++)
                if (i != FlowGrid.Gate && grid.Walls[i] != 0)
                    SetQuad(wallIndex++, i % FlowGrid.Size, i / FlowGrid.Size, .49f, 0);
            // 最后一块是可开关的门。
            mesh = new Mesh { name = "Flow field board" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.triangles = indices;
            mesh.bounds = new Bounds(new Vector3(15.5f, 0, 15.5f), new Vector3(34, 3, 34));
            material = new Material(shader);
        }

        internal void SetGate(bool closed)
        {
            SetQuad(vertices.Length / 4 - 1, FlowGrid.Gate % FlowGrid.Size,
                FlowGrid.Gate / FlowGrid.Size, closed ? .49f : 0, 0);
        }

        internal void SetQuad(int index, float x, float z, float radius, float y)
        {
            int v = index * 4;
            vertices[v] = new Vector3(x - radius, y, z - radius);
            vertices[v + 1] = new Vector3(x + radius, y, z - radius);
            vertices[v + 2] = new Vector3(x - radius, y, z + radius);
            vertices[v + 3] = new Vector3(x + radius, y, z + radius);
        }

        internal void Draw()
        {
            mesh.SetVertices(vertices, 0, vertices.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0);
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(material);
        }
    }
}
