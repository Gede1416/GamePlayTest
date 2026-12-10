using System;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace DotsBattle
{
    sealed class GpuBodyContacts : IDisposable
    {
        static readonly ProfilerMarker solveMarker = new ProfilerMarker("DotsBattle.GpuBodyContacts.Solve");
        static readonly ProfilerMarker readbackMarker = new ProfilerMarker("DotsBattle.GpuBodyContacts.Readback");
        readonly ComputeShader shader;
        readonly int kernel;
        readonly int groupWidth;
        ComputeBuffer shapes, current, next;
        float4[] shapeData, stateData;

        internal GpuBodyContacts(ComputeShader shader)
        {
            this.shader = shader;
            kernel = shader.FindKernel("SolveContacts");
            shader.GetKernelThreadGroupSizes(kernel, out uint width, out _, out _);
            groupWidth = (int)width;
        }

        internal void Solve(NativeArray<TargetPose> bodies, ComponentLookup<Position> positions,
            ComponentLookup<BodyMotion> motions)
        {
            using var sample = solveMarker.Auto();
            int count = bodies.Length;
            EnsureCapacity(count);
            for (int i = 0; i < count; i++)
            {
                var body = bodies[i];
                shapeData[i] = new float4(body.Forward, body.Alive ? body.Body.HalfSize : new float2(-1));
                stateData[i] = new float4(body.Position, body.Motion.LinearVelocity);
            }
            shapes.SetData(shapeData, 0, 0, count);
            current.SetData(stateData, 0, 0, count);
            shader.SetInt("_Count", count);
            shader.SetBuffer(kernel, "_Shapes", shapes);
            for (int pass = 0; pass < 6; pass++)
            {
                shader.SetBuffer(kernel, "_Input", current);
                shader.SetBuffer(kernel, "_Output", next);
                shader.Dispatch(kernel, (count + groupWidth - 1) / groupWidth, 1, 1);
                (current, next) = (next, current);
            }

            // 同一步内的弹丸必须看到最终位置，只在最后一轮读回。
            using (readbackMarker.Auto())
                current.GetData(stateData, 0, 0, count);
            for (int i = 0; i < count; i++)
            {
                var body = bodies[i];
                if (!body.Alive) continue;
                body.Position = stateData[i].xy;
                body.Motion.LinearVelocity = stateData[i].zw;
                bodies[i] = body;
                positions[body.Entity] = new Position { Value = body.Position };
                motions[body.Entity] = body.Motion;
            }
        }

        public void Dispose()
        {
            shapes?.Release();
            current?.Release();
            next?.Release();
        }

        void EnsureCapacity(int count)
        {
            if (stateData != null && stateData.Length >= count) return;
            Dispose();
            shapeData = new float4[count];
            stateData = new float4[count];
            shapes = new ComputeBuffer(count, 16);
            current = new ComputeBuffer(count, 16);
            next = new ComputeBuffer(count, 16);
        }
    }
}
