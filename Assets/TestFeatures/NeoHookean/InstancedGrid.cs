using System;
using Unity.Mathematics;
using UnityEngine;

namespace NeoHookean
{
    sealed class InstancedGrid : IDisposable
    {
        static readonly int SelectedCell = Shader.PropertyToID("_SelectedCell");
        readonly Mesh quad;
        readonly GraphicsBuffer cells;
        RenderParams renderParams;
        internal string Label { get; }

        internal InstancedGrid(Mesh surface, int[] triangles, int[] surfaceNodes, GraphicsBuffer points, Material material, int layer)
        {
            // 复用拾取的拓扑。每六个索引 (a,b,c,a,c,d) 对应一个实例。
            var corners = new int4[triangles.Length / 6];
            for (int i = 0; i < corners.Length; i++)
            {
                int t = i * 6;
                corners[i] = new int4(surfaceNodes[triangles[t]], surfaceNodes[triangles[t + 1]],
                    surfaceNodes[triangles[t + 2]], surfaceNodes[triangles[t + 5]]);
            }
            cells = new GraphicsBuffer(GraphicsBuffer.Target.Structured, corners.Length, 16);
            cells.SetData(corners);
            Label = $"GPU Instancing    /    {cells.count} quads";

            // 完整表面只用于取得初始拓扑。之后所有实例共用这四个顶点。
            quad = surface;
            quad.Clear(false);
            quad.name = "Neo-Hookean Grid Cell";
            quad.vertices = new[] { Vector3.zero, Vector3.right, new Vector3(1, 1, 0), Vector3.up };
            quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            material.enableInstancing = true;
            material.EnableKeyword("GRID_INSTANCED");
            material.SetBuffer("_Cells", cells);
            material.SetBuffer("_Points", points);
            renderParams = new RenderParams(material) { layer = layer };
        }

        internal void Draw(Transform owner, int selectedQuad, float diagonal)
        {
            // 给拉伸和下垂留出裁剪余量，避免为了求包围盒每帧回读节点。
            float radius = 2f * diagonal * math.cmax(math.abs((float3)owner.lossyScale));
            renderParams.worldBounds = new Bounds(owner.position, Vector3.one * (2f * radius));
            renderParams.material.SetMatrix("_GridToWorld", owner.localToWorldMatrix);
            renderParams.material.SetFloat(SelectedCell, selectedQuad < 0 ? -1 : selectedQuad / 6);
            Graphics.RenderMeshPrimitives(renderParams, quad, 0, cells.count);
        }

        public void Dispose()
        {
            cells.Dispose();
        }
    }
}
