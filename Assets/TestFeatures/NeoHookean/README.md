# 用 Unity DOTS 实现新胡克软体

一根长 4 的软体梁，左端固定，右端沿 X 轴拉长 35%，同时绕 X 轴扭转 120°。保持半秒后松开，观察它缩回、反向摆动，再逐渐稳定。自动演示每 6 秒重复一次。

**按 M 切换到手动模式**，按住鼠标左键拖动白色网格中的一小格。选中的四边形会变黄，松开后在重力和弹力作用下回摆。再按 M 恢复自动加载。空格暂停或继续。

**调整生成尺寸**。两个场景都在 `NeoHookeanDemo` 组件里设置。**Grid Size** 的 X、Y、Z 分别是长度、高度、宽度方向的格数，每轴 1～64 格。**Cell Size** 是每格的本地边长，最小 0.1。修改后重新播放，或关闭再启用组件，即可重新生成。

例如 `Grid Size = (20, 4, 8)`、`Cell Size = 0.25` 会生成长 5、高 1、宽 2 的软梁。只把边长改为 0.5，三个方向的尺寸都翻倍，表面仍有 544 格。增加格数会增加四面体数量，边长小于 0.25 时求解器会自动缩短积分步长。

![Unity 实测画面。约 1.94 秒时，蓝色左端固定，橙色右端保持拉伸和扭转，白线随材料弯曲。](Documentation~/loaded.png)

*图为 Unity 相机在 1.94 秒时的输出。白线标记材料网格，颜色标记原始位置。判断受力大小不能只看颜色。*

**选一条路线开始。**

- **想直接体验 GPU 版**。打开 [NeoHookeanInstanced.unity](NeoHookeanInstanced.unity) 并播放。每个白色小四边形是一个 GPU 实例，物理由 Compute Shader 求解。接线和验证见[第 10 步](#gpu)。
- **已经有这个仓库，想自己搭场景**。从[第 6 步](#scene)开始，新建场景并复用目录里的脚本和 Shader。保留原版 [NeoHookean.unity](NeoHookean.unity) 作为对照。
- **想从空工程手写**。从第 1 步开始。每个文件都有一份可展开的完整代码，复制时替换整个文件。C# 文件之间有依赖，第 2、3 步一起写完再让 Unity 编译。

## 先看一帧是怎么跑的

自动模式给两端规定运动条件，手动模式只固定左端。每个节点还承受重力，手动选中的自由节点额外承受鼠标拖动力。**松开右端时，只撤销它的位置约束**，它就会和内部节点一起参与计算。这是复现回弹的关键。

```text
OnEnable      创建独立 World → 创建一根梁 → 建立表面顶点与物理节点的对应关系
FixedUpdate   写入 0.02 秒的时间步 → 调度一次 StepJob
              └─ 重复 8 个子步，每步 0.0025 秒
                 ① 更新加载时间
                 ② 遍历四面体，累加四个顶点的弹性力和重力
                 ③ 遍历节点，施加自动约束或手动拖动力，积分后清空力
LateUpdate    读取节点位置 → 更新表面、法线和包围盒 → 绘制
OnDisable     释放 World、动态 Mesh 和运行时材质
```

## 1. 准备工程与程序集

1. 用 Unity 2022.3 创建 **3D Built-in Render Pipeline** 工程。原场景使用 `2022.3.62f1c1`。保留普通 3D 工程的内置模块，包括 IMGUI。
2. 打开 **Window → Package Manager**，点 **+ → Add package by name**，填入 `com.unity.entities` 和版本 `1.0.11`。等依赖解析完成，再对照下表检查。安装入口见 [Unity 2022.3 包管理器说明](https://docs.unity3d.com/2022.3/Documentation/Manual/upm-ui-quick.html)。
3. 打开 **Edit → Project Settings**。将 Player 中的 Color Space 设为 `Linear`，Active Input Handling 设为 `Input Manager (Old)`。Time 中的 Fixed Timestep 为 `0.02`，Time Scale 为 `1`。如 Unity 提示重启，重启后继续。
4. 新建 `Assets/TestFeatures/NeoHookean/`，以下文件都放在这个目录。先写 [NeoHookean.asmdef](NeoHookean.asmdef)，确保文件扩展名正确。在本仓库复用原程序集即可，避免创建两个同名程序集。

| 包 | 原工程解析版本 | 用途 |
| --- | --- | --- |
| `com.unity.entities` | 1.0.11 | World、实体、系统、动态缓冲区、IJobEntity |
| `com.unity.burst` | 1.8.21 | 编译求解作业 |
| `com.unity.collections` | 2.1.4 | DOTS 数据容器依赖 |
| `com.unity.mathematics` | 1.2.6 | 向量、矩阵、四元数 |

版本可以在 `Packages/packages-lock.json` 中核对。若要完全对齐，可通过 Package Manager 指定对应版本。这个例子由脚本直接创建实体，用普通 Mesh 绘制，无需 SubScene、Baker、Entities Graphics 或 Unity Physics。

<details>
<summary>展开完整文件 NeoHookean.asmdef</summary>

```json
{
    "name": "NeoHookean",
    "references": [
        "Unity.Entities",
        "Unity.Collections",
        "Unity.Mathematics",
        "Unity.Burst"
    ],
    "allowUnsafeCode": true
}
```

</details>

**检查**　选中程序集，Inspector 中能看到四个引用，Console 无找不到程序集的错误。

## 2. 给一根梁建立体积网格

先看下面三个实体数据结构。它们在[第 3 步的完整代码](#solver-source)开头，照抄时只需在第 3 步写一次。现在先创建 [Specimen.cs](Specimen.cs)。这里**一根梁对应一个实体**，四面体通过整数下标共享同一批节点。

| 数据 | 保存什么 | 在哪一步改变 |
| --- | --- | --- |
| `LoadCycle` | 当前周期时间，加载、松开和重启的时间点 | 自动模式推进 `Time`，手动模式保持为 0 |
| `DynamicBuffer<Node>` | 初始位置、当前位置、速度、合力、质量、夹持或拖动起点 | 建网格时分配质量，求解时更新位置和速度 |
| `DynamicBuffer<Tetrahedron>` | 四个节点下标、初始边矩阵的逆、初始体积 | 创建时算一次，求解时只读 |

### 2.1 先排节点

在 `Specimen.Create` 里沿 X、Y、Z 划分 `16 × 6 × 6` 个小格，每格边长 `0.25`。节点比格子多一层，所以共有 `17 × 7 × 7 = 833` 个。局部 X 从 0 到 4，Y、Z 都从 −0.75 到 0.75，梁的中心轴恰好与 X 轴重合。

按 X 最快、Z 最慢的顺序编号。往 X 方向走一步，下标加 1。往 Y 方向加 `Row = 17`。往 Z 方向加 `Layer = 119`。因此任意节点的下标为 `x + 17y + 119z`。

### 2.2 每格切成六个四面体

取一个小格的最小角 `a` 和对角 `d`。沿其余六个角绕一圈，每对相邻角与 `a、d` 组成一个四面体。每格都用同样的顺序，这样两个相邻小格在公共面上会选中同一条对角线。

拿第一个小格手算。`a = 0`，`d = 1 + 17 + 119 = 137`，第一条 `AddTet` 要收到 `(0, 1, 18, 137)`。用这四个节点的初始位置构造三列边向量。

```text
Dm = [Xb − Xa, Xc − Xa, Xd − Xa]        大写 X 表示初始位置
   = | 0.25   0.25   0.25 |
     | 0      0.25   0.25 |
     | 0      0      0.25 |

V0 = |det(Dm)| / 6 = 0.0026041667
```

`AddTet` 保存 `inverse(Dm)` 和 `V0`。密度取 1，每个顶点累加 `V0 / 4` 的质量。一个节点可能被很多单元共享，所以质量要用 `+=`。

<details>
<summary>展开完整文件 Specimen.cs</summary>

```csharp
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace NeoHookean
{
    static class Specimen
    {
        const int Columns = 16;
        const int Width = 6;
        const int Row = Columns + 1;
        const int Layer = Row * (Width + 1);
        const float Spacing = 0.25f;
        internal const float Length = Columns * Spacing;

        internal static Entity Create(EntityManager manager)
        {
            var body = manager.CreateEntity(typeof(LoadCycle), typeof(Node), typeof(Tetrahedron));
            var nodes = manager.GetBuffer<Node>(body);
            var elements = manager.GetBuffer<Tetrahedron>(body);
            nodes.ResizeUninitialized(Layer * (Width + 1));
            elements.EnsureCapacity(Columns * Width * Width * 6);

            for (int z = 0; z <= Width; z++)
            for (int y = 0; y <= Width; y++)
            for (int x = 0; x <= Columns; x++)
            {
                float3 rest = Spacing * new float3(x, y - Width / 2f, z - Width / 2f);
                nodes[x + y * Row + z * Layer] = new Node { Rest = rest, Position = rest };
            }

            // 沿每格的同一条体对角线切成六个四面体，相邻格共用面上的对角线。
            for (int z = 0; z < Width; z++)
            for (int y = 0; y < Width; y++)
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
        internal static int[] BuildSurface(Mesh mesh)
        {
            var indices = new List<int>();
            var uv = new List<Vector3>();
            var triangles = new List<int>();
            Face(0, Layer, Row, Width, Width);
            Face(Columns, Row, Layer, Width, Width);
            Face(0, 1, Layer, Columns, Width);
            Face(Width * Row, Layer, 1, Width, Columns);
            Face(0, Row, 1, Width, Columns);
            Face(Width * Layer, 1, Row, Columns, Width);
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
```

</details>

**检查**　`16 × 6 × 6 × 6 = 3456` 个四面体。全部节点质量之和应接近初始体积 `4 × 1.5 × 1.5 = 9`。文件后半段的 `BuildSurface` 在第 4 步解释。

## 3. 从形变算出弹性力

打开 [NeoHookeanSystem.cs](NeoHookeanSystem.cs)，依次写入数据结构、系统和 `StepJob`。先跟着一个四面体算一次，再考虑整根梁。

### 3.1 Accumulate 只累加力

用当前位置重新构造边矩阵 `Ds`。把它与第 2 步缓存的逆矩阵相乘，就得到从初始形状到当前形状的变形梯度 `F`。

```text
Ds = [xb − xa, xc − xa, xd − xa]          小写 x 表示当前位置
F  = Ds · inverse(Dm)
J  = det(F)                              有符号体积比
C  = [f1 × f2, f2 × f0, f0 × f1]          f0、f1、f2 为 F 的三列，C 为余子式矩阵
```

这里使用 [Stable Neo-Hookean 能量，式 6.9](https://research.pixar.com/docs/2022.SiggraphCourses.KE.pdf#page=86)。示例把体积项的系数写成 `k = λ + μ = 210`，其中 `λ = 140`、`μ = 70`。对照文献时，要把式 6.9 中乘在体积平方项前的参数对应到这里的 `k`。

```text
W = μ/2 · (F:F − 3) − μ · (J − 1) + k/2 · (J − 1)²
P = ∂W/∂F = μF + [k · (J − 1) − μ] · C
H = −V0 · P · transpose(inverse(Dm))
```

`F:F` 是九个矩阵元素的平方和。`W` 是单位初始体积的弹性能，`P` 是一阶 Piola–Kirchhoff 应力。`H` 的三列依次加到节点 b、c、d 上，节点 a 加上三列之和的相反数。这样单个四面体的四个内力相加为零。矩阵乘法在代码里用 `math.mul`。

**手算静止状态**　当 `Ds = Dm`，有 `F = I`、`J = 1`、`C = I`，所以 `P = 70I − 70I = 0`。若刚生成的梁在没有加载时自行收缩，先检查这里的 `−μ` 和矩阵列顺序。

**把重力分到四个角**　上面算的是弹性内力，未变形时内力为零，重力仍然存在。密度取 1，单个四面体质量等于初始体积。每个角分到 `Gravity × V0 / 4` 的力，与建网格时分配的质量一致。共享节点会累加多个单元的贡献，不能在每个单元里重复加整个节点的重量。

在 `FixedUpdate` 里把项目的 `Physics.gravity` 转到梁的局部坐标，再乘 `Gravity Scale`。默认项目重力为 `(0, -9.81, 0)`，倍率为 0.1，实际向下加速度为 0.981。整根梁质量为 9，约束前所有节点的重力之和应为 `(0, -8.829, 0)`。将倍率调为 0 可以单独检查弹性力。

### 3.2 Integrate 再更新位置

所有四面体都读完同一份位置后，再遍历节点。用 `Rest.x` 判断节点属于哪一端，避免运动后丢失约束。

| 节点 | 处理方式 |
| --- | --- |
| 左端 `Rest.x = 0` | 保持初始位置。整个周期都固定 |
| 自动模式的右端，`Rest.x = 4` 且 `Time < 2.3` | 记录重新夹持时的位置，随加载量插值到原始位置，同时绕 X 旋转并向右平移最多 1.4，速度清零 |
| 手动模式选中的自由节点 | 目标为按下时的位置加鼠标位移。每个角通过刚度 80、最大拉力 3 的阻尼弹簧跟随，再和其他自由节点一样积分 |
| 所有自由节点 | 执行 `v = (v + dt · Force / Mass) · exp(−3.2 · dt)`，再执行 `x = x + dt · v` |

每次积分最后都要清空 `Force`，包括固定端。松开后，重力会让梁在下垂的位置附近逐渐稳定。自动模式每 6 秒重新夹持右端，切回自动模式也会从当前姿态重新开始加载。

### 3.3 把两次遍历装进 Burst 作业

`LoadInput` 保存输入快照，包含局部重力、手动开关、选中格的四个节点下标和鼠标位移。入口脚本更新 `solver.Control`，系统在调度时复制给作业。没有选中格时，四个下标都是 −1。

`SystemBase.OnUpdate` 调度一个 [IJobEntity](https://docs.unity3d.com/Packages/com.unity.entities@1.0/manual/iterating-data-ijobentity.html)，把返回的句柄写回 `Dependency`。`Execute` 一次处理一根梁。相邻单元会向同一个节点写力，因此这里按顺序累加，直接并行写会产生竞争。

把每个物理步分成 `ceil(0.02 / 0.0025) = 8` 个子步。**每个子步都要重新算力**，再积分一次。加大材料刚度或缩小单元后要重新检查步长。

<a id="solver-source"></a>

<details>
<summary>展开完整文件 NeoHookeanSystem.cs</summary>

```csharp
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

namespace NeoHookean
{
    struct LoadCycle : IComponentData
    {
        internal const float Ramp = 1.8f;
        internal const float Release = 2.3f;
        internal const float Period = 6f;
        internal float Time;
    }

    struct LoadInput
    {
        internal float3 Gravity;
        internal bool Manual;
        internal int4 Selected;
        internal float3 Offset;
    }

    [InternalBufferCapacity(0)]
    struct Node : IBufferElementData
    {
        internal float3 Rest, Position, Velocity, Force, GripOrigin;
        internal float Mass;
    }

    [InternalBufferCapacity(0)]
    struct Tetrahedron : IBufferElementData
    {
        internal int4 Nodes;
        internal float3x3 RestInverse;
        internal float Volume;
    }

    [DisableAutoCreation]
    partial class NeoHookeanSystem : SystemBase
    {
        internal LoadInput Control;

        protected override void OnUpdate()
        {
            Dependency = new StepJob { DeltaTime = SystemAPI.Time.DeltaTime, Control = Control }.Schedule(Dependency);
        }

        // 每个实体是一块软体。相邻单元共享节点，同一块内按顺序累加内力。
        [BurstCompile]
        partial struct StepJob : IJobEntity
        {
            const float Mu = 70f;
            const float Lambda = 140f;
            const float MaxStep = 0.0025f;
            const float DragStiffness = 80f;
            const float MaxDragForce = 3f;
            internal float DeltaTime;
            internal LoadInput Control;

            void Execute(ref LoadCycle cycle, ref DynamicBuffer<Node> nodes, in DynamicBuffer<Tetrahedron> elements)
            {
                int count = (int)math.ceil(DeltaTime / MaxStep);
                float dt = DeltaTime / count;
                for (int step = 0; step < count; step++)
                {
                    cycle.Time = Control.Manual ? 0f : cycle.Time + dt;
                    if (cycle.Time >= LoadCycle.Period) cycle.Time -= LoadCycle.Period;
                    for (int i = 0; i < elements.Length; i++)
                        Accumulate(nodes, elements[i]);
                    Integrate(nodes, cycle.Time, dt);
                }
            }

            void Accumulate(DynamicBuffer<Node> nodes, Tetrahedron tet)
            {
                ref Node a = ref nodes.ElementAt(tet.Nodes.x);
                ref Node b = ref nodes.ElementAt(tet.Nodes.y);
                ref Node c = ref nodes.ElementAt(tet.Nodes.z);
                ref Node d = ref nodes.ElementAt(tet.Nodes.w);
                var edges = new float3x3(b.Position - a.Position, c.Position - a.Position, d.Position - a.Position);
                float3x3 f = math.mul(edges, tet.RestInverse);
                float3x3 cof = new float3x3(math.cross(f.c1, f.c2), math.cross(f.c2, f.c0), math.cross(f.c0, f.c1));
                float j = math.dot(f.c0, cof.c0);

                // 稳定型新胡克能量 W = μ/2 (F:F - 3) - μ(J - 1) + (λ + μ)/2 (J - 1)²。
                // P = ∂W/∂F，只用余子式，压缩时无需对变形梯度求逆。
                float3x3 p = Mu * f + ((Lambda + Mu) * (j - 1f) - Mu) * cof;
                float3x3 force = -tet.Volume * math.mul(p, math.transpose(tet.RestInverse));
                b.Force += force.c0;
                c.Force += force.c1;
                d.Force += force.c2;
                a.Force -= force.c0 + force.c1 + force.c2;

                // 与建网格时的质量分配一致，每个单元只贡献一次自身的重量。
                float3 weight = Control.Gravity * (tet.Volume * 0.25f);
                a.Force += weight;
                b.Force += weight;
                c.Force += weight;
                d.Force += weight;
            }

            void Integrate(DynamicBuffer<Node> nodes, float time, float dt)
            {
                float load = math.smoothstep(0f, LoadCycle.Ramp, time);
                quaternion twist = quaternion.RotateX(math.radians(120f) * load);
                float damping = math.exp(-3.2f * dt);
                for (int i = 0; i < nodes.Length; i++)
                {
                    ref Node node = ref nodes.ElementAt(i);
                    // 左端固定，右端拉伸并扭转。松开后右端也参与自由振动。
                    if (!Control.Manual && node.Rest.x == Specimen.Length && time < LoadCycle.Release)
                    {
                        // 从当前下垂的位置重新夹持，避免切换模式或进入下一周期时瞬移。
                        if (time <= dt) node.GripOrigin = node.Position;
                        node.Position = math.rotate(twist, math.lerp(node.GripOrigin, node.Rest, load));
                        node.Position.x += Specimen.Length * 0.35f * load;
                        node.Velocity = 0f;
                    }
                    else if (node.Rest.x > 0f)
                    {
                        if (Control.Manual && math.any(Control.Selected == i))
                        {
                            // 四角分别跟随按下时的位置加鼠标位移，限制拉力以减少单元翻转。
                            float3 delta = node.GripOrigin + Control.Offset - node.Position;
                            float pull = math.min(DragStiffness * math.length(delta), MaxDragForce);
                            node.Force += math.normalizesafe(delta) * pull
                                - 2f * math.sqrt(DragStiffness * node.Mass) * node.Velocity;
                        }
                        node.Velocity = (node.Velocity + dt * node.Force / node.Mass) * damping;
                        node.Position += dt * node.Velocity;
                    }
                    node.Force = 0f;
                }
            }
        }
    }
}
```

</details>

**检查**　现在让 Unity 编译。保留两个 `partial` 声明和 `[DisableAutoCreation]`。后者让第 5 步的独立 World 负责创建系统。

## 4. 让白色网格跟着软体变形

回到 `Specimen.BuildSurface`。物理计算需要整块梁，绘制只需要六个外表面。按下面的顺序读 `Face`。

1. `start` 指定面上第一个物理节点。沿 U 走一步加 `du`，沿 V 走一步加 `dv`。例如背向 Z 正方向的面用 `Face(0, Row, 1, Width, Columns)`，U 沿 Y，V 沿 X，两者叉积指向 −Z。
2. 每个面独立创建渲染顶点。棱角上的几个渲染顶点可以指向同一个物理节点，但各自保留所在面的法线。`surfaceNodes[i]` 给出第 i 个渲染顶点应当跟随的节点。
3. 一个表面小格拆成两个三角形。对角线要与相邻四面体的外表面一致。六个面合计 `2 × 7 × 7 + 4 × 17 × 7 = 574` 个渲染顶点，`2 × (2 × 6 × 6 + 4 × 16 × 6) = 912` 个三角形。
4. 通过 `mesh.SetUVs(0, uv)` 写入三分量坐标。前两项取格子编号，整数边界画白线。第三项取初始 X 方向的归一化位置，用于蓝绿渐变和橙色端面。之后只更新位置，保持这些坐标不变。

新建 [DeformationGrid.shader](DeformationGrid.shader)。片元着色器用 `frac` 求到最近网格线的距离，用 `fwidth` 把线宽换算到屏幕像素。顶点移动时，白线会自然显示拉伸和剪切。

<details>
<summary>展开完整文件 DeformationGrid.shader</summary>

```hlsl
Shader "NeoHookean/DeformationGrid"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float4 grid : TEXCOORD1;
            };

            Varyings vert(float4 vertex : POSITION, float3 normal : NORMAL, float3 uv : TEXCOORD0, float4 color : COLOR)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(vertex);
                o.normal = UnityObjectToWorldNormal(normal);
                o.grid = float4(uv, color.r);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 网格跟随材料坐标，蓝色为固定端，橙色为加载端。
                float2 cell = abs(frac(i.grid.xy + 0.5) - 0.5);
                float2 pixels = cell / max(fwidth(i.grid.xy), 0.0001);
                float grid = 1 - smoothstep(0.35, 1.25, min(pixels.x, pixels.y));
                half3 base = lerp(half3(0.015, 0.22, 0.58), half3(0.015, 0.78, 0.67), i.grid.z);
                if (i.grid.z > 0.97) base = half3(1, 0.29, 0.055);
                // 仅选中格的两个三角形在整个面上都插值得到 1。
                if (i.grid.w > 0.999) base = half3(1, 0.74, 0.04);

                float3 n = normalize(i.normal);
                float3 v = UNITY_MATRIX_V[2].xyz;
                float3 l = _WorldSpaceLightPos0.xyz;
                float diffuse = saturate(dot(n, l));
                float rim = pow(1 - saturate(dot(n, v)), 3);
                float specular = pow(saturate(dot(n, normalize(v + l))), 28);
                half3 color = base * (0.28 + 0.72 * diffuse) + 0.32 * specular + 0.16 * rim;
                return half4(lerp(color, half3(0.78, 0.95, 1), grid * 0.55), 1);
            }
            ENDCG
        }
    }
}
```

</details>

**检查**　选中 Shader，确认名称为 `NeoHookean/DeformationGrid`，没有 Shader 编译错误。这里直接把 Shader 交给入口组件，播放时再创建材质。

## 5. 用 MonoBehaviour 连接 DOTS 和相机

### 5.1 从鼠标位置找到一小格

1. 按下左键时，`view.ScreenPointToRay` 生成射线。把它变换到梁的局部坐标，在当前绘制的三角形中找最近的正面交点。点击空白处时不选中任何节点。
2. 第 4 步的 `Face` 依次写入 `(a, b, c, a, c, d)`。如果命中三角形的起始下标为 `i`，用 `i - i % 6` 找到整格的起点，再取偏移 0、1、2、5。这样点在对角线任一侧都会选中同一格。
3. 用 `surfaceNodes` 查出四个物理节点，记录各自的 `GripOrigin`。四个渲染顶点的颜色红通道设为 1。Shader 在整格内把它们插值成 1，显示黄色。
4. 正交相机的射线相互平行，当前射线与按下时的起点之差就是屏幕平面内的位移。只对选中格的自由节点施加拉力，邻格通过共享节点和弹性内力跟随。左端边界一直固定。
5. 松开左键、切回自动、暂停或窗口失焦时，清除选中下标和高亮。要继续拖动，需要重新按下左键。

### 5.2 挂接入口脚本

新建 [NeoHookeanDemo.cs](NeoHookeanDemo.cs)。场景里只需挂这一个脚本。按生命周期写时注意三处。

- **初始化**　从 `new World("Neo-Hookean")` 取得自己的 `EntityManager`。创建系统、实体和网格时始终使用这个 World。
- **物理与绘制分开**　`FixedUpdate` 调用 `world.SetTime` 和 `solver.Update()`。`LateUpdate` 用 `GetBuffer<Node>(body, true)` 只读访问结果，按第 4 步的映射填顶点，再重算法线和包围盒。`Graphics.DrawMesh` 每帧都要调用，暂停时也要画。
- **退出与重进**　`OnDisable` 释放 World，并销毁运行时创建的 Mesh 和 Material。再次启用组件时从初始形状重新开始。

<details>
<summary>展开完整文件 NeoHookeanDemo.cs</summary>

```csharp
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace NeoHookean
{
    public sealed class NeoHookeanDemo : MonoBehaviour
    {
        [SerializeField] Shader gridShader;
        [SerializeField] Camera view;
        [SerializeField, Tooltip("手动模式下按住鼠标左键拖动一格，M 切换自动演示")] bool manualMode;
        [SerializeField, Range(0f, 0.2f), Tooltip("项目重力的倍率。软梁默认使用十分之一重力")] float gravityScale = 0.1f;
        World world;
        NeoHookeanSystem solver;
        Entity body;
        Mesh surface;
        Material material;
        int[] surfaceNodes;
        Vector3[] vertices;
        int[] triangles;
        Color32[] highlights;
        int selectedQuad;
        Vector3 pressOrigin;
        float cycleTime;
        bool paused;

        void OnEnable()
        {
            world = new World("Neo-Hookean");
            solver = world.GetOrCreateSystemManaged<NeoHookeanSystem>();
            body = Specimen.Create(world.EntityManager);
            surface = new Mesh { name = "Neo-Hookean Surface" };
            surface.MarkDynamic();
            surfaceNodes = Specimen.BuildSurface(surface);
            vertices = new Vector3[surfaceNodes.Length];
            triangles = surface.triangles;
            highlights = new Color32[vertices.Length];
            surface.colors32 = highlights;
            selectedQuad = -1;
            solver.Control.Selected = new int4(-1);
            material = new Material(gridShader);
            paused = false;
        }

        void FixedUpdate()
        {
            if (paused) return;
            solver.Control.Manual = manualMode;
            solver.Control.Gravity = transform.InverseTransformDirection(Physics.gravity) * gravityScale;
            world.SetTime(new TimeData(Time.fixedTimeAsDouble, Time.fixedDeltaTime));
            solver.Update();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space)) paused = !paused;
            if (Input.GetKeyDown(KeyCode.M)) manualMode = !manualMode;
            if (!manualMode || paused || !Input.GetMouseButton(0))
            {
                ReleaseQuad();
                return;
            }

            DragQuad(view.ScreenPointToRay(Input.mousePosition), Input.GetMouseButtonDown(0));
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseQuad();
        }

        void LateUpdate()
        {
            var manager = world.EntityManager;
            var nodes = manager.GetBuffer<Node>(body, true);
            cycleTime = manager.GetComponentData<LoadCycle>(body).Time;
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = nodes[surfaceNodes[i]].Position;
            surface.vertices = vertices;
            surface.RecalculateNormals();
            surface.RecalculateBounds();
            view.orthographicSize = Mathf.Max(2.35f, 3.7f / view.aspect);
            Graphics.DrawMesh(surface, transform.localToWorldMatrix, material, gameObject.layer);
        }

        void OnGUI()
        {
            string phase = manualMode ? "Manual    /    Left-drag a grid cell" :
                cycleTime < LoadCycle.Ramp ? "Stretch + twist" :
                cycleTime < LoadCycle.Release ? "Hold" : "Free recovery";
            GUI.Label(new Rect(22, 16, 360, 28), "<b>Neo-Hookean</b>    /    DOTS    +    Tetrahedral FEM");
            GUI.Label(new Rect(22, 40, 280, 28), phase);
            GUI.Label(new Rect(22, Screen.height - 42, 340, 28),
                (manualMode ? "[M]  Auto" : "[M]  Manual") + (paused ? "      [Space]  Resume" : "      [Space]  Pause"));
        }

        void OnDisable()
        {
            if (world.IsCreated) world.Dispose();
            Destroy(surface);
            Destroy(material);
        }

        void DragQuad(Ray ray, bool pressed)
        {
            // 正交相机的射线平行，起点之差就是平行于屏幕的拖动位移。
            Vector3 origin = transform.InverseTransformPoint(ray.origin);
            if (pressed)
            {
                ReleaseQuad();
                selectedQuad = PickQuad(origin, transform.InverseTransformVector(ray.direction));
                if (selectedQuad < 0) return;

                pressOrigin = origin;
                var nodes = world.EntityManager.GetBuffer<Node>(body);
                // Face 每格生成两个三角形 (a,b,c)、(a,c,d)。
                for (int i = 0; i < 4; i++)
                {
                    int vertex = triangles[selectedQuad + (i == 3 ? 5 : i)];
                    int index = surfaceNodes[vertex];
                    solver.Control.Selected[i] = index;
                    nodes.ElementAt(index).GripOrigin = nodes[index].Position;
                    highlights[vertex] = new Color32(255, 0, 0, 0);
                }
                surface.colors32 = highlights;
            }
            if (selectedQuad >= 0) solver.Control.Offset = origin - pressOrigin;
        }

        int PickQuad(Vector3 origin, Vector3 direction)
        {
            // 对当前绘制的三角形做射线求交，只保留最靠近相机的正面。
            float closest = float.PositiveInfinity;
            int quad = -1;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]];
                Vector3 ab = vertices[triangles[i + 1]] - a;
                Vector3 ac = vertices[triangles[i + 2]] - a;
                Vector3 p = Vector3.Cross(direction, ac);
                float det = Vector3.Dot(ab, p);
                if (det <= 1e-7f) continue;
                Vector3 fromA = origin - a;
                float u = Vector3.Dot(fromA, p);
                if (u < 0f || u > det) continue;
                Vector3 q = Vector3.Cross(fromA, ab);
                float v = Vector3.Dot(direction, q);
                if (v < 0f || u + v > det) continue;
                float distance = Vector3.Dot(ac, q) / det;
                if (distance < 0f || distance >= closest) continue;
                closest = distance;
                quad = i - i % 6;
            }
            return quad;
        }

        void ReleaseQuad()
        {
            if (selectedQuad < 0) return;
            selectedQuad = -1;
            solver.Control.Selected = new int4(-1);
            System.Array.Clear(highlights, 0, highlights.Length);
            surface.colors32 = highlights;
        }
    }
}
```

</details>

**检查**　等待 Unity 编译完成。在第 6 步挂上入口组件后，Inspector 应当显示 `Grid Shader`、`View`、`Manual Mode` 和 `Gravity Scale`。若暂时只想检查静态形状，可以把 `OnEnable` 末尾改成 `paused = true;`，按空格再开始。验证后恢复为 `false`。

<a id="scene"></a>

## 6. 在空场景中接线

用 **File → New Scene** 创建普通 3D 场景。新工程保存为 `NeoHookean.unity`，在原仓库练习时另存为 `NeoHookeanPractice.unity`。若模板已带相机和灯光，直接调整它们。最终 Hierarchy 只需要以下三个根物体，缩放都设为 `(1, 1, 1)`。

| 物体 | Position | Rotation（度） | 组件与设置 |
| --- | --- | --- | --- |
| Main Camera | `(6.492547, 3.583679, -8.390965)` | `(21, -26, 0)` | Camera，Tag 为 `MainCamera`，Projection 为 `Orthographic`，Size 为 `2.35`，Clear Flags 为 `Solid Color`，Background 为 `#0C1422` |
| Directional Light | `(0, 3, 0)` | `(50, -30, 0)` | Light，Type 为 `Directional`，Intensity 为 `1`，颜色 `#FFF4D6`，Shadows 为 `No Shadows` |
| NeoHookeanDemo | `(0, 0, 0)` | `(0, 0, 0)` | 新建空物体，用 Add Component 添加 `NeoHookeanDemo` |

选中 **NeoHookeanDemo**，完成两次拖拽。

| Inspector 字段 | 从哪里拖 | 拖入什么 |
| --- | --- | --- |
| Grid Shader | Project 窗口 | 第 4 步的 `DeformationGrid.shader` 文件 |
| View | Hierarchy 窗口 | 场景中的 `Main Camera` |

默认保持 **Manual Mode** 关闭，**Gravity Scale** 设为 **0.1**。勾选 Manual Mode 可在播放时直接进入手动模式。重力倍率的范围为 0 到 0.2，适用于这根软梁和当前镜头。

保存场景，Game 窗口先选 **16:9**。运行时脚本会按宽高比重新设置正交相机尺寸，较窄的窗口会自动拉远。

**检查**　编辑模式下只有相机和灯光图标也正常。点击 Play 后才会生成梁，Hierarchy 中不会出现 833 个节点物体。无需手工添加 Cube、MeshRenderer、Rigidbody 或 Collider。

## 7. 按时间验收

点击 Game 窗口让它接收键盘输入。先用自动模式对照下表。用**空格**暂停或继续，观察左上角的阶段名。首次播放建议盯住橙色端面的一角，第二次再看中部白线。

| 周期时间 | 屏幕提示 | 应看到的变化 |
| --- | --- | --- |
| 0 至 1.8 秒 | Stretch + twist | 蓝色端固定。第一轮橙色端的中心从 `(4, 0, 0)` 移到 `(5.4, 0, 0)`，端面同时绕梁轴转动 |
| 1.8 至 2.3 秒 | Hold | 右端面中心停在 `(5.4, 0, 0)`，并保持 120° 扭转。中间仍可轻微振动 |
| 2.3 至 6 秒 | Free recovery | 右端松开，梁先缩短再回摆，振幅逐渐减小 |
| 满 6 秒 | Stretch + twist | 开始下一轮加载 |

**如何确认旋转方向**　节点 16 是右端角点，初始位置为 `(4, -0.75, -0.75)`。在 Hold 阶段，它的局部坐标应约为 `(5.4, 1.0245, -0.2745)`。若只看端面中心，扭转角度出错也可能看不出来。

### 验收单格拖动

![手动模式实测。选中的黄色四边形向上移动，周围的白色网格随梁弯曲。](Documentation~/drag.png)

在梁下垂后按 M。按住正面靠右的一格往上拖，只有这格变黄，附近的白线应当跟着弯曲。保持按下再向侧面移动，检查选中格不会换到另一格。松开后高亮消失，梁自由回摆。点击背景、按空格暂停再继续、按 M 切回自动，均不应残留拖动力。靠近左端的格子会受到固定边界限制。

### 需要定量对照时

可以把下面的临时检查加到 `NeoHookeanDemo.OnEnable` 末尾，播放一次查看 Console。核对后移除。预期依次得到 **833、3456、574、912**，总质量约为 **9**。

```csharp
var em = world.EntityManager;
var nodes = em.GetBuffer<Node>(body, true);
var elements = em.GetBuffer<Tetrahedron>(body, true);
float mass = 0f;
for (int i = 0; i < nodes.Length; i++) mass += nodes[i].Mass;
Debug.Log($"节点 {nodes.Length}，四面体 {elements.Length}，渲染顶点 {surface.vertexCount}，三角形 {surface.triangles.Length / 3}，总质量 {mass}");
```

要核对角点，在 `LateUpdate` 的 `cycleTime = ...` 赋值之后打断点，条件设为 `paused && cycleTime >= 1.8f && cycleTime < 2.3f`。播放到 Hold 时按空格，在调试器里查看 `nodes[16].Position`。暂停后仍会进入 `LateUpdate`，读完记得取消断点。

默认重力倍率 0.1 时，在同版本的独立 Unity 工程里跑 3 个自动周期，每个固定步结束时检查全部四面体。采样到的 `J` 约为 `0.761～1.319`，始终为正。每轮约 5.98 秒时，离初始位置最远的节点偏差约为 `0.79`。

## 8. 从现象定位问题

| 现象 | 优先检查 |
| --- | --- |
| `Entity` 类型冲突，或找不到 `Unity.Entities` | 三个 C# 文件是否都在 `NeoHookean.asmdef` 下，是否包含四个程序集引用。原仓库另有战斗用的 `Entity` |
| 点击 Play 后只有背景 | 先看 Console 的首个错误，再检查入口组件、两个引用、相机位置和旋转。确认 `LateUpdate` 仍在调 `Graphics.DrawMesh` |
| 整根梁变成粉色 | 确认使用 Built-in 管线，Grid Shader 已绑定，Shader 能编译。检查当前 Quality 等级是否覆盖了渲染管线 |
| 表面缺面，或看不到橙色端面 | 核对六次 `Face` 的步长和三角形顺序。检查 UV0 有三个分量，第三项是沿 X 的归一化坐标 |
| 只有右端动，中间没有跟随 | 确认相邻单元共享节点下标。用 `ref Node` 写回缓冲区，等全部单元累加完力才积分 |
| 松开后跳回原位 | `Time >= 2.3` 时应让右端走自由节点分支。检查是否仍在覆盖 `Position` 或重置整根梁 |
| 形状快速发散 | 先恢复 `Mu = 70`、`Lambda = 140`、`MaxStep = 0.0025`。逐项核对体积、质量、内力负号、逆矩阵的转置和每个子步的清力操作 |
| 空格没反应 | 点击 Game 窗口，确认输入设置允许 `Input.GetKeyDown`，并在 `Update` 读取按键 |

## 9. 用两个小实验理解回弹

每次只改一处，记录现象后恢复原值。两个实验都在 `NeoHookeanSystem.cs → StepJob.Integrate` 中进行。

1. **单独看拉伸**。把 `math.radians(120f)` 改成 `math.radians(0f)`，保留 `0.35f`。看中间截面怎样收窄，再看松开后的纵向振动。
2. **单独看扭转**。恢复 120°，把 `Specimen.Length * 0.35f * load` 中的 `0.35f` 改为 `0f`。保持阶段右端中心仍在 `x = 4`，角点和白线依然转动。

两个实验都可以在松开后继续观察运动。此时右端已经没有指定的位置，剩余运动来自节点速度、弹性内力、重力和阻尼。

<a id="gpu"></a>
## 10. 把物理求解和逐格绘制放到 GPU

### 搭建场景

1. 保留第 1 步的程序集。第 2～5 步的手写示例使用固定尺寸，支持调节大小的版本请使用仓库里的 [Specimen.cs](Specimen.cs) 和 [NeoHookeanSystem.cs](NeoHookeanSystem.cs)。在同一目录中加入 [GpuSoftBody.cs](GpuSoftBody.cs)、[NeoHookean.compute](NeoHookean.compute) 和 [InstancedGrid.cs](InstancedGrid.cs)。Unity 计算着色器的扩展名是 `.compute`。
2. 第 4、5 步的示例代码只包含 DOTS 版。换用仓库里的 [DeformationGrid.shader](DeformationGrid.shader) 和 [NeoHookeanDemo.cs](NeoHookeanDemo.cs)，它们同时支持两种场景。
3. 将第 6 步的场景另存为 `NeoHookeanInstanced.unity`。保留 **Grid Shader** 和 **View**，把 `NeoHookean.compute` 拖到入口组件的 **Gpu Simulation**。将相机 X 坐标改为 `6.092547`，正交 Size 改为 `2.8`。原场景的 **Gpu Simulation** 留空。

### 跟踪一次物理更新

初始化时，`GpuSoftBody` 从 DOTS 读出节点和四面体，建立每个节点相邻的四面体角点列表，上传到 GPU。默认边长 0.25、固定步长 0.02 秒时，每次 `FixedUpdate` 分成 8 个子步。每个子步依次执行两个内核。

1. **Accumulate** 每个线程处理一个四面体，按第 3 步的公式求新胡克弹性力，再把该单元的重力均分给四个角点。每个四面体独占四个力槽，相邻单元可以同时写入。
2. **Integrate** 每个线程负责一个节点。自由节点沿相邻角点列表求和，再应用拖动力、阻尼并更新速度和位置。左端固定，自动加载时右端按时间拉伸和扭转。结果写回 `_Points`，供下一子步和绘制共用。

`InstancedGrid` 将每格的两个三角形 `(a,b,c)` 和 `(a,c,d)` 还原成四个节点编号，存入 `_Cells`。每帧调用一次 [Graphics.RenderMeshPrimitives](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Graphics.RenderMeshPrimitives.html)。顶点着色器按 `SV_InstanceID` 找到格子，按 `SV_VertexID` 从 `_Points` 取出当前角点，因此相邻格在变形后仍然共用边界。

### 验收

- 播放后，左上角应显示 **GPU Compute** 和 **GPU Instancing**。表面实例数为 `2 × (X × Y + X × Z + Y × Z)`。默认的 16 × 6 × 6 网格有 456 格，11 × 11 × 11 网格有 726 格。设备缺少计算着色器或实例化支持时，Console 会提示并回退到 DOTS 版。
- 按 **M**，在靠近橙色端的一格内按住左键移动。格子的两个三角形应一起变黄，松手后高亮消失，梁继续回弹。按**空格**暂停或继续。
- 只有按下鼠标时，CPU 才同步读回一次节点位置，按第 5.1 步做射线拾取。按住拖动时只更新选中的四个节点编号和位移，GPU 计算拉力。可在 `GpuSoftBody.ReadSurface` 设置断点验证读回次数。
