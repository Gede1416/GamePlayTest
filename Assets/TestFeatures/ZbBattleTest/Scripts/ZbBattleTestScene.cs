using System.Collections.Generic;
using UnityEngine;
using ZbBattleTest.Core;
using BigInteger = System.Numerics.BigInteger;

namespace ZbBattleTest
{
    public sealed class ZbBattleTestScene : MonoBehaviour
    {
        [SerializeField] private Camera battleCamera = null;
        [SerializeField] private SpriteRenderer heroSprite = null;
        [SerializeField] private SpriteRenderer monsterSprite = null;

        private static readonly Color HeroColor = new(0.32f, 0.82f, 0.95f);
        private static readonly Color MonsterColor = new(1f, 0.41f, 0.32f);
        private static readonly Color PanelColor = new(0.055f, 0.08f, 0.12f, 0.95f);

        private ZbBattleSession session;
        private UnitView hero;
        private UnitView monster;
        private string lastEvent;
        private double startedAt;

        private void Awake()
        {
            LogAdapter.Error = message => Debug.LogError(message);
            session = new ZbBattleSession(new BattleViewBridge(this));
            hero = new UnitView(heroSprite, "Hero", HeroColor);
            monster = new UnitView(monsterSprite, "Monster", MonsterColor);
            ResetBattle();
        }

        private void Update()
        {
            var now = Time.unscaledTimeAsDouble;
            if (session.IsRunning)
            {
                var elapsed = (long)((now - startedAt) * 1000);
                session.Advance(elapsed - session.ElapsedMs);
            }

            battleCamera.orthographicSize = Mathf.Max(3.8f, 5.4f / battleCamera.aspect);
            hero.Render(session.ElapsedMs, now);
            monster.Render(session.ElapsedMs, now);
        }

        private void OnGUI()
        {
            var scale = Mathf.Clamp(Mathf.Min(Screen.width / 720f, Screen.height / 400f), 0.65f, 1.5f);
            var originalMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            DrawRect(new Rect(16, 14, 296, 110), PanelColor);
            var status = session.Result switch
            {
                BattleResult.Win => "Hero wins",
                BattleResult.Lose => "Monster wins",
                BattleResult.Draw => "Draw",
                _ => session.IsRunning ? "In battle" : "Ready",
            };
            GUI.Label(new Rect(28, 22, 272, 22), $"ZB Battle Test    {status}    {session.ElapsedMs / 1000f:0.00}s");
            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && !session.IsRunning && session.Result == BattleResult.None;
            if (GUI.Button(new Rect(28, 53, 132, 27), "Start")) StartBattle();
            GUI.enabled = wasEnabled;
            if (GUI.Button(new Rect(168, 53, 132, 27), "Restart"))
            {
                ResetBattle();
                StartBattle();
            }
            GUI.Label(new Rect(28, 89, 272, 20), lastEvent);

            DrawUnitHud(hero, scale);
            DrawUnitHud(monster, scale);
            GUI.matrix = originalMatrix;
        }

        private void OnDestroy()
        {
            session?.Dispose();
        }

        private void ResetBattle()
        {
            session.Reset();
            hero.Reset(session.Hero);
            monster.Reset(session.Monster);
            lastEvent = "Ready to start";
        }

        private void StartBattle()
        {
            startedAt = Time.unscaledTimeAsDouble;
            session.Start();
            lastEvent = "Battle started";
        }

        private UnitView ViewFor(BattleUnitUuid id)
        {
            return hero.Id.Equals(id) ? hero : monster;
        }

        private void DrawUnitHud(UnitView view, float scale)
        {
            var screen = battleCamera.WorldToScreenPoint(view.Sprite.transform.position);
            var x = screen.x / scale - 51;
            var y = (Screen.height - screen.y) / scale - 57;
            DrawRect(new Rect(x, y, 102, 24), PanelColor);
            GUI.Label(new Rect(x + 5, y, 94, 19), $"{view.Name}  {view.Hp}/{view.MaxHp}");
            var ratio = view.MaxHp > 0 ? Mathf.Clamp01((float)((double)view.Hp / (double)view.MaxHp)) : 0f;
            DrawRect(new Rect(x + 5, y + 18, 92, 3), Color.gray);
            DrawRect(new Rect(x + 5, y + 18, 92 * ratio, 3), view.TeamColor);

            var timeLeft = view.DamageUntil - Time.unscaledTimeAsDouble;
            if (timeLeft > 0 && view.LastDamage > 0)
            {
                var damageY = y - 20 - (float)(0.65 - timeLeft) * 22;
                DrawRect(new Rect(x + 35, damageY, 44, 20), PanelColor);
                GUI.Label(new Rect(x + 41, damageY, 42, 20), $"-{view.LastDamage}");
            }
        }

        private static void DrawRect(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private sealed class UnitView
        {
            private const float TokenHeight = 0.4f;

            private readonly Vector3 normalScale;
            private Vector3 from;
            private Vector3 to;
            private long moveStart;
            private long moveEnd;
            private double castUntil;
            private double deadAt;

            public readonly SpriteRenderer Sprite;
            public readonly string Name;
            public readonly Color TeamColor;
            public BattleUnitUuid Id;
            public BigInteger Hp;
            public BigInteger MaxHp;
            public BigInteger LastDamage;
            public double DamageUntil;

            public UnitView(SpriteRenderer sprite, string name, Color teamColor)
            {
                Sprite = sprite;
                Name = name;
                TeamColor = teamColor;
                normalScale = sprite.transform.localScale;
            }

            public void Reset(BattleUnitData data)
            {
                Id = data.Uuid;
                Hp = data.Hp;
                MaxHp = data.BaseAttributeMap[(uint)AttributeId.MaxHp];
                LastDamage = 0;
                DamageUntil = 0;
                castUntil = 0;
                deadAt = -1;
                moveStart = 0;
                moveEnd = 0;
                from = to = CellPosition(data.X, data.Y);
                Sprite.flipX = false;
                Render(0, 0);
            }

            public void Move(int x, int y, int targetX, int targetY, long start, long end)
            {
                from = CellPosition(x, y);
                to = CellPosition(targetX, targetY);
                moveStart = start;
                moveEnd = end;
                if (x != targetX) Sprite.flipX = targetX < x;
            }

            public void Cast(double now) => castUntil = now + 0.18;

            public void SetHp(BigInteger hp, double now)
            {
                LastDamage = Hp - hp;
                Hp = hp;
                if (LastDamage > 0) DamageUntil = now + 0.65;
            }

            public void Die(double now)
            {
                deadAt = now;
            }

            public void Render(long elapsedMs, double now)
            {
                var progress = moveEnd > moveStart
                    ? Mathf.Clamp01((elapsedMs - moveStart) / (float)(moveEnd - moveStart))
                    : 1f;
                Sprite.transform.position = Vector3.Lerp(from, to, progress);
                Sprite.transform.localScale = now < castUntil ? normalScale * 1.13f : normalScale;
                var color = now < castUntil ? new Color(1f, 0.85f, 0.55f) : Color.white;
                if (deadAt >= 0)
                {
                    color.a = Mathf.Lerp(1f, 0.22f, (float)((now - deadAt) / 0.45));
                }
                Sprite.color = color;
            }

            private static Vector3 CellPosition(int x, int y)
            {
                return new Vector3(x + 0.5f - ZbBattleSession.Columns * 0.5f, TokenHeight,
                    y + 0.5f - ZbBattleSession.Rows * 0.5f);
            }
        }

        private sealed class BattleViewBridge : NullBridgeEvent
        {
            private readonly ZbBattleTestScene scene;

            public BattleViewBridge(ZbBattleTestScene scene)
            {
                this.scene = scene;
            }

            public override void OnMove(uint mapId, BattleUnitUuid unit, int x, int y,
                int targetX, int targetY, long start, long end)
            {
                scene.ViewFor(unit).Move(x, y, targetX, targetY, start, end);
            }

            public override void OnCastSkill(uint mapId, BattleUnitUuid unit, BattleUnitUuid target, uint skillId)
            {
                var view = scene.ViewFor(unit);
                view.Cast(Time.unscaledTimeAsDouble);
                scene.lastEvent = $"{view.Name} attacks";
            }

            public override void OnHpChange(uint mapId, BattleUnitUuid unit, BigInteger hp, bool forMonsterBonus,
                HpChangeArgs args)
            {
                scene.ViewFor(unit).SetHp(hp, Time.unscaledTimeAsDouble);
            }

            public override void OnMaxHpChange(uint mapId, BattleUnitUuid unit, BigInteger maxHp, bool forMonsterBonus)
            {
                scene.ViewFor(unit).MaxHp = maxHp;
            }

            public override void OnDead(uint mapId, BattleUnitUuid unit, BattleUnitUuid killer,
                List<BattleUnitUuid> attackerUuidList)
            {
                var view = scene.ViewFor(unit);
                view.Die(Time.unscaledTimeAsDouble);
                scene.lastEvent = $"{view.Name} defeated";
            }
        }
    }
}
