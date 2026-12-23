using System;
using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 가운데 아래 건설 메뉴
    public class BuildMenu : HudPanel
    {
        static readonly (string name, string icon, BuildingType[] types)[] Tabs =
        {
            ("자원, 전력", "ore", new[] { BuildingType.Solar, BuildingType.Battery, BuildingType.Relay, BuildingType.Depot }),
            ("방어", "turret", new[] { BuildingType.Gun, BuildingType.Mortar, BuildingType.Laser, BuildingType.Radar, BuildingType.Cooler }),
            ("지원", "gear", new[] { BuildingType.RepairBay, BuildingType.LandingPad, BuildingType.Hq }),
        };

        // 건설 메뉴의 한 칸
        public sealed class Plan
        {
            public string thumb, name, effect;
            public float ore, time;
            public int power, crew, w, h;
            /// <summary>채굴기면 null.</summary>
            public BuildingType? type;
            /// <summary>누른 칸을 포함해 실제로 들어설 자리의 남서쪽 칸.</summary>
            public Func<(int x, int y)> spot;
            public Func<bool> fits, rocks;
            public Func<string> order;
        }

        readonly VisualElement menu, tabRow, items;
        readonly List<Button> tabs = new List<Button>();
        // 이 값이 달라질 때만 요소를 다시 만들고, 그 사이에는 글자와 막대만 고친다
        string shape;
        int tab;

        /// <summary>마우스를 올려 둔 칸.</summary>
        public Plan Hovered { get; private set; }

        public BuildMenu(GameHud hud) : base(hud)
        {
            menu = hud.Root.Q("menu");
            tabRow = hud.Root.Q("tabs");
            items = hud.Root.Q("items");
            BuildTabs();
        }

        public void Forget()
        {
            shape = null;
            Hovered = null;
        }

        /// <summary>canBuild면 이 칸에 지을 수 있는 것을 보여 주고, 아니면 숨긴다.</summary>
        public void Refresh(bool canBuild, int gx, int gy)
        {
            for (int i = 0; i < tabs.Count; i++) tabs[i].EnableInClassList("on", tab == i);
            string now = canBuild ? $"{gx},{gy},{tab}" : "";
            if (now == shape)
            {
                Refresh();
                return;
            }
            shape = now;
            Hovered = null;
            Show(menu, canBuild);
            Rebuild(items, () => { if (canBuild) Build(gx, gy); });
        }

        void BuildTabs()
        {
            for (int i = 0; i < Tabs.Length; i++)
            {
                int index = i;
                var b = Slot(tabRow, "tab", () => tab = index);
                Icon(b, Tabs[i].icon);
                Text(b, "tab-text", () => Tabs[index].name);
                tabs.Add(b);
            }
        }

        void Build(int gx, int gy)
        {
            // 매장물 위에는 채굴기만 설 수 있다
            bool deposit = S.Ore.DepositAt(gx, gy) != Deposit.None;
            Show(tabRow, !deposit);
            if (deposit || tab == 0) Item(gx, gy, MinerPlan(gx, gy), null);
            if (deposit) return;
            foreach (var t in Tabs[tab].types)
            {
                var size = ColonyMap.SizeOf(t);
                Item(gx, gy, new Plan
                {
                    thumb = t.ToString(),
                    name = Names.Of(t),
                    effect = EffectOf(t),
                    ore = S.Construction.CostOf(t),
                    power = S.Power.PowerOf(t),
                    time = C.Of(t).buildTime / S.Lab.BonusOf(Research.Work),
                    w = size.w,
                    h = size.h
                }, t);
            }
        }

        // type이 null이면 채굴기다
        void Item(int gx, int gy, Plan plan, BuildingType? type)
        {
            plan.type = type;
            plan.spot = () => S.Construction.SpotFor(gx, gy, type);
            plan.rocks = () => { var (x, y) = plan.spot(); return S.Construction.BlockedByRocks(x, y, type); };
            plan.fits = () => { var (x, y) = plan.spot(); return type is BuildingType t ? S.Construction.CanBuildAt(x, y, t) : S.Construction.CanPlaceMinerAt(x, y); };
            plan.order = () => { var (x, y) = plan.spot(); return type is BuildingType t ? S.Construction.Build(x, y, t) : S.Construction.PlaceMiner(x, y); };
            var b = Slot(items, "item", () => Do(plan.order()));
            Thumb(b, plan.thumb);
            Text(b, "item-name", () => plan.name);
            Prices(b, plan.ore, 0, plan.power, plan.crew);
            Bind(() => b.EnableInClassList("blocked", !plan.fits()));
            b.RegisterCallback<PointerEnterEvent>(_ => { Hovered = plan; hud.Refresh(); });
            b.RegisterCallback<PointerLeaveEvent>(_ => { if (Hovered == plan) Hovered = null; hud.Refresh(); });
        }

        Plan MinerPlan(int gx, int gy)
        {
            int region = S.Map.RegionOfCell(gx, gy);
            var deposit = S.Ore.DepositAt(gx, gy);
            bool crystal = deposit == Deposit.Crystal;
            var stats = crystal ? C.crystalMiner : C.miner;
            return new Plan
            {
                thumb = "Miner",
                name = crystal ? "결정 채굴기" : "채굴기",
                ore = stats.ore,
                power = stats.power,
                crew = 1,
                time = stats.buildTime / S.Lab.BonusOf(Research.Work),
                effect = YieldText(gx, gy) + (crystal ? "" : $", 진동 +{S.Map.BaseNoise(region):0.##}/초"),
                w = ColonyMap.MinerSize,
                h = ColonyMap.MinerSize
            };
        }

        // WorldView는 한 프레임짜리 요청으로 받으므로 올려 둔 동안 계속 부른다
        public void Preview()
        {
            if (Hovered == null) return;
            var (x, y) = Hovered.spot();
            Game.View.Markers.PreviewArea(x, y, Hovered.w, Hovered.h, Hovered.fits());
        }

        public string EffectOf(BuildingType t)
        {
            var b = C.Of(t);
            switch (t)
            {
                case BuildingType.Gun: return $"초당 {S.Lab.GunDps(1):0.#} 피해, 사거리 {b.range}";
                case BuildingType.Mortar: return $"{b.reload:0.#}초마다 떼에 {S.Lab.ShellDamage(1):0.#} 피해, 사거리 {b.minRange:0.#}~{b.range}. 나는 적은 못 맞힘";
                case BuildingType.Laser: return $"남는 전력을 모아 한 마리에 초당 {S.Lab.LaserDps(1):0.#} 피해, 사거리 {b.range}";
                case BuildingType.Solar: return $"전력 낮 +{S.Power.SolarPower(1, false)} · 밤 +{S.Power.SolarPower(1, true)}";
                case BuildingType.Battery: return $"남는 전력 {b.batteryCapacity:0} 저장, 부족할 때 +{b.batteryOutput}";
                case BuildingType.Relay: return $"전력 영역을 반경 {b.powerRange:0}만큼 넓힘";
                case BuildingType.Cooler: return $"채굴 진동 -{b.noiseCut * 100f:0}%, 침공이 늦게 옴";
                case BuildingType.Radar: return $"경보 +{b.alarmBonus}초 (한 번만), 침공 방향·먼 적 표시";
                case BuildingType.RepairBay: return $"메카 생산, 가까운 메카 수리 (+{b.repairHps} HP/초)";
                case BuildingType.Depot: return $"광물 {b.crystalOre:0}으로 결정 1개, {S.Mining.RefineTime(1):0.#}초마다";
                case BuildingType.Hq: return $"전력 +{C.hq.power}, 엔지니어 생산과 업그레이드";
                default: return $"엔지니어, 메카 인구 상한 +{b.crewCap}";
            }
        }
    }
}
