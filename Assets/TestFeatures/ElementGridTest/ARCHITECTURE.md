# 五属性棋盘架构说明

从 [ElementBoard.cs](ElementBoard.cs) 的 `Step()` 读起，可以串起整个测试场。一个 ECS 实体保存整张棋盘，Burst Job 计算下一步的五项属性，渲染器把结果画成色带。自动运行和手动单步都走这个入口。场景操作见 [README](README.md)。

## 三份地块数据各管什么

| 数据 | 谁写入 | 什么时候读取 |
|---|---|---|
| [ElementMap](ElementMap.cs) 的 `Tile[] tiles` | [地图 Inspector](Editor/ElementMapEditor.cs) 重新生成或用笔刷设值；保存时写入地图资源 | 开始播放或恢复地图时，`ResetBoard(true)` 把各格初值复制到运行时棋盘。未指定地图时用随机值初始化 |
| 棋盘实体的 `DynamicBuffer<Tile>` | `ElementBoard` 在初始化、单步完成或选区改值时写入 | 模拟读取步首状态；界面和渲染读取最近一次写入的状态 |
| `ElementBoard.next`（`NativeArray<Tile>`） | [SpreadJob](SpreadJob.cs) 累加各来源的份额，再逐格结算 | Job 完成后把结果复制回实体缓冲区；数组保留到下一步复用 |

三处都用同一个值类型 [Tile](Tile.cs)，字段为水、火、木、风、电。格子按行连续排列，索引为 `行 × width + 列`。列对应世界 X，行对应世界 Z。这样判定四邻只需下标和边界检查，无须逐格查询实体或场景对象。

## 跟一次单步

1. **触发。** 连续运行时，`Update()` 每累计 0.25 秒调用一次 `Step()`；点击「单步」会暂停连续运行并立即调用它。`Tiles.AsNativeArray()` 给 Job 提供当前缓冲区的只读视图。
2. **分给四邻。** `SpreadJob.Execute()` 把水、木、风复制到结果数组，火和电从零开始累加。每个源格按步首数据判断哪些邻格有水、哪些有木，分别计算电和火的份额。**源格始终占一份**。输入与结果分开，因此刚收到的份额在这一步不会继续向外传播。
3. **格内反应。** 全图传播结束后，Job 才对结果中的每格调用 `Tile.React()`。顺序是熄火 → 养木 → 有木时限制电值并判断引燃、燃木与助燃 → 火生风 → 电衰减。风对传播速度的影响在上一步处理，因为它需要知道邻格是否有木。
4. **提交和显示。** `Schedule().Complete()` 等待这个 Job 完成，随后 `tiles.CopyFrom(next)`、步数加一，最后 `RefreshColors()`。当前实现使用一个顺序执行的 `IJob`，多个源格可以依次向同一目标格累加。

例如，一行三格中只有中央有 90 电，左右各有水，三格均无木。传播结束时三格各得 30，本步完成后界面显示的却是 **29.5 / 29.5 / 29.5**，因为每格随后衰减了 0.5。排查均分时可像 [规则测试](Tests/ElementGridTests.cs) 那样关闭 Job 的 `react`，单看传播结果。

## 按属性查找规则

跨格规则在 [SpreadJob.cs](SpreadJob.cs)，同一格内的反应在 [Tile.cs](Tile.cs)。下表按属性归类；实际结算顺序见上节。

| 属性 | 功能与方法 | 规则之间的调用关系 |
|---|---|---|
| 水 | 导电 `ConductElectricity`、养木 `GrowWood`、熄火 `ExtinguishFire` | 导电只检查邻格是否有水。格内先用水熄火，养木再用剩下的水。 |
| 火 | 燃木 `BurnWood`、生风 `GenerateWind`、扩散 `SpreadFire` | 燃木把基础燃木量和助燃量一起转为火，生风消耗结算后剩余的一部分火。 |
| 木 | 吸水 `AbsorbWater`、断电 `LimitCharge` | 养木调用吸水，以实际扣除的水量增加木值。一次交换只扣一次水。 |
| 风 | 移火 `TryAccelerateFireSpread`、助燃 `FanFlames` | 移火消耗风，让火在常规扩散的间隔步也可传播；助燃消耗风，增加本格本次燃木量。 |
| 电 | 渐弱 `DecayCharge`、引燃 `IgniteWood` | 有木无火且电量足够时先引燃；电的自然衰减在格内结算最后执行。 |

## 从数值到画面

[测试场景](ElementGrid.unity) 为 `ElementBoard` 绑定了正交相机、测试用 URP 资源、网格和材质。`OnEnable()` 暂时切换当前质量档的渲染管线，创建独立 ECS World 和棋盘实体，并通过 [InstanceBatch](../DotsInstancing/Scripts/InstanceBatch.cs) 建立一个 `BatchRendererGroup` 批次。默认棋盘的 32 × 24 个地块共用一张网格和一个材质，对应 **3,840 个色带实例**。

每格的五个实例从左到右对应水、火、木、风、电。实例矩阵 `_Pose` 在初始化时写一次；单步、改值或切换视图时，`RefreshColors()` 根据整张棋盘重算 `_Tint`，由 `WriteColors()` 上传。[实例着色器](../DotsInstancing/Shaders/InstanceColor.shader) 读取每个实例的矩阵和颜色。三种模式复用同一批实例：

| 模式 | 同一格的五条色带如何取色 |
|---|---|
| 分层 | 各取自己的属性色，亮度按 `值 / (值 + 12)` 增长 |
| 混合 | 五条都取同一个混合色，各属性颜色的权重为 `该属性值 / (五项总值 + 12)` |
| 单独 | 五条都用当前选中属性的颜色和亮度 |

## 编辑与退出

编辑器笔刷把指定通道**设为**笔刷值，并记录 Undo。运行时框选则把鼠标位置映射到 XZ 平面的格子，`EditSelection()` 遍历包含两个端点的矩形，在所选通道上**加上**变化量，最低为零。它只改实体缓冲区并刷新颜色，不推进步数，也不会覆盖地图资源。

`OnDisable()` 释放实例批次、颜色数组和结算数组，检查 World 仍存在后再释放，最后恢复进入测试场前的渲染管线。改四邻传播看 `SpreadJob`，改单格反应看 `Tile.React()`，只改显示方式则看 `ElementBoard.RefreshColors()`。
