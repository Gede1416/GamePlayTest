# ZB 战斗测试场

在 Unity 打开 `ZbBattleTestScene.unity` 并进入 Play Mode。点击 **Start** 开始英雄对怪物的离线单挑，点击 **Restart** 可以在对局中或结算后立即重开。战斗时间、血条、伤害数字和胜负都来自本地战斗实例。

- `Scripts/ZbBattleSession.cs` 定义出生格和单位属性，沿用 ZB 客户端的副本建场与毫秒调度流程。
- `Core/LocalBattleData.cs` 提供手写的技能、效果、公式参数和地图坐标类型。本场使用单段伤害普攻。
- `Core/Aot` 和 `Core/Hot` 来自 `zb-common/battle_code/CommonServer`。`Core/ClientRandom` 来自 `zb-client/client/Assets/Libs/KitCore/Scripts/Basic/RandomUtil`。移植将外部配置、地图传输类型和日志入口接到本地实现。
- `Art` 使用 ZB 客户端的灵境地面与两个角色图标。地面贴图在本场设置为 Full Rect，以便按 10×6 的逻辑地图显示。