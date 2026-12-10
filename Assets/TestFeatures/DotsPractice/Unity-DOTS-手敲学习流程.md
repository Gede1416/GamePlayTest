# Unity DOTS 手敲课｜让一批巡逻单位移动，到时退场

> 适用版本 Unity 2022.3.62f1c1 · Entities 1.0.11｜6 次练习，每次约 25–45 分钟｜状态：待手敲

**游戏问题**　场上有三个单位，只有两个带速度。怎样让同一个系统移动这两个单位？把运算交给工作线程后，怎样让寿命耗尽的单位安全退场？

**学完能够**　闭卷画出从场景配置到运行时数据的 API 树；给出一个功能时，能选出数据类型、查询条件、读写权限和执行时机；能在 Unity 里拿到验证自己判断的证据。

先扫一遍第 3 节，再每次只做第 4 节的一课。先写下预测，再手敲、播放、观察。方法体留给你完成，参考结果集中在第 8 节。

## 1. 教材依据与范围

用同一组巡逻单位串起 ECS、C# Job System 和 Burst。前四课通过 **Entities Hierarchy → 选中运行时实体 → Inspector 看组件值** 观察，空物体就够用。练习只需要项目现有的 Entities 包。[Unity Entities 1.0 手册](https://docs.unity.cn/Packages/com.unity.entities@1.0/manual/index.html)

## 2. 前置知识与统一约定

| 项目 | 本课约定 |
| --- | --- |
| 起点 | 打开 [PatrolLab 练习场景](DotsPractice/Scenes/PatrolLab.unity)。各课脚本统一放在 DotsPractice/Scripts，第 3 课创建的 SubScene 保存在 DotsPractice/Scenes 下 |
| 类型命名 | 脚本放在 DotsPractice 命名空间。项目已有同名战斗类 Entity，声明 ECS 实体变量时用 Unity.Entities.Entity 或让 var 推断 |
| 坐标 | 单位都是无父对象的根实体，地面是 XZ，速度单位 m/s，时间单位秒 |
| 数据 | 三个单位都带空标签 PatrolTag。A 在 (0,0,0)，速度 (2,0,0)；B 在 (0,0,4)，速度 (0,0,-1)；C 在 (4,0,0)，省略速度组件 |
| 观察 | 播放后打开 Window → Entities → Hierarchy，选默认运行时 World。按 PatrolTag 筛选，或按各自起点辨认 A/B/C |
| 练习节奏 | 前两课手动造数据，第 3 课切换到场景烘焙。第 4 课替换移动循环，全程只保留一个位置写入者 |

## 3. API 树｜从“我现在要做什么”找到入口

树枝按操作职责组织。顺着一条枝读，例如“我要每帧移动符合条件的单位”就从系统读到查询，再读到可写的位置。

```text
Unity DOTS
├─ 数据放在哪儿？                                      第 1 课
│  └─ World → EntityManager
│     ├─ CreateEntity → Entity（该 World 中的句柄）
│     ├─ AddComponentData / GetComponentData / SetComponentData
│     └─ IComponentData → PatrolTag、PatrolVelocity、LocalTransform
├─ 谁每帧处理这些数据？                                第 2 课
│  └─ ISystem → OnCreate / OnUpdate(ref SystemState)
│     ├─ SystemState.RequireForUpdate<PatrolTag>()
│     ├─ SystemAPI.Query → WithAll<PatrolTag> → RefRO / RefRW
│     └─ SystemAPI.Time.DeltaTime
├─ Inspector 中的配置怎样变成上述数据？                 第 3 课
│  └─ SubScene → MonoBehaviour 配置 → Baker<T>.Bake
│     └─ GetEntity(TransformUsageFlags.Dynamic) → AddComponent
├─ 谁可以并行处理？                                    第 4 课
│  ├─ IJobEntity → Execute(ref ..., in ...) → ScheduleParallel
│  ├─ SystemState.Dependency → JobHandle（调度的依赖）
│  └─ BurstCompile（编译计算代码）
├─ 如何在遍历后销毁实体？                              第 5 课
│  └─ EndSimulationEntityCommandBufferSystem.Singleton
│     └─ CreateCommandBuffer → EntityCommandBuffer.DestroyEntity → 组末回放
└─ 如何读项目里的群集模拟？                            第 6 课
   └─ World → EntityArchetype / EntityQuery → NativeArray
      └─ IJobParallelFor → Schedule → Complete → 写回组件 → Dispose
```

**存储关系**　一个 World 内，每个实体拥有一组组件类型。组件类型组合相同的实体属于同一个 Archetype，数据分块保存在 Chunk 中。Query 按条件匹配这些数据。因此 C 缺少速度会改变它能命中哪些查询；把 A 的速度数值设为零则保留原来的组件组合。

## 4. 实现任务

### 第 1 课 · 用 EntityManager 造数据，再读回来

**手敲文件**　先在 [PatrolData.cs](DotsPractice/Scripts/PatrolData.cs) 定义两个 struct，再补全 [PatrolBootstrap.cs](DotsPractice/Scripts/PatrolBootstrap.cs) 的 Start。练习场景里的 PatrolBootstrap 物体已挂好入口脚本；首次播放时，巡逻实体数量为零，完成本课后应为三个。

1. 写下 `PatrolTag : IComponentData` 和 `PatrolVelocity : IComponentData`。标签不放字段，速度只放一个 `float3 Value`。对应命名空间为 Unity.Entities 和 Unity.Mathematics。
2. 在 Bootstrap 的 Start 中取得 `World.DefaultGameObjectInjectionWorld.EntityManager`。先只造 A，用 `CreateEntity()` 拿句柄，依次添加标签、速度、位置。用 `Unity.Transforms.LocalTransform.FromPosition(...)` 构造位置，它会初始化旋转和缩放。
3. 用 `GetComponentData<PatrolVelocity>(a)` 读回速度到局部变量，把 x 改成 4，再读一次实体。预测这次读到几。接着用 `SetComponentData(a, value)` 写回，再读一次。记录两次结果，把速度恢复到 2。
4. 用相同方式造 B 和 C。C 只加标签和位置。播放并暂停，在三个实体上分别找到这些数据。

**过关证据**　记下三者的组件组合，以及改局部变量和写回实体后的两次读数。此时坐标应保持不变。

### 第 2 课 · 写一个只命中 A、B 的移动系统

**手敲文件**　PatrolMoveSystem.cs。写 `public partial struct PatrolMoveSystem : ISystem`。系统由默认 World 创建，把脚本放进工程即可。

1. 在 `public void OnCreate(ref SystemState state)` 中调用 `state.RequireForUpdate<PatrolTag>()`。预测场景中没有巡逻单位时系统会怎样。
2. 在 `public void OnUpdate(ref SystemState state)` 中手敲查询头，再自己补循环体。循环头中的顺序就是解构顺序。

```csharp
foreach (var (pose, velocity) in
         SystemAPI.Query<RefRW<LocalTransform>, RefRO<PatrolVelocity>>()
                  .WithAll<PatrolTag>())
```

3. 只写 `pose.ValueRW.Position`，只读 `velocity.ValueRO.Value`。每次更新的位移是“速度 × 本次步长”。先临时用固定练习值 0.5f 验一次单步，再换回 `SystemAPI.Time.DeltaTime`。单步时先暂停并记下当前位置，再点工具栏 Step 一次，比前后差值。
4. 临时把 A 的速度清零。观察 A 和 C 都静止时，怎样通过检查组件区分原因。恢复 A 的速度。

**过关证据**　写出查询所需的三个类型，以及循环对每个类型的访问方式。[SystemAPI.Query 官方示例](https://docs.unity.cn/Packages/com.unity.entities@1.0/manual/systems-systemapi-query.html)

### 第 3 课 · 把造数入口换成 SubScene 和 Baker

**手敲文件**　PatrolAuthoring.cs。目标是保持第 2 课的系统原样，把起点和速度交给 Inspector 配置。

1. 停止播放，禁用 PatrolBootstrap。在练习场景 Hierarchy 的创建菜单中选 New Sub Scene → Empty Scene。把 A、B、C 三个空物体建在这个 SubScene 下，按第 2 节设置 Transform。
2. 写 `PatrolAuthoring : MonoBehaviour`，提供 `bool HasVelocity` 与 `Vector3 Velocity`。挂到三个物体上，只给 A、B 勾选 HasVelocity。
3. 在同一文件写一个继承 `Baker<PatrolAuthoring>` 的类，重写 `public override void Bake(PatrolAuthoring authoring)`。先取 `GetEntity(TransformUsageFlags.Dynamic)`，再给它加 PatrolTag。勾选时才把速度三分量写入 PatrolVelocity。Dynamic 让内置变换烘焙提供 LocalTransform。
4. 保存主场景和 SubScene，播放并复验上课的查询。退出播放，把 B 的 z 速度改为 +1 再播放，观察方向，然后改回 −1。

**过关证据**　默认 World 里仍有三个带标签的运行时实体；只改 Inspector 配置就让 B 反向。[Baker 的职责与依赖跟踪](https://docs.unity.cn/Packages/com.unity.entities@1.0/manual/baking-baker-overview.html)

### 第 4 课 · 把同一个移动公式搬进并行 Job

**手敲文件**　PatrolMoveJob.cs；修改 PatrolMoveSystem.OnUpdate。先保留第 2 课的单步差值作基线。

1. 写带 `[BurstCompile]` 和 `[WithAll(typeof(PatrolTag))]` 的 `partial struct PatrolMoveJob : IJobEntity`，添加 `public float DeltaTime`。BurstCompile 来自 Unity.Burst。
2. 手敲 `void Execute(ref LocalTransform pose, in PatrolVelocity velocity)`。将原来的位移计算搬过来。观察此处可以直接访问结构体字段。
3. 用一次调度替换原来的 foreach。系统在主线程取步长，作为字段传入 Job。依赖关系写成 `state.Dependency = job.ScheduleParallel(state.Dependency)`。
4. 重做 0.5 秒单步实验，再恢复真实步长。打开 Profiler 的 CPU Timeline，观察启用 Jobs 后的调度；三个单位主要用于比对正确性，性能数据要记录实体数量才有意义。

**过关证据**　A、B 的单步位移与第 2 课相同，C 仍不动。能分别指出“选中谁”“允许写谁”“谁安排并行”“谁编译”的代码位置。[IJobEntity 参数与查询规则](https://docs.unity.cn/Packages/com.unity.entities@1.0/manual/iterating-data-ijobentity.html)

### 第 5 课 · 寿命到零时记录销毁命令

**手敲文件**　PatrolLifetimeSystem.cs；扩充 PatrolData 和 Baker。仅给 A 配置 2 秒寿命，方便观察 B、C 作对照。

1. 定义 `PatrolLifetime : IComponentData`，用 float Remaining 保存剩余秒数。在 Authoring 加寿命字段，约定正值才烘焙该组件。B、C 的配置填 0。
2. 新建 partial ISystem，标记 `[UpdateAfter(typeof(PatrolMoveSystem))]`，让同组更新顺序清楚。在 OnUpdate 中取 `SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>()`，调用 `CreateCommandBuffer(state.WorldUnmanaged)`。
3. 这次在主线程遍历 `SystemAPI.Query<RefRW<PatrolLifetime>>().WithAll<PatrolTag>().WithEntityAccess()`。解构出寿命和最后一个元素 entity。每帧减去 DeltaTime，剩余值小于等于 0 时调用 `ecb.DestroyEntity(entity)`。
4. 在记录销毁命令之后、退出本轮循环之前设断点。用 `state.EntityManager.Exists(entity)` 检查句柄。继续运行，越过本次 Simulation 组末的回放，再到 Hierarchy 检查 A。这个 ECB 的回放和释放都由提供它的系统负责。

**过关证据**　分别记录“已排入命令”和“已回放”两个时刻的结果，并核对存活单位。[自动回放 ECB](https://docs.unity.cn/Packages/com.unity.entities@1.0/manual/systems-entity-command-buffer-automatic-playback.html)

### 第 6 课 · 用同一张 API 树读懂项目里的 Boids

先自己写一个 2 元素小实验，再打开项目实现对照。可以在第 1 课的临时 Bootstrap 里单独做，测试时禁用原造数逻辑。

1. 创建两份长度为 2 的 `NativeArray<float>`（Allocator.TempJob），Previous 初值为 [1, 3]。手敲 `struct NeighborJob : IJobParallelFor`，将 Previous 标为 [ReadOnly]，写入 Next。规则为 Next[i] 等于自己的旧值加上另一项旧值。
2. 调用 `Schedule(2, 1)`，对返回的 JobHandle 调 `Complete()`，在主线程读回 Next，最后 Dispose 两份数组。分别记录输入和输出。思考如果两项都在同一数组中边读边写，第二次读取可能看到什么。
3. 打开项目的 [DotsBoidsDemo.cs](BoidsComparison/Scripts/DotsBoidsDemo.cs)，在 OnEnable、FixedUpdate 和 OnDisable 中找出 World 的创建、组件快照、Job 完成、结果写回和资源释放。再打开 [DotsBoidStep.cs](BoidsComparison/Scripts/DotsBoidStep.cs)，找出每个 Execute 读哪些邻居、写哪个下标。

**过关证据**　闭卷画出 Boids 一个模拟步的数据流，圈出工作线程计算结束后，主线程第一次需要结果的地方。说明为什么巡逻移动可以按实体就地写位置，而邻居计算需要同一步的输入快照。

## 5. 错误场景与定位

| 现象 | 优先检查 | 最小验证 |
| --- | --- | --- |
| 能找到实体，系统却没移动它 | World、PatrolTag、PatrolVelocity、LocalTransform | 在默认 World 选中 C，给它烘焙非零速度，再观察是否进入查询 |
| 切换到 Baker 后有六个巡逻单位 | 两个造数入口同时启用 | 禁用 Bootstrap，再进入一次播放 |
| 切到 Job 后移动快一倍 | 同一帧有两个位置写入者 | 搜索位移公式，核对 OnUpdate 只调度一次 |
| 调试器提示 Entity 类型无法转换 | 工程中的战斗实体类同名 | 把显式声明改为 Unity.Entities.Entity |
| A 排入销毁命令后还能被查到 | 断点位于回放之前 | 继续运行，下一帧检查默认 World |

## 6. 思考题

1. A 的速度设为零与 C 缺少速度，对“实体是否匹配查询”和“位置是否改变”各有什么影响？
2. 烘焙后修改运行时的 PatrolVelocity，谁会读到新值？下次重新进播放时，初值由哪里提供？
3. 把 Execute 的速度参数从 in 写成 ref，相当于向调度器声明了什么权限？其他读取速度的 Job 可能受什么影响？
4. 第 5 课为何能在主线程记录销毁命令？第 6 课为何要在主线程读取 Next 之前完成 Job？

## 7. 整节 TODO

- [ ] 能从空场景造出 A、B、C，并完成“读副本 → 修改 → 写回”的实验。
- [ ] 手敲主线程查询，记录固定步长下三个单位的位移。
- [ ] 通过 SubScene 烘焙复现初始数据，改一次 Inspector 并观察结果。
- [ ] 改用 IJobEntity 后，按同一输入复验位移。
- [ ] 让 A 延迟销毁，留下 B、C。
- [ ] 完成双数组实验，闭卷画出巡逻和 Boids 两条 API 路径。

## 8. 运行与验收

每课等待 Unity 编译完成，在 PatrolLab 点 Play。先检查 Console，再看默认 World。单步对照使用临时固定步长时，每点一次 Step 只比较这一帧的前后位置。到第 5 课时恢复真实 DeltaTime，寿命按累计模拟时间验收。

| 检查 | 预期 | 我的实测 |
| --- | --- | --- |
| 1 · 写回 | A 两次读回的 x 速度依次为 2、4；恢复后为 2 | 待填 |
| 2 · 主线程，步长 0.5 | A 位移 (+1,0,0)，B 位移 (0,0,−0.5)，C 位移为零 | 待填 |
| 3 · 烘焙 | 三个标签实体；B 的 z 速度改为 +1 后，单步 z 位移变为正 | 待填 |
| 4 · 并行，步长 0.5 | 三个结果与第 2 课相同 | 待填 |
| 5 · 回放 | 记录命令时 A 仍存在；累计时间达到 2 秒的那次回放后，留下 B、C | 待填 |
| 6 · 快照 | Previous 保持 [1,3]，Next 为 [4,4]；Console 无原生容器安全错误 | 待填 |

## 9. 复习速查

| 我手头有什么 | 下一步选哪个 API |
| --- | --- |
| 已知一个实体，要在主线程拿一份组件值 | EntityManager.GetComponentData；改副本后用 SetComponentData 写回 |
| 只知道组件组合，要更新所有匹配实体 | SystemAPI.Query，写位置用 RefRW，只读速度用 RefRO |
| 编辑器中有配置，要得到运行时组件 | Baker.GetEntity 取目标，Baker.AddComponent 写初值 |
| 每个实体可独立运算 | IJobEntity.Execute 描述单个实体，ScheduleParallel 提交批量工作 |
| 遍历中决定让实体退场 | WithEntityAccess 取句柄，ECB.DestroyEntity 记录命令 |
| 每一项要读其他项的旧值 | NativeArray 快照配合 IJobParallelFor，用独立输出数组收集下一步 |

## 10. 学习记录

| 日期 / 课次 | 我的预测 | 观察到的数值或实体数 | 我改了哪一行，为什么 | 状态 |
| --- | --- | --- | --- | --- |
| 2026-11-27 / 第 1 课首验 |  | Unity 日志中 A 从 (2,0,0) 直接写为 (4,4,4)，B、C 均读到 (2,0,0) | 待手敲：补 A 的副本对照与复位，校正 B、C 的初值和组件组合 | 待复验 |
| 第 __ 课 |  |  |  | 待练习 |

结课自测：合上文档，用“配置 → 烘焙 → 组件 → 查询 → Job → 回放”讲一遍 A 的一生。每个箭头写出你手敲过的一个 API，然后用第 8 节的一个实测值证明这一步确实发生了。
