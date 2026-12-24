using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 전장 위에 겹쳐 그리는 표시: 우리 편 체력바와 적이 받은 피해 숫자
    public class CombatOverlay : HudPanel
    {
        const float Every = 0.35f, Life = 0.85f, Rise = 52f;
        // 적 최대 체력의 이만큼을 한 번에 깎으면 큰 피해로 친다
        const float Heavy = 0.25f;
        const int MaxNumbers = 40;
        const float MechHeight = 2.8f, LowHp = 0.35f, Margin = 40f;

        sealed class Bar
        {
            public VisualElement box, fill;
            public float ratio = -1f;
        }

        sealed class Wound
        {
            public Enemy enemy;
            public float hp, pending, next;
            public Vector3 at;
            public int frame;
        }

        readonly VisualElement barLayer, numberLayer;
        readonly List<Bar> bars = new List<Bar>();
        readonly List<Wound> wounds = new List<Wound>();
        readonly Dictionary<Enemy, Wound> woundOf = new Dictionary<Enemy, Wound>();
        readonly List<(Label label, Vector3 at, float born, float drift, float size)> numbers = new List<(Label, Vector3, float, float, float)>();
        readonly Stack<Label> spare = new Stack<Label>();
        GameSession seen;
        Camera cam;
        int used;
        float side = 1f;

        public CombatOverlay(GameHud hud) : base(hud)
        {
            barLayer = hud.Root.Q("bars");
            numberLayer = hud.Root.Q("popups");
        }

        // 카메라를 따라가야 하므로 매 프레임 그린다
        public void Draw()
        {
            if (seen != S)
            {
                seen = S;
                wounds.Clear();
                woundOf.Clear();
                while (numbers.Count > 0) Recycle(numbers.Count - 1);
            }
            cam = Camera.main;
            DrawBars();
            TrackEnemies();
            DrawNumbers();
        }

        void DrawBars()
        {
            used = 0;
            var stage = Game.View.Stage;
            foreach (var m in St.mechs)
            {
                var at = new Vector3(m.x, 0f, m.z);
                at.y = stage.TopAt(at) + MechHeight;
                PutBar(at, m.hp / m.maxHp, true);
            }
            foreach (var b in St.buildings)
            {
                if (!b.Built || b.harm <= 0f) continue;
                var (w, h) = ColonyMap.SizeOf(b.type);
                PutBar(stage.CenterOf(b) + Above(Mathf.Min(w, h)), 1f - b.harm / S.Lab.MaxHpOf(b), false);
            }
            foreach (var m in St.miners)
                if (m.Built && m.harm > 0f)
                    PutBar(stage.AreaCenter(m.gx, m.gy, ColonyMap.MinerSize, ColonyMap.MinerSize) + Above(ColonyMap.MinerSize), 1f - m.harm / S.Lab.MaxHpOf(m), false);
            if (!St.hqLost && St.hp < S.Lab.HqMaxHp) PutBar(stage.Hq + Above(ColonyMap.HqSize), St.hp / S.Lab.HqMaxHp, false);
            for (int i = used; i < bars.Count; i++) Show(bars[i].box, false);
        }

        // 넓은 건물일수록 모델도 높다
        static Vector3 Above(int cells) => Vector3.up * (1.5f + cells);

        void PutBar(Vector3 at, float ratio, bool mech)
        {
            var sp = cam.WorldToScreenPoint(at);
            if (sp.z <= 0f || sp.x < -Margin || sp.x > Screen.width + Margin || sp.y < -Margin || sp.y > Screen.height + Margin) return;
            if (used == bars.Count)
            {
                var box = Box(barLayer, "gauge hp-bar");
                box.usageHints = UsageHints.DynamicTransform;
                bars.Add(new Bar { box = box, fill = Box(box, "gauge-fill") });
            }
            var bar = bars[used++];
            Show(bar.box, true);
            bar.box.EnableInClassList("hp-bar-mech", mech);
            ratio = Mathf.Clamp01(ratio);
            if (bar.ratio != ratio)
            {
                bar.ratio = ratio;
                bar.fill.style.width = Length.Percent(100f * ratio);
                bar.box.EnableInClassList("low", ratio < LowHp);
            }
            var p = hud.ToPanel(sp);
            bar.box.style.translate = new Translate(p.x, p.y);
        }

        void TrackEnemies()
        {
            int frame = Time.frameCount;
            foreach (var e in St.enemies)
            {
                if (!woundOf.TryGetValue(e, out var w))
                {
                    woundOf[e] = w = new Wound { enemy = e, hp = e.hp };
                    wounds.Add(w);
                }
                w.frame = frame;
                w.at = Game.View.Monsters.AimPoint(e);
                Hurt(w);
                if (w.pending < 1f || Time.time < w.next || numbers.Count >= MaxNumbers) continue;
                Spawn(w, false);
                // 숫자는 내림해서 보이므로 1 미만은 다음 숫자로 넘긴다
                w.pending -= Mathf.Floor(w.pending);
                w.next = Time.time + Every;
            }
            for (int i = wounds.Count - 1; i >= 0; i--)
            {
                var w = wounds[i];
                if (w.frame == frame) continue;
                // 체력이 남은 채 사라진 적은 죽은 것이 아니라 본부에 부딪힌 것이다
                if (w.enemy.hp <= 0f)
                {
                    Hurt(w);
                    if (w.pending >= 1f)
                    {
                        if (numbers.Count >= MaxNumbers) Recycle(0);
                        Spawn(w, true);
                    }
                }
                woundOf.Remove(w.enemy);
                wounds.RemoveAt(i);
            }
        }

        static void Hurt(Wound w)
        {
            float hp = Mathf.Max(w.enemy.hp, 0f);
            if (hp < w.hp) w.pending += w.hp - hp;
            w.hp = hp;
        }

        void Spawn(Wound w, bool kill)
        {
            var label = spare.Count > 0 ? spare.Pop() : new Label { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            label.AddToClassList("damage");
            float share = w.pending / w.enemy.maxHp;
            label.EnableInClassList("heavy", !kill && share >= Heavy);
            label.EnableInClassList("kill", kill);
            label.style.rotate = new Rotate(kill ? Random.Range(-9f, 9f) : 0f);
            label.text = Num(w.pending);
            numberLayer.Add(label);
            // 연달아 뜨는 숫자가 한 줄로 겹치지 않게 양옆으로 번갈아 흩는다
            side = -side;
            numbers.Add((label, w.at, Time.time, side * Random.Range(10f, 30f), kill ? 1f : Mathf.Lerp(0.9f, 1.35f, share / Heavy)));
        }

        void Recycle(int i)
        {
            var label = numbers[i].label;
            label.RemoveFromHierarchy();
            spare.Push(label);
            numbers.RemoveAt(i);
        }

        void DrawNumbers()
        {
            for (int i = numbers.Count - 1; i >= 0; i--)
            {
                var (label, at, born, drift, size) = numbers[i];
                float age = Time.time - born;
                if (age >= Life)
                {
                    Recycle(i);
                    continue;
                }
                var sp = cam.WorldToScreenPoint(at);
                if (sp.z > 0f) FloatMotion.Pose(label, hud.ToPanel(sp), age, Life, Rise, drift, size);
                else label.style.opacity = 0f;
            }
        }
    }
}
