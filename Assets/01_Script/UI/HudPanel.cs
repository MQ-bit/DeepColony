using System;
using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // HUD 묶음 하나. 요소를 만들고, 갱신할 때 다시 부를 일을 모아 둔다
    public abstract class HudPanel
    {
        protected readonly GameHud hud;
        readonly List<Action> binds = new List<Action>();

        protected HudPanel(GameHud hud) => this.hud = hud;

        protected GameBootstrap Game => hud.Game;
        protected GameSession S => hud.Game.Session;
        protected GameState St => hud.Game.Session.State;
        protected GameConfig C => hud.Game.Session.Config;
        protected bool Threatened => St.phase == Phase.Alarm || St.phase == Phase.Combat;

        public virtual void Refresh()
        {
            foreach (var bind in binds) bind();
        }

        /// <summary>지금 한 번 실행하고, 갱신할 때마다 다시 실행한다.</summary>
        protected void Bind(Action update)
        {
            binds.Add(update);
            update();
        }

        /// <summary>parent를 비우고 다시 만든다. 앞서 묶어 둔 갱신도 함께 버린다.</summary>
        protected void Rebuild(VisualElement parent, Action build)
        {
            binds.Clear();
            parent.Clear();
            build();
        }

        protected static VisualElement Box(VisualElement parent, string classes, PickingMode picking = PickingMode.Ignore)
        {
            var e = new VisualElement { pickingMode = picking };
            foreach (var c in classes.Split(' ')) e.AddToClassList(c);
            parent.Add(e);
            return e;
        }

        protected static VisualElement Icon(VisualElement parent, string name) => Box(parent, $"icon icon-{name}");

        protected static VisualElement Thumb(VisualElement parent, string name) => Box(parent, $"thumb thumb-{name}");

        protected static void Show(VisualElement e, bool on) => e.EnableInClassList("hidden", !on);

        protected Label Text(VisualElement parent, string classes, Func<string> text)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            foreach (var c in classes.Split(' ')) label.AddToClassList(c);
            parent.Add(label);
            Bind(() => label.text = text());
            return label;
        }

        protected Button Slot(VisualElement parent, string classes, Action click, Func<bool> can = null)
        {
            var b = new Button();
            // Button.clicked는 보조키가 눌려 있으면 오지 않는다. Shift는 메카 추가 선택에 쓰는 키다
            b.RegisterCallback<ClickEvent>(_ => { SoundManager.Play(Sfx.Click); click(); hud.Refresh(); });
            // 포커스가 남으면 카메라용 Space 키가 방금 누른 버튼을 다시 누른다
            b.focusable = false;
            b.ClearClassList();
            b.AddToClassList("slot");
            foreach (var c in classes.Split(' ')) b.AddToClassList(c);
            parent.Add(b);
            if (can != null) Bind(() => b.SetEnabled(can()));
            return b;
        }

        protected Button Act(VisualElement parent, string icon, Func<string> text, Action click, Func<bool> can = null)
        {
            var b = Slot(parent, "act", click, can);
            Icon(b, icon);
            Text(b, "act-text", text);
            return b;
        }

        /// <summary>이름과 값이 붙은 수치 한 칸. tone은 얻는 값이면 gain, 드는 값이면 cost, 귀한 것이면 rare.</summary>
        protected VisualElement Chip(VisualElement row, string name, Func<string> value, string tone = "plain")
        {
            var stat = Box(row, "stat");
            Text(stat, "stat-name", () => name);
            Text(stat, "stat-value " + tone, value);
            return stat;
        }

        protected void Gauge(VisualElement parent, string classes, Func<float> ratio, Func<string> text = null)
        {
            var gauge = Box(parent, "gauge " + classes);
            var fill = Box(gauge, "gauge-fill");
            if (text != null) Text(gauge, "gauge-text", text);
            Bind(() =>
            {
                float r = Mathf.Clamp01(ratio());
                fill.style.width = Length.Percent(100f * r);
                gauge.EnableInClassList("low", text != null && r < 0.35f);
            });
        }

        /// <summary>besides를 주면 말풍선을 그 왼쪽에 띄워 아랫줄을 가리지 않는다.</summary>
        protected void Tip(VisualElement e, Func<string> text, VisualElement besides = null) => hud.Tooltip.Attach(e, text, besides);

        /// <summary>설명 글 아래에 수치 칸(Fact)을 붙인 말풍선.</summary>
        protected void Tip(VisualElement e, Func<string> text, Func<(string, string, string)[]> facts, VisualElement besides = null) => hud.Tooltip.Attach(e, text, besides, facts);

        /// <summary>말풍선의 수치 한 칸. tone은 얻는 값이면 gain, 드는 값이면 cost, 귀한 것이면 rare. value가 null이면 감춘다.</summary>
        protected static (string, string, string) Fact(string name, string value, string tone = "plain") => (name, value, tone);

        protected void Prices(VisualElement parent, float ore, int crystal = 0, int power = 0, int crew = 0)
        {
            var row = Box(parent, "prices");
            Price(row, "ore", () => ore, () => St.ore < ore);
            Price(row, "crystal", () => crystal, () => St.crystals < crystal);
            Price(row, "power", () => power, () => S.Power.PowerSupply - S.Power.PowerCommitted() < power);
            Price(row, "crew", () => crew, () => S.Crew.IdleCrew < crew);
        }

        // 0이면 감춘다
        protected void Price(VisualElement row, string icon, Func<float> amount, Func<bool> lack)
        {
            var price = Box(row, "price");
            Icon(price, icon);
            Text(price, "price-text", () => Num(amount()));
            Bind(() => Show(price, amount() > 0f));
            Bind(() => price.EnableInClassList("price-lack", lack()));
        }

        // 광물과 결정 가운데 덜 모인 쪽
        protected float Saved(float ore, int crystals) => Mathf.Min(St.ore / ore, crystals > 0 ? (float)St.crystals / crystals : 1f);

        /// <summary>단계를 올리는 줄. 배경이 모은 만큼 차고, 살 수 있으면 노랗게 바뀐다.</summary>
        protected Button UpgradeRow(VisualElement parent, Func<string> name, Func<float> cost, Func<int> crystals, Func<string> buy)
        {
            Button b = null;
            b = Slot(parent, "upgrade", () =>
            {
                string err = buy();
                Do(err);
                if (err == null) Pulse(b);
            }, () => St.HasHq && !S.Over);
            Gauge(b, "upgrade-fill", () => Saved(cost(), crystals()));
            Text(b, "upgrade-name", name);
            Price(b, "ore", cost, () => St.ore < cost());
            Price(b, "crystal", () => crystals(), () => St.crystals < crystals());
            Bind(() => b.EnableInClassList("affordable", St.HasHq && !S.Over && Saved(cost(), crystals()) >= 1f));
            return b;
        }

        protected string Buy(Research r)
        {
            string err = S.Lab.BuyResearch(r);
            if (err == null) SoundManager.Play(Sfx.Upgrade);
            return err;
        }

        protected void Do(string err)
        {
            if (err != null) hud.Reject(err);
        }

        /// <summary>눈에 띄게 잠깐 키운다. 크기와 속도는 Hud.tss의 pulse에 있다.</summary>
        public static void Pulse(VisualElement e)
        {
            e.AddToClassList("pulse");
            e.schedule.Execute(() => e.RemoveFromClassList("pulse")).StartingIn(200);
        }

        /// <summary>끝없이 커지는 수를 좁은 칸에 맞게 줄인다.</summary>
        public static string Num(float v) =>
            v < 1e4f ? $"{Mathf.FloorToInt(v)}" : v < 1e8f ? $"{v / 1e4f:0.0}만" : v < 1e12f ? $"{v / 1e8f:0.0}억" : v < 1e16f ? $"{v / 1e12f:0.0}조" : $"{v:0.0e0}";

        protected static string Rate(float v) => v < 100f ? $"{v:0.#}" : Num(v);

        protected static string Times(float v) => v < 100f ? $"×{v:0.##}" : $"×{Num(v)}";

        /// <summary>이 칸을 포함해 채굴기가 들어갈 자리가 있는지.</summary>
        protected bool CanMineAround(int gx, int gy)
        {
            var (x, y) = S.Construction.SpotFor(gx, gy, null);
            return S.Construction.CanPlaceMinerAt(x, y);
        }

        /// <summary>이 칸에 채굴기를 놓으면 얻는 것.</summary>
        protected string YieldText(int gx, int gy) => $"광물 +{Rate(S.Mining.OreRateAt(gx, gy))}/초";
    }
}
