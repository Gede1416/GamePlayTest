using System;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace NeoHookean
{
    sealed class GpuSoftBody : IDisposable
    {
        // 对应计算着色器中的两个结构，按 16 字节对齐。
        struct Element
        {
            internal int4 Nodes;
            internal float4 Inv0, Inv1, Inv2;
        }

        struct Motion
        {
            internal float4 RestMass, Velocity, Grip;
        }

        const int Threads = 64;
        readonly ComputeShader shader;
        readonly float maxStep;
        readonly int accumulate, integrate;
        readonly GraphicsBuffer elements, forces, starts, links, motion;
        readonly Vector4[] positions;
        float time;
        bool captureGrip;
        internal GraphicsBuffer Points { get; }

        internal GpuSoftBody(ComputeShader source, Specimen specimen, DynamicBuffer<Node> nodes, DynamicBuffer<Tetrahedron> tets)
        {
            maxStep = specimen.MaxStep;
            shader = UnityEngine.Object.Instantiate(source);
            accumulate = shader.FindKernel("Accumulate");
            integrate = shader.FindKernel("Integrate");
            positions = new Vector4[nodes.Length];
            var states = new Motion[nodes.Length];
            for (int i = 0; i < nodes.Length; i++)
            {
                Node n = nodes[i];
                positions[i] = new float4(n.Position, n.Rest.x / specimen.Size.x);
                states[i].RestMass = new float4(n.Rest, n.Mass);
                states[i].Velocity = new float4(n.Velocity, 0f);
                states[i].Grip = new float4(n.GripOrigin, 0f);
            }

            // 将每个节点相邻的单元角编号连续存放，积分时一个线程只写自己的节点。
            var data = new Element[tets.Length];
            var offsets = new int[nodes.Length + 1];
            for (int i = 0; i < tets.Length; i++)
            {
                Tetrahedron tet = tets[i];
                data[i] = new Element
                {
                    Nodes = tet.Nodes,
                    Inv0 = new float4(tet.RestInverse.c0, tet.Volume),
                    Inv1 = new float4(tet.RestInverse.c1, 0f),
                    Inv2 = new float4(tet.RestInverse.c2, 0f)
                };
                for (int c = 0; c < 4; c++) offsets[tet.Nodes[c] + 1]++;
            }
            for (int i = 1; i < offsets.Length; i++) offsets[i] += offsets[i - 1];
            var cursor = (int[])offsets.Clone();
            var corners = new int[tets.Length * 4];
            for (int i = 0; i < data.Length; i++)
            for (int c = 0; c < 4; c++)
                corners[cursor[data[i].Nodes[c]]++] = i * 4 + c;

            Points = Upload(positions);
            motion = Upload(states);
            elements = Upload(data);
            starts = Upload(offsets);
            links = Upload(corners);
            forces = new GraphicsBuffer(GraphicsBuffer.Target.Structured, corners.Length, 16);
            shader.SetInt("_NodeCount", nodes.Length);
            shader.SetInt("_TetCount", tets.Length);
            shader.SetFloat("_Length", specimen.Size.x);
            shader.SetFloat("_Ramp", LoadCycle.Ramp);
            shader.SetFloat("_Release", LoadCycle.Release);
            shader.SetBuffer(accumulate, "_Elements", elements);
            shader.SetBuffer(accumulate, "_Points", Points);
            shader.SetBuffer(accumulate, "_Forces", forces);
            shader.SetBuffer(integrate, "_Points", Points);
            shader.SetBuffer(integrate, "_Forces", forces);
            shader.SetBuffer(integrate, "_Motion", motion);
            shader.SetBuffer(integrate, "_Starts", starts);
            shader.SetBuffer(integrate, "_Links", links);
        }

        internal float Step(float deltaTime, LoadInput input, float stretch, float maxDragForce)
        {
            int count = Mathf.CeilToInt(deltaTime / maxStep);
            float dt = deltaTime / count;
            shader.SetFloat("_Dt", dt);
            shader.SetFloat("_Stretch", stretch);
            shader.SetFloat("_MaxDragForce", maxDragForce);
            shader.SetBool("_Manual", input.Manual);
            shader.SetVector("_Gravity", (Vector3)input.Gravity);
            shader.SetVector("_Offset", (Vector3)input.Offset);
            shader.SetVector("_Selected", (float4)input.Selected);
            for (int i = 0; i < count; i++)
            {
                time = input.Manual ? 0f : time + dt;
                if (time >= LoadCycle.Period) time -= LoadCycle.Period;
                shader.SetFloat("_Cycle", time);
                shader.SetBool("_Capture", captureGrip && i == 0);
                shader.Dispatch(accumulate, (elements.count + Threads - 1) / Threads, 1, 1);
                shader.Dispatch(integrate, (Points.count + Threads - 1) / Threads, 1, 1);
            }
            captureGrip = false;
            return time;
        }

        // 只有按下鼠标时回读一次，拖动中由 GPU 记住起点并计算拉力。
        internal void ReadSurface(int[] surfaceNodes, Vector3[] vertices)
        {
            Points.GetData(positions);
            for (int i = 0; i < vertices.Length; i++) vertices[i] = positions[surfaceNodes[i]];
            captureGrip = true;
        }

        public void Dispose()
        {
            Points.Dispose();
            motion.Dispose();
            elements.Dispose();
            starts.Dispose();
            links.Dispose();
            forces.Dispose();
            UnityEngine.Object.Destroy(shader);
        }

        static GraphicsBuffer Upload<T>(T[] data) where T : unmanaged
        {
            var buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, data.Length, UnsafeUtility.SizeOf<T>());
            buffer.SetData(data);
            return buffer;
        }
    }
}
