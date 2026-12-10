using System;
using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;

namespace FlowFieldTest
{
    public sealed class FlowFieldDemo : MonoBehaviour
    {
        [SerializeField] private ComputeShader fieldShader;
        [SerializeField] private Shader boardShader;

        private enum Mode { Swarm, Dynamic, Groups }
        private static readonly string[] Modes = { "1  Swarm scale", "2  Dynamic target", "3  Target groups" };
        private static readonly int[] Counts = { 100, 1000, 5000, 10000, 12000 };
        private static readonly int[] GroupCounts = { 1, 2, 4, 8, 16 };
        private static readonly ProfilerMarker PlanMarker = new ProfilerMarker("FlowField.CPU.Plan");
        private static readonly ProfilerMarker SubmitMarker = new ProfilerMarker("FlowField.CPU.Submit");
        private static readonly ProfilerMarker MoveMarker = new ProfilerMarker("FlowField.Agents.ChooseStep");
        private readonly FlowGrid grid = new FlowGrid();
        private readonly float[] frameWindow = new float[120];
        private readonly Stopwatch timer = new Stopwatch();

        private Mode mode;
        private int scale = 1, groupIndex;
        private bool useAStar, useGpu = true, moving = true, fast, gateClosed;
        private int[] cells, nextCells, goals, fields, cursors;
        private int[][] paths;
        private Vector2[] offsets;
        private FlowBoard board;
        private GpuFlowFields gpu;
        private Camera view;
        private float stepFraction, targetPhase, targetRow, p95;
        private int version, submittedVersion, appliedVersion, steeringVersion;
        private int resetFrame, changeFrame, submittedChangeFrame, appliedChangeFrame, latency, sampleCount;
        private bool gpuFailed;
        private double planMs;
        private bool AStar => mode == Mode.Swarm && useAStar;
        private bool GpuAvailable => fieldShader && SystemInfo.supportsComputeShaders && SystemInfo.supportsAsyncGPUReadback;
        private bool GPU => gpu != null;
        private int GroupCount => mode == Mode.Groups ? GroupCounts[groupIndex] : 1;

        private void OnEnable()
        {
            view = Camera.main;
            ResetExperiment();
        }

        private void Update()
        {
            // 留出 HUD 的屏幕空间；宽屏和窄屏都显示完整地图。
            float height = Mathf.Max(.25f, 1f - 164f / Screen.height);
            view.rect = new Rect(0, 0, 1, height);
            view.orthographicSize = 17f / Mathf.Min(1f, view.aspect);

            if (mode == Mode.Dynamic && moving)
            {
                targetPhase += fast ? 1f : Time.deltaTime * 4f;
                targetRow = 2f + Mathf.PingPong(targetPhase, 27f);
                int target = 29 + Mathf.RoundToInt(targetRow) * FlowGrid.Size;
                if (goals[0] != target)
                {
                    goals[0] = target;
                    MarkChanged();
                }
            }
            UpdatePlans();
            if (appliedVersion != 0)
            {
                stepFraction += Time.deltaTime * 5f;
                while (stepFraction >= 1f)
                {
                    stepFraction -= 1f;
                    ChooseSteps();
                }
            }
            DrawBoard();
            // 跳过初始化与首个规划帧，仅统计运行稳定后的实际帧间隔。
            if (Time.frameCount > resetFrame + 2 && appliedVersion != 0)
            {
                frameWindow[sampleCount++] = Time.unscaledDeltaTime * 1000f;
                if (sampleCount == frameWindow.Length)
                {
                    Array.Sort(frameWindow);
                    p95 = frameWindow[113];
                    sampleCount = 0;
                }
            }
        }

        private void OnDisable()
        {
            gpu?.Dispose();
            gpu = null;
            board?.Dispose();
            board = null;
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(8, 4, Mathf.Min(840, Screen.width - 16), 158), GUI.skin.box);
            int selected = GUILayout.Toolbar((int)mode, Modes);
            if (selected != (int)mode)
            {
                mode = (Mode)selected;
                ResetExperiment();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Agents   " + cells.Length)) { scale = (scale + 1) % Counts.Length; ResetExperiment(); }
            if (mode == Mode.Swarm && GUILayout.Button(AStar ? "Planner   A*" : "Planner   CPU field"))
            {
                useAStar = !useAStar;
                ResetExperiment();
            }
            if (mode != Mode.Swarm && GpuAvailable && GUILayout.Button(GPU ? "Build   GPU" : "Build   CPU"))
            {
                useGpu = !GPU;
                ResetExperiment();
            }
            if (mode == Mode.Groups && GUILayout.Button("Goals   " + GroupCount))
            {
                groupIndex = (groupIndex + 1) % GroupCounts.Length;
                ResetExperiment();
            }
            if (mode == Mode.Dynamic)
            {
                if (GUILayout.Button(moving ? "Pause target" : "Move target")) moving = !moving;
                if (GUILayout.Button(fast ? "Rate   cell/frame" : "Rate   4 cells/s")) fast = !fast;
                if (GUILayout.Button(gateClosed ? "Open gate" : "Close gate"))
                {
                    gateClosed = !gateClosed;
                    grid.SetGate(gateClosed);
                    board.SetGate(gateClosed);
                    MarkChanged();
                }
            }
            if (GUILayout.Button("Replay")) ResetExperiment();
            GUILayout.EndHorizontal();
            string storage = AStar ? "individual paths" : $"field data: CPU {fields.Length / 256} KiB  /  GPU {(GPU ? fields.Length / 256 : 0)} KiB";
            GUILayout.Label($"{(GPU ? "CPU submit" : "CPU plan")}  {planMs:F3} ms     |     {storage}     |     frame P95 (120): {(p95 > 0 ? p95.ToString("F2") + " ms" : "sampling")}");
            GUILayout.Label($"Target/map revision {version}    field ready {appliedVersion}    steering {steeringVersion}    |    change to collective steering: {(steeringVersion == 0 ? "pending" : latency + " frames")}");
            if (mode != Mode.Swarm)
                GUILayout.Label(gpuFailed ? "GPU readback failed. Using CPU." : GPU ? "GPU Profiler > FlowField.GPU.Build   |   includes a separate asynchronous readback before steering" :
                    GpuAvailable ? "CPU reverse BFS" : "CPU reverse BFS   |   compute or asynchronous GPU readback unavailable");
            GUILayout.EndArea();
        }

        private void ResetExperiment()
        {
            gpu?.Dispose();
            gpu = null;
            board?.Dispose();
            gateClosed = false;
            grid.SetGate(false);
            int count = Counts[scale];
            goals = new int[GroupCount];
            for (int g = 0; g < goals.Length; g++)
                goals[g] = 29 + (goals.Length == 1 ? 16 : 1 + g * 30 / (goals.Length - 1)) * FlowGrid.Size;
            targetPhase = 14;
            targetRow = 16;
            cells = new int[count];
            nextCells = new int[count];
            offsets = new Vector2[count];
            var random = new System.Random(734);
            for (int i = 0; i < count; i++)
            {
                cells[i] = nextCells[i] = random.Next(0, 7) + random.Next(FlowGrid.Size) * FlowGrid.Size;
                offsets[i] = new Vector2((float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f) * .75f;
            }
            paths = AStar ? new int[count][] : null;
            cursors = AStar ? new int[count] : null;
            fields = AStar ? null : new int[goals.Length * FlowGrid.Cells];
            if (mode != Mode.Swarm && useGpu && GpuAvailable)
                gpu = new GpuFlowFields(fieldShader, goals.Length);
            board = new FlowBoard(boardShader, grid, count, goals.Length);
            board.SetGate(false);
            version = submittedVersion = appliedVersion = steeringVersion = 0;
            sampleCount = 0;
            planMs = p95 = 0;
            stepFraction = 1;
            gpuFailed = false;
            resetFrame = Time.frameCount;
            MarkChanged();
        }

        private void MarkChanged()
        {
            version++;
            changeFrame = Time.frameCount;
        }

        private void UpdatePlans()
        {
            if (GPU && gpu.TryReceive(fields, out bool failed))
            {
                if (failed)
                {
                    gpu.Dispose();
                    gpu = null;
                    gpuFailed = true;
                    submittedVersion = 0;
                }
                else
                {
                    appliedVersion = submittedVersion;
                    appliedChangeFrame = submittedChangeFrame;
                }
            }
            if (submittedVersion == version || (GPU && gpu.Pending)) return;
            submittedVersion = version;
            submittedChangeFrame = changeFrame;
            timer.Restart();
            if (GPU)
            {
                using (SubmitMarker.Auto()) gpu.Submit(grid.Walls, goals);
            }
            else
            {
                using (PlanMarker.Auto())
                {
                    if (AStar)
                    {
                        var planner = new GridAStar(grid);
                        for (int i = 0; i < cells.Length; i++) paths[i] = planner.Find(cells[i], goals[0]);
                    }
                    else
                    {
                        for (int g = 0; g < goals.Length; g++)
                            grid.BuildField(goals[g], fields, g * FlowGrid.Cells);
                    }
                }
                appliedVersion = version;
                appliedChangeFrame = changeFrame;
            }
            timer.Stop();
            planMs = timer.Elapsed.TotalMilliseconds;
        }

        private void ChooseSteps()
        {
            using (MoveMarker.Auto())
            {
                for (int i = 0; i < cells.Length; i++)
                {
                    int cell = nextCells[i];
                    cells[i] = cell;
                    if (AStar)
                        nextCells[i] = cursors[i] < paths[i].Length ? paths[i][cursors[i]++] : cell;
                    else
                        nextCells[i] = grid.Descend(cell, fields, (i % goals.Length) * FlowGrid.Cells);
                }
            }
            if (steeringVersion != appliedVersion)
            {
                steeringVersion = appliedVersion;
                latency = Time.frameCount - appliedChangeFrame;
            }
        }

        private void DrawBoard()
        {
            for (int i = 0; i < cells.Length; i++)
            {
                int a = cells[i], b = nextCells[i];
                float x = Mathf.Lerp(a % FlowGrid.Size, b % FlowGrid.Size, stepFraction);
                float z = Mathf.Lerp(a / FlowGrid.Size, b / FlowGrid.Size, stepFraction);
                board.SetQuad(i, x + offsets[i].x, z + offsets[i].y, .095f, .1f);
            }
            for (int g = 0; g < goals.Length; g++)
                board.SetQuad(cells.Length + g, goals[g] % FlowGrid.Size,
                    mode == Mode.Dynamic ? targetRow : goals[g] / FlowGrid.Size, .46f, .2f);
            board.Draw();
        }
    }
}
