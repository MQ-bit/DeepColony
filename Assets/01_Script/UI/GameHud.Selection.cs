using System;
using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 왼쪽 아래 선택 정보와 가운데 아래 건설 메뉴
    public partial class GameHud
    {
        const int MaxMechsShown = 12;

        VisualElement card, menu, tabs, items;
        VisualElement lines, actions;
        // 이 값이 달라질 때만 요소를 다시 만들고, 그 사이에는 글자와 막대만 고친다
        string cardShape, menuShape;
        Selection seen;
        int seenMechs;
        int tab;
        Plan hovered;

        // 건설 메뉴의 한 칸
        sealed class Plan
        {
            public string thumb, name, effect;
            public float ore, time;
            public int power, crew, w, h;
            public Func<bool> fits;
            public Func<string> order;
        }

        static readonly (string name, string icon, BuildingType[] types)[] Tabs =
        {
            ("자원·전력", "ore", new[] { BuildingType.Solar, BuildingType.Battery, BuildingType.Relay, BuildingType.Depot }),
            ("방어", "turret", new[] { BuildingType.Gun, BuildingType.Radar, BuildingType.Cooler }),
            ("지원", "gear", new[] { BuildingType.RepairBay, BuildingType.LandingPad, BuildingType.Hq }),
        };

        bool SelectionChanged() => Game.Sel.kind != seen.kind || Game.Sel.a != seen.a || Game.Sel.b != seen.b || Game.View.MechSelection.Count != seenMechs;

        void ForgetSelection()
        {
            cardShape = menuShape = null;
            hovered = null;
        }

        void Do(string err)
        {
            if (err != null) Toast(err);
        }

        void RefreshSelection()
        {
            seen = Game.Sel;
            seenMechs = Game.View.MechSelection.Count;
            if (seen.kind == SelKind.Mech && seenMechs == 0) Game.Sel = seen = default;
            int gx = seen.a, gy = seen.b;
            bool cell = seen.kind == SelKind.Cell;
            var miner = cell ? S.Map.MinerAt(gx, gy) : null;
            var building = cell ? S.Map.BuildingAt(gx, gy) : null;
            bool ground = cell && miner == null && building == null && S.Ore.RockAt(gx, gy) <= 0f && S.Map.LevelAt(gx, gy) == 0;

            bool canBuild = ground && !S.Over;
            string shape = canBuild ? $"{gx},{gy},{tab}" : "";
            if (shape != menuShape)
            {
                menuShape = shape;
                hovered = null;
                Show(menu, canBuild);
                Rebuild(menuBinds, items, () => { if (canBuild) BuildMenu(gx, gy); });
            }
            else foreach (var bind in menuBinds) bind();

            shape = seen.kind switch
            {
                SelKind.None => "",
                SelKind.Region => $"region{gx},{S.Map.IsClaimable(gx)}",
                SelKind.Hq => $"hq{St.hqLost},{CommandShape()}",
                SelKind.Mech => "mech" + string.Join(",", MechIds()),
                _ when miner != null => $"miner{miner.id},{miner.Built},{miner.level}",
                _ when building != null => $"building{building.id},{building.Built},{building.level},{string.Join(",", building.queue)},{(building.type == BuildingType.Hq ? CommandShape() : "")}",
                _ => $"cell{gx},{gy},{ground},{hovered?.name}"
            };
            if (shape == cardShape)
            {
                foreach (var bind in cardBinds) bind();
                return;
            }
            cardShape = shape;
            Show(card, shape != "");
            card.EnableInClassList("card-squad", seen.kind == SelKind.Mech);
            Rebuild(cardBinds, card, () =>
            {
                switch (seen.kind)
                {
                    case SelKind.Region: RegionCard(gx); break;
                    case SelKind.Hq: HqCard(); break;
                    case SelKind.Mech: SquadCard(); break;
                    case SelKind.Cell when miner != null: MinerCard(miner); break;
                    case SelKind.Cell when building != null: BuildingCard(building); break;
                    case SelKind.Cell when hovered != null: PlanCard(hovered); break;
                    case SelKind.Cell: GroundCard(gx, gy, ground); break;
                }
            });
        }

        string CommandShape() => $"{St.crewQueue.Count},{string.Join(",", St.research)}";

        void Rebuild(List<Action> list, VisualElement parent, Action build)
        {
            list.Clear();
            parent.Clear();
            binds = list;
            build();
        }

        // ───── 건설 메뉴 ─────

        void BuildTabs()
        {
            for (int i = 0; i < Tabs.Length; i++)
            {
                int index = i;
                var b = Slot(tabs, "tab", () => tab = index);
                Icon(b, Tabs[i].icon);
                Text(b, "tab-text", () => Tabs[index].name);
                Bind(() => b.EnableInClassList("on", tab == index));
            }
        }

        void BuildMenu(int gx, int gy)
        {
            // 매장물 위에는 채굴기만 설 수 있다
            bool deposit = S.Ore.DepositAt(gx, gy) != Deposit.None;
            Show(tabs, !deposit);
            if (deposit || tab == 0) Item(gx, gy, MinerPlan(gx, gy));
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
                    time = C.Of(t).buildTime,
                    w = size.w,
                    h = size.h,
                    fits = () => S.Construction.CanBuildAt(gx, gy, t),
                    order = () => S.Construction.Build(gx, gy, t)
                });
            }
        }

        void Item(int gx, int gy, Plan plan)
        {
            var b = Slot(items, "item", () => Do(plan.order()));
            Thumb(b, plan.thumb);
            Text(b, "item-name", () => plan.name);
            Prices(b, plan.ore, 0, plan.power, plan.crew);
            Bind(() => b.EnableInClassList("blocked", !plan.fits()));
            b.RegisterCallback<PointerEnterEvent>(_ => { hovered = plan; Refresh(); });
            b.RegisterCallback<PointerLeaveEvent>(_ => { if (hovered == plan) hovered = null; Refresh(); });
        }

        Plan MinerPlan(int gx, int gy)
        {
            int region = S.Map.RegionOfCell(gx, gy);
            var deposit = S.Ore.DepositAt(gx, gy);
            bool crystal = deposit == Deposit.Crystal;
            var stats = crystal ? C.crystalMiner : C.miner;
            float rate = C.tierRate[St.regions[region].tier] * (deposit == Deposit.Vein ? S.Map.VeinBonus(region) : 1f) * S.Lab.BonusOf(Research.Mining);
            return new Plan
            {
                thumb = "Miner",
                name = crystal ? "결정 채굴기" : "채굴기",
                ore = stats.ore,
                power = stats.power,
                crew = 1,
                time = stats.buildTime,
                effect = crystal ? $"{stats.crystalInterval:0.#}초마다 결정 1개" : $"광물 +{rate:0.#}/초, 진동 +{S.Map.BaseNoise(region):0.##}/초",
                w = ColonyMap.MinerSize,
                h = ColonyMap.MinerSize,
                fits = () => S.Construction.CanPlaceMinerAt(gx, gy),
                order = () => S.Construction.PlaceMiner(gx, gy)
            };
        }

        // WorldView는 한 프레임짜리 요청으로 받으므로 올려 둔 동안 계속 부른다
        void PreviewPlan()
        {
            if (hovered != null) Game.View.PreviewArea(Game.Sel.a, Game.Sel.b, hovered.w, hovered.h, hovered.fits());
        }

        string EffectOf(BuildingType t)
        {
            var b = C.Of(t);
            switch (t)
            {
                case BuildingType.Gun: return $"초당 {S.Lab.GunDps(1):0.#} 피해, 사거리 {b.range}";
                case BuildingType.Solar: return $"전력 낮 +{b.solarDay} · 밤 +{b.solarNight}";
                case BuildingType.Battery: return $"남는 전력 {b.batteryCapacity:0} 저장, 부족할 때 +{b.batteryOutput}";
                case BuildingType.Relay: return $"전력 영역을 반경 {b.powerRange:0}만큼 넓힘";
                case BuildingType.Cooler: return $"채굴 진동 -{b.noiseCut * 100f:0}%, 침공이 늦게 옴";
                case BuildingType.Radar: return $"경보 +{b.alarmBonus}초 (한 번만), 침공 방향·먼 적 표시";
                case BuildingType.RepairBay: return $"메카 생산, 가까운 메카 수리 (+{b.repairHps} HP/초)";
                case BuildingType.Depot: return $"가까운 채굴기 속도 +{100f * (b.digSpeed - 1f):0}% (한 번만)";
                case BuildingType.Hq: return $"전력 +{C.hq.power}, 로봇 생산과 연구";
                default: return $"로봇·메카 인구 상한 +{b.crewCap}";
            }
        }

        // ───── 카드 조각 ─────

        void Card(string thumb, Func<string> title, Func<string> state = null)
        {
            var head = Box(card, "card-head");
            Text(head, "card-title", title);
            if (state != null) Text(head, "card-state", state);
            var body = Box(card, "screen card-body");
            if (thumb != null) Thumb(body, thumb);
            lines = Box(body, "card-lines");
            actions = Box(card, "card-actions");
        }

        void Line(Func<string> text) => Text(lines, "line", text);

        void Prices(VisualElement parent, float ore, int crystal = 0, int power = 0, int crew = 0)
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

        void Queue(int count, Func<int, string> thumb, Func<float> progress, Action<int> cancel)
        {
            // 대기열이 비어도 줄을 남긴다. 줄이 생겼다 없어지면 연달아 누르는 생산 버튼이 밀려난다
            var row = Box(actions, "queue");
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var b = Slot(row, "queue-item", () => cancel(index));
                if (thumb(i) == null) Icon(b, "crew");
                else Thumb(b, thumb(i));
                if (i == 0) Gauge(b, "gauge-thin queue-bar", progress);
                Tip(b, () => "누르면 생산을 취소합니다");
            }
        }

        void SwitchAndRemove(Func<bool> built, Func<bool> on, Action toggle, string refund, Action remove)
        {
            var row = Box(actions, "grid");
            if (toggle != null) Act(row, "switch", () => on() ? "정지" : "가동", toggle, built).AddToClassList("half");
            Act(row, "remove", () => $"철거 <color=#a3adc8>{refund} 환급</color>", () => { remove(); Game.Sel = default; }).AddToClassList(toggle != null ? "half" : "whole");
        }

        static string SiteState(bool builder, float walk, float build) =>
            !builder ? "<color=#ffae3b>로봇 대기</color>"
            : walk > 0f ? $"<color=#f5d327>로봇 이동 {Mathf.CeilToInt(walk)}초</color>"
            : $"<color=#f5d327>건설 중 {build:0.0}초</color>";

        static string RunState(bool linked, bool running) =>
            !linked ? "<color=#ffae3b>전력 영역 밖</color>" : running ? "<color=#62e67c>가동</color>" : "<color=#a3adc8>정지</color>";

        // ───── 선택한 것마다의 카드 ─────

        void PlanCard(Plan p)
        {
            Card(p.thumb, () => p.name, () => $"<color=#a3adc8>{p.w}×{p.h}칸 · {p.time:0.#}초</color>");
            Line(() => p.effect);
            Line(() => !p.fits() ? "<color=#ff5544>이 자리에는 지을 수 없습니다</color>" : PowerAfter(p.power));
            Line(() => S.Power.HasPowerAt(Game.Sel.a, Game.Sel.b, p.w, p.h) ? "" : "<color=#ffae3b>전력 영역 밖. 중계기로 이으세요</color>");
        }

        string PowerAfter(int extra)
        {
            int left = S.Power.PowerSupply - S.Power.PowerCommitted() - extra;
            return left >= 0 ? $"지은 뒤 남는 전력 {left}" : $"<color=#ffae3b>전력 {-left} 부족. 정지 상태로 짓습니다</color>";
        }

        void GroundCard(int gx, int gy, bool ground)
        {
            if (!ground)
            {
                bool rock = S.Ore.RockAt(gx, gy) > 0f;
                Card(null, () => rock ? "페라이트" : "암반 대지");
                if (rock) Line(() => $"남은 광물 {S.Ore.RockAt(gx, gy) * S.Lab.BonusOf(Research.Mining):0}");
                Line(() => rock ? "노는 로봇이 다 캐면 이 자리에 지을 수 있습니다" : "위에는 지을 수 없습니다");
                return;
            }
            int region = S.Map.RegionOfCell(gx, gy);
            var deposit = S.Ore.DepositAt(gx, gy);
            Card(null, () => deposit == Deposit.Vein ? "황금 페라이트" : deposit == Deposit.Crystal ? "제노 결정맥" : S.Ore.GroundAt(gx, gy) < 1f ? "다 캔 자리" : "빈 자리",
                () => $"<color=#a3adc8>칸 {RegionName(region)}</color>");
            if (deposit == Deposit.Vein) Line(() => $"채굴기 생산 ×{S.Map.VeinBonus(region)}. 다른 시설은 못 짓습니다");
            if (deposit == Deposit.Crystal) Line(() => "결정 채굴기만 지을 수 있습니다");
            Line(() => S.Construction.CanPlaceMinerAt(gx, gy) ? $"채굴기 매장량 {GroundText(deposit == Deposit.Crystal, S.Ore.ReserveAt(gx, gy))}" : "채굴기를 놓으려면 2×2칸이 비어야 합니다");
            Line(() => S.Power.HasPowerAt(gx, gy, 1, 1) ? $"남은 전력 {S.Power.PowerSupply - S.Power.PowerCommitted()}" : "<color=#ffae3b>전력 영역 밖. 중계기로 이으세요</color>");
        }

        string RegionName(int region)
        {
            var r = St.regions[region];
            return $"{(char)('A' + r.x)}{C.regionsPerSide - r.y}";
        }

        void RegionCard(int region)
        {
            var r = St.regions[region];
            Card(null, () => $"칸 {RegionName(region)}", () => $"<color=#a3adc8>등급 {r.tier + 1}</color>");
            Line(() => S.Map.LandscapeOf(region) switch
            {
                Landscape.Plain => "평원 · 넓은 건설 부지",
                Landscape.Ridge => $"암릉 · 채굴 진동 {C.ridgeNoiseScale:0%}",
                Landscape.OreBelt => $"황금 페라이트 지대 · 광맥 생산 ×{S.Map.VeinBonus(region)}",
                Landscape.Wreck => $"추락선 · 개척 시 광물 +{S.Map.Salvage(region)}",
                _ => "착륙지"
            });
            string crystal = r.tier >= C.crystalMinTier ? " · 제노 결정맥 1" : "";
            int veins = S.Ore.DepositsIn(region, Deposit.Vein).Count;
            Line(() => $"황금 페라이트 {veins}{crystal} · 채굴 {C.tierRate[r.tier]}/초 · 진동 {S.Map.BaseNoise(region):0.##}/초");
            if (!S.Map.IsClaimable(region))
            {
                Line(() => "개척한 칸과 붙어 있어야 개척할 수 있습니다");
                return;
            }
            int need = C.claimDefenses[r.tier];
            Line(() => $"침공 방어 {need}회 필요 <color={(St.defenses >= need ? "#62e67c" : "#ff5544")}>(지금 {St.defenses}회)</color>");
            var b = Act(actions, "hq", () => "개척", () =>
            {
                var err = S.Construction.ClaimRegion(region);
                Do(err);
                if (err == null) Game.Sel = default;
            });
            Prices(b, C.claimCost[r.tier]);
        }

        void MinerCard(Miner m)
        {
            Card("Miner", () => m.crystal ? "결정 채굴기" : $"채굴기 Lv{m.level}", () => m.Built ? RunState(m.linked, m.Active) : SiteState(m.builder, m.walk, m.build));
            Gauge(lines, "", () => 1f - m.harm / S.Lab.MaxHpOf(m), () => $"{Mathf.CeilToInt(S.Lab.MaxHpOf(m) - m.harm)}/{S.Lab.MaxHpOf(m):0}");
            if (m.crystal) Line(() => $"남은 결정 {S.Ore.ReserveOf(m):0} · {C.crystalMiner.crystalInterval / S.Mining.DigSpeedOf(m):0.#}초마다 1개");
            else Line(() => $"{(m.onVein ? "황금 페라이트" : "남은 양")} {S.Ore.ReserveOf(m):0} · 광물 +{S.Mining.OreRateOf(m):0.#}/초");
            if (m.level > 1) Line(() => $"결정 {C.miner.crystalInterval / S.Mining.DigSpeedOf(m):0}초마다 1개");
            Line(() => $"진동 {S.Invasion.NoiseOf(m):0.#}/초 · 전력 {S.Power.PowerOf(m)}");
            if (!m.crystal && m.level == 1)
            {
                var dig = Act(actions, "upgrade", () => $"깊이 파기\n<size=11><color=#a3adc8>생산 ×{C.miner.upgradeOutputMul} · 남은 양 ×{C.miner.upgradeYieldMul} · 진동 ×{C.miner.upgradeNoiseMul}</color></size>", () => Do(S.Construction.UpgradeMiner(m)), () => m.Built);
                Prices(dig, C.miner.upgradeOre, 0, C.miner.upgradePower);
            }
            SwitchAndRemove(() => m.Built, () => m.enabled, () => Do(S.Construction.SetMinerEnabled(m, !m.enabled)), $"{Mathf.FloorToInt(m.spent / 2f)}", () => S.Construction.DemolishMiner(m));
        }

        void BuildingCard(Building b)
        {
            var stats = C.Of(b.type);
            bool levels = b.type == BuildingType.Gun || b.type == BuildingType.Solar;
            Card(b.type.ToString(), () => Names.Of(b.type) + (levels ? $" Lv{b.level}" : ""), () => b.Built ? RunState(b.linked, b.Active) : SiteState(b.builder, b.walk, b.build));
            Gauge(lines, "", () => 1f - b.harm / S.Lab.MaxHpOf(b), () => $"{Mathf.CeilToInt(S.Lab.MaxHpOf(b) - b.harm)}/{S.Lab.MaxHpOf(b):0}");
            Line(() => b.type switch
            {
                BuildingType.Gun => $"초당 {S.Lab.GunDps(b.level):0.#} 피해 · 사거리 {stats.range}",
                BuildingType.Solar => $"지금 전력 +{S.Power.SolarOf(b)} (낮 +{stats.solarDay * b.level} · 밤 +{stats.solarNight * b.level})",
                BuildingType.Battery => $"저장 {Mathf.FloorToInt(St.stored)}/{S.Power.BatteryCapacity:0} (저장소 전체) · 부족할 때 +{stats.batteryOutput}",
                BuildingType.Cooler => $"{EffectOf(b.type)} (모두 합쳐 -{100f * (1f - S.Invasion.NoiseLeft):0}%)",
                BuildingType.Depot => $"가까운 채굴기 {St.miners.FindAll(m => m.Active && S.Mining.DepotFor(m) == b).Count}대가 {100f * (stats.digSpeed - 1f):0}% 빨리 캡니다",
                _ => EffectOf(b.type)
            });
            if (S.Power.PowerOf(b) > 0) Line(() => $"전력 {S.Power.PowerOf(b)}");
            if (levels && b.level == 1)
            {
                var up = Act(actions, "upgrade", () => b.type == BuildingType.Gun ? $"강화\n<size=11><color=#a3adc8>초당 {S.Lab.GunDps(2):0.#} 피해</color></size>" : "강화\n<size=11><color=#a3adc8>출력 2배</color></size>", () => Do(S.Construction.UpgradeBuilding(b)), () => b.Built);
                Prices(up, stats.upgradeOre, stats.upgradeCrystal, stats.upgradePower);
            }
            if (b.type == BuildingType.RepairBay) Production(b);
            if (b.type == BuildingType.Hq) Command(() => b.Active);
            string crystals = S.Construction.CrystalRefundOf(b) > 0 ? $" · 결정 {S.Construction.CrystalRefundOf(b)}" : "";
            SwitchAndRemove(() => b.Built, () => b.enabled, S.Power.IsPassive(b.type) ? null : () => Do(S.Construction.SetBuildingEnabled(b, !b.enabled)), $"{Mathf.FloorToInt(b.spent / 2f)}{crystals}", () => S.Construction.DemolishBuilding(b));
        }

        static readonly string[] MechInfo = { "먼 거리에서 한 마리씩 쏩니다", "적을 막고 공격을 끌어옵니다", "좁은 범위를 태웁니다" };

        void Production(Building b)
        {
            var row = Box(actions, "grid");
            foreach (MechType t in Enum.GetValues(typeof(MechType)))
            {
                var m = C.mechs[(int)t];
                var make = Slot(row, "mech-item", () => Do(S.Factory.QueueMech(b, t)), () => b.Built && b.queue.Count < C.mechQueueMax);
                Thumb(make, t.ToString());
                Text(make, "item-name", () => Names.Of(t));
                Prices(make, m.ore, m.crystal, 0, m.crew);
                Tip(make, () => $"{MechInfo[(int)t]}\nHP {S.Lab.MaxHpOf(t):0} · 초당 피해 {m.dps * S.Lab.BonusOf(Research.Mech):0.#} · 사거리 {m.range} · 전력 {m.power} · {m.buildTime:0.#}초");
            }
            Queue(b.queue.Count, i => b.queue[i].ToString(), () => b.queue.Count > 0 ? b.produce / C.mechs[(int)b.queue[0]].buildTime : 0f, i => S.Factory.CancelMech(b, i));
            var stopped = Text(actions, "section", () => "<color=#ffae3b>공장이 멈춰 생산도 멈췄습니다</color>");
            Bind(() => Show(stopped, b.queue.Count > 0 && !b.Active));
        }

        void HqCard()
        {
            Card("Hq", () => "본부", () => St.hqLost ? "<color=#ff5544>파괴됨</color>" : "<color=#62e67c>가동</color>");
            if (St.hqLost)
            {
                Line(() => "이 자리나 다른 칸에 추가 본부를 지을 수 있습니다");
                Line(() => "남은 건물이 모두 부서지면 게임이 끝납니다");
                return;
            }
            Gauge(lines, "", () => St.hp / S.Lab.HqMaxHp, () => $"{Mathf.CeilToInt(St.hp)}/{S.Lab.HqMaxHp}");
            Line(() => $"본부 포 초당 {S.Lab.HqCannonDps:0.#} 피해 · 사거리 {C.hq.range}");
            Line(() => $"로봇 {C.freeCrew}기까지는 본부가 충전합니다");

            var repair = Act(actions, "repair", () => St.repairCooldown > 0f ? $"수리 +{C.repairHp}  <color=#a3adc8>{Mathf.CeilToInt(St.repairCooldown)}초 뒤</color>" : $"수리 +{C.repairHp}", () => Do(S.Repair()));
            Prices(repair, C.repairCost);
            Command();
        }

        // 본부와 추가 본부가 함께 쓰는 로봇 생산과 연구
        void Command(Func<bool> can = null)
        {
            float cost = S.Crew.WorkerCost;
            var worker = Act(actions, "crew", () => $"작업 로봇 생산  <color=#a3adc8>{S.Crew.CrewTotal}/{S.Crew.CrewCap}기</color>", () => Do(S.Crew.QueueWorker()), can);
            Prices(worker, cost);
            Tip(worker, () => $"한 기에 {C.crewTime:0.#}초. {C.freeCrew}기를 넘으면 한 기마다 전력 {C.crewPower}을 씁니다");
            Queue(St.crewQueue.Count, _ => null, () => St.crewProgress / C.crewTime, i => S.Crew.CancelWorker(i));

            Text(actions, "section", () => "연구 · 사는 즉시 적용");
            var grid = Box(actions, "grid");
            foreach (Research r in Enum.GetValues(typeof(Research)))
            {
                float bonus = 100f * (S.Lab.BonusOf(r) - 1f);
                var b = Slot(grid, "research", () => Do(S.Lab.BuyResearch(r)), can);
                Text(b, "line", () => $"{Names.Of(r)} <color=#62e67c>+{bonus + 100f * C.researchStep:0}%</color>");
                Prices(b, S.Lab.CostOf(r), S.Lab.CrystalsOf(r));
                Tip(b, () => $"지금 +{bonus:0}%에서 +{bonus + 100f * C.researchStep:0}%로 오릅니다");
            }
        }

        IEnumerable<int> MechIds()
        {
            foreach (var m in Game.View.MechSelection) yield return m.id;
        }

        // 메카의 명령은 오른쪽 클릭뿐이라 버튼 없이 상태만 보여 준다
        void SquadCard()
        {
            var squad = Box(card, "screen squad");
            // 줄바꿈하는 상자는 내용에 맞춰 넓어지지 않아서 너비를 직접 준다
            squad.style.width = 16f + 52f * Mathf.Min(seenMechs, MaxMechsShown / 2);
            int n = 0;
            foreach (var m in Game.View.MechSelection)
            {
                if (n++ == MaxMechsShown) break;
                var chip = Box(squad, "mech");
                Thumb(chip, m.type.ToString());
                Gauge(chip, "gauge-thin", () => m.hp / m.maxHp);
                var off = Icon(chip, "power");
                Bind(() => Show(off, !m.Active));
                Tip(chip, () => $"{Names.Of(m.type)} HP {Mathf.CeilToInt(m.hp)}/{m.maxHp:0}" + (m.Active ? "" : "\n<color=#ffae3b>전력이 모자라 멈췄습니다</color>"));
            }
            if (seenMechs > MaxMechsShown) Text(squad, "mech-more", () => $"외 {seenMechs - MaxMechsShown}기");
        }
    }
}
