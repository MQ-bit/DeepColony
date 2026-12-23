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

        protected void Tip(VisualElement e, Func<string> text) => hud.Tooltip.Attach(e, text);

        protected void Prices(VisualElement parent, float ore, int crystal = 0, int power = 0, int crew = 0)
        {
            var row = Box(parent, "prices");
            Price(row, "ore", ore, () => St.ore < ore);
            Price(row, "crystal", crystal, () => St.crystals < crystal);
            Price(row, "power", power, () => S.Power.PowerSupply - S.Power.PowerCommitted() < power);
            Price(row, "crew", crew, () => S.Crew.IdleCrew < crew);
        }

        void Price(VisualElement row, string icon, float amount, Func<bool> lack)
        {
            if (amount <= 0f) return;
            var price = Box(row, "price");
            Icon(price, icon);
            Text(price, "price-text", () => $"{amount:0}");
            Bind(() => price.EnableInClassList("price-lack", lack()));
        }

        protected void Do(string err)
        {
            if (err != null) hud.Reject(err);
        }

        protected static string GroundText(bool crystal, float amount) => crystal ? $"결정 {amount:0}" : $"{amount:0}";
    }
}
