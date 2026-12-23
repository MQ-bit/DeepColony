using System;
using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 왼쪽 아래 선택 정보. 고른 것마다 카드 하나를 만든다
    public class SelectionCard : HudPanel
    {
        readonly BuildMenu menu;
        readonly SquadCard squad;
        readonly VisualElement card;
        VisualElement lines, actions;
        // 이 값이 달라질 때만 요소를 다시 만들고, 그 사이에는 글자와 막대만 고친다
        string cardShape;
        Selection seen;
        int seenMechs;

        public SelectionCard(GameHud hud, BuildMenu menu) : base(hud)
        {
            this.menu = menu;
            squad = new SquadCard(hud);
            card = hud.Root.Q("card");
        }

        public void Forget() => cardShape = null;

        public bool Changed => Game.Sel.kind != seen.kind || Game.Sel.a != seen.a || Game.Sel.b != seen.b || Game.View.Mechs.Picked.Count != seenMechs;

        public override void Refresh()
        {
            seen = Game.Sel;
            seenMechs = Game.View.Mechs.Picked.Count;
            if (seen.kind == SelKind.Mech && seenMechs == 0) Game.Sel = seen = default;
            int gx = seen.a, gy = seen.b;
            bool cell = seen.kind == SelKind.Cell;
            var miner = cell ? S.Map.MinerAt(gx, gy) : null;
            var building = cell ? S.Map.BuildingAt(gx, gy) : null;
            bool ground = cell && miner == null && building == null && S.Ore.RockAt(gx, gy) <= 0f && S.Map.LevelAt(gx, gy) == 0;

            bool canBuild = ground && !S.Over;
            menu.Refresh(canBuild, gx, gy);

            string shape = seen.kind switch
            {
                SelKind.None => "",
                SelKind.Region => $"region{gx},{S.Map.IsClaimable(gx)}",
                SelKind.Hq => $"hq{St.hqLost},{CommandShape()}",
                SelKind.Mech => "mech" + string.Join(",", MechIds()),
                _ when miner != null => $"miner{miner.id},{miner.Built},{miner.level}",
                _ when building != null => $"building{building.id},{building.Built},{building.level},{string.Join(",", building.queue)},{(building.type == BuildingType.Hq ? CommandShape() : "")}",
                _ => $"cell{gx},{gy},{ground},{menu.Hovered?.name}"
            };
            if (shape == cardShape)
            {
                base.Refresh();
                if (seen.kind == SelKind.Mech) squad.Refresh();
                return;
            }
            cardShape = shape;
            Show(card, shape != "");
            card.EnableInClassList("card-squad", seen.kind == SelKind.Mech);
            Rebuild(card, () =>
            {
                switch (seen.kind)
                {
                    case SelKind.Region: RegionCard(gx); break;
                    case SelKind.Hq: HqCard(); break;
                    case SelKind.Mech: squad.Build(card); break;
                    case SelKind.Cell when miner != null: MinerCard(miner); break;
                    case SelKind.Cell when building != null: BuildingCard(building); break;
                    case SelKind.Cell when menu.Hovered != null: PlanCard(menu.Hovered); break;
                    case SelKind.Cell: GroundCard(gx, gy, ground); break;
                }
            });
        }

        string CommandShape() => $"{St.crewQueue.Count}";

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

        // 로봇을 기다리는 현장에만 보인다. 철거 버튼이 밀리지 않게 그보다 위에 둔다
        void BuildFirst(Func<bool> waiting, Func<int> order, Action first)
        {
            var b = Act(actions, "crew", () => S.Construction.IsNext(order()) ? "다음 차례" : "먼저 짓기", first, () => !S.Construction.IsNext(order()));
            Tip(b, () => S.Crew.Builders > 0 ? "다음에 손이 비는 로봇이 이곳부터 짓습니다" : "로봇이 모두 일하고 있습니다. 채굴기를 멈추거나 로봇을 더 만드세요");
            Bind(() => Show(b, waiting()));
        }

        string SiteState(bool builder, float walk, float build) =>
            !builder ? "<color=#ffa838>로봇 대기</color>"
            : walk > 0f ? $"<color=#ffc82e>로봇 이동 {Mathf.CeilToInt(walk)}초</color>"
            : $"<color=#ffc82e>건설 중 {build / S.Lab.BonusOf(Research.Work):0.0}초</color>";

        static string RunState(bool linked, bool running) =>
            !linked ? "<color=#ffa838>전력 영역 밖</color>" : running ? "<color=#9ade4f>가동</color>" : "<color=#a3adc8>정지</color>";

        // ───── 선택한 것마다의 카드 ─────

        void PlanCard(BuildMenu.Plan p)
        {
            Card(p.thumb, () => p.name, () => $"<color=#a3adc8>{p.w}×{p.h}칸, {p.time:0.#}초</color>");
            Line(() => p.effect);
            Line(() => p.rocks() ? "<color=#ff5544>진하게 표시한 돌을 먼저 캐야 합니다</color>" : !p.fits() ? "<color=#ff5544>이 자리에는 지을 수 없습니다</color>" : PowerAfter(p.power));
            Line(() => { var (x, y) = p.spot(); return S.Power.HasPowerAt(x, y, p.w, p.h) ? "" : "<color=#ffa838>전력 영역 밖. 중계기로 이으세요</color>"; });
        }

        string PowerAfter(int extra)
        {
            int left = S.Power.PowerSupply - S.Power.PowerCommitted() - extra;
            return left >= 0 ? $"지은 뒤 남는 전력 {left}" : $"<color=#ffa838>전력 {-left} 부족. 정지 상태로 짓습니다</color>";
        }

        void GroundCard(int gx, int gy, bool ground)
        {
            if (!ground)
            {
                bool rock = S.Ore.RockAt(gx, gy) > 0f;
                Card(null, () => rock ? "페라이트" : "암반 대지");
                if (rock) Line(() => $"남은 광물 {S.Ore.RockAt(gx, gy) * S.Lab.MineGain:0}");
                Line(() => rock ? "노는 로봇이 다 캐면 이 자리에 지을 수 있습니다" : "위에는 지을 수 없습니다");
                if (!rock) return;
                bool Digging() => S.Ore.HarvestCell == gy * S.Map.GridSide + gx;
                Act(actions, "ore", () => Digging() ? "캐는 중" : "먼저 캐기", () => Do(S.Mining.MineFirst(gx, gy)), () => !Digging());
                return;
            }
            int region = S.Map.RegionOfCell(gx, gy);
            var deposit = S.Ore.DepositAt(gx, gy);
            Card(null, () => deposit == Deposit.Vein ? "황금 페라이트" : deposit == Deposit.Crystal ? "제노 결정맥" : "빈 자리",
                () => $"<color=#a3adc8>칸 {RegionName(region)}</color>");
            if (deposit == Deposit.Vein) Line(() => $"채굴기 생산 ×{S.Map.VeinBonus(region)}. 다른 시설은 못 짓습니다");
            if (deposit == Deposit.Crystal) Line(() => "결정 채굴기만 지을 수 있습니다");
            Line(() => CanMineAround(gx, gy) ? $"채굴기를 놓으면 {YieldText(gx, gy)}" : "채굴기를 놓으려면 2×2칸이 비어야 합니다");
            Line(() => S.Power.HasPowerAt(gx, gy, 1, 1) ? $"남은 전력 {S.Power.PowerSupply - S.Power.PowerCommitted()}" : "<color=#ffa838>전력 영역 밖. 중계기로 이으세요</color>");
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
            Line(() => $"침공 방어 {need}회 필요 <color={(St.defenses >= need ? "#9ade4f" : "#ff5544")}>(지금 {St.defenses}회)</color>");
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
            if (m.crystal) Line(() => $"결정 {C.crystalMiner.crystalInterval:0.#}초마다 1개");
            else Line(() => $"{(m.onVein ? "황금 페라이트 · " : "")}광물 +{Rate(S.Mining.OreRateOf(m))}/초");
            if (m.level > 1) Line(() => $"결정 {C.miner.crystalInterval:0}초마다 1개");
            Line(() => $"진동 {S.Invasion.NoiseOf(m):0.#}/초 · 전력 {S.Power.PowerOf(m)}");
            if (!m.crystal && m.level == 1)
            {
                var dig = Act(actions, "upgrade", () => $"깊이 파기\n<size=11><color=#a3adc8>생산 ×{C.miner.upgradeOutputMul}, 진동 ×{C.miner.upgradeNoiseMul}</color></size>", () => Do(S.Construction.UpgradeMiner(m)), () => m.Built);
                Prices(dig, C.miner.upgradeOre, 0, C.miner.upgradePower);
            }
            BuildFirst(() => !m.Built && !m.builder, () => m.order, () => S.Construction.BuildFirst(m));
            SwitchAndRemove(() => m.Built, () => m.enabled, () => Do(S.Construction.SetMinerEnabled(m, !m.enabled)), $"{Mathf.FloorToInt(m.spent / 2f)}", () => S.Construction.DemolishMiner(m));
        }

        void BuildingCard(Building b)
        {
            var stats = C.Of(b.type);
            bool levels = Construction.CanUpgrade(b.type);
            Card(b.type.ToString(), () => Names.Of(b.type) + (levels ? $" Lv{b.level}" : ""), () => b.Built ? RunState(b.linked, b.Active) : SiteState(b.builder, b.walk, b.build));
            Gauge(lines, "", () => 1f - b.harm / S.Lab.MaxHpOf(b), () => $"{Mathf.CeilToInt(S.Lab.MaxHpOf(b) - b.harm)}/{S.Lab.MaxHpOf(b):0}");
            Line(() => b.type switch
            {
                BuildingType.Gun => $"초당 {S.Lab.GunDps(b.level):0.#} 피해 · 사거리 {stats.range}",
                BuildingType.Mortar => $"{stats.reload:0.#}초마다 반경 {stats.splash:0.#}에 {S.Lab.ShellDamage(b.level):0.#} 피해\n사거리 {stats.minRange:0.#}~{stats.range}, 나는 적은 못 맞힘",
                BuildingType.Laser => $"한 마리에 초당 {S.Lab.LaserDps(b.level):0.#} 피해, 사거리 {stats.range}\n남는 전력으로 충전하고, 쏘면 초당 {stats.chargeUse:0.#}씩 씀",
                BuildingType.Solar => $"지금 전력 +{S.Power.SolarOf(b)} (낮 +{S.Power.SolarPower(b.level, false)} · 밤 +{S.Power.SolarPower(b.level, true)})",
                BuildingType.Battery => $"저장 {Mathf.FloorToInt(St.stored)}/{S.Power.BatteryCapacity:0} (저장소 전체) · 부족할 때 +{stats.batteryOutput}",
                BuildingType.Cooler => $"{menu.EffectOf(b.type)} (모두 합쳐 -{100f * (1f - S.Invasion.NoiseLeft):0}%)",
                BuildingType.Depot => $"광물 {stats.crystalOre:0}으로 결정 1개, {S.Mining.RefineTime(b.level):0.#}초마다",
                _ => menu.EffectOf(b.type)
            });
            if (b.type == BuildingType.Depot)
            {
                Gauge(lines, "gauge-thin", () => b.produce / S.Mining.RefineTime(b.level));
                Line(() => b.Active && St.ore < stats.crystalOre ? "<color=#ffa838>광물이 모자라 기다리는 중</color>" : "");
            }
            if (b.type == BuildingType.Laser)
            {
                Gauge(lines, "", () => b.charge / stats.chargeCapacity, () => $"충전 {Mathf.FloorToInt(b.charge)}/{stats.chargeCapacity:0}");
                Line(() => b.Active && b.charge < stats.chargeCapacity && S.Power.GeneratedPower <= S.Power.PowerUsed ? "<color=#ffa838>남는 전력이 없어 충전하지 못함</color>" : "");
            }
            if (S.Power.PowerOf(b) > 0) Line(() => $"전력 {S.Power.PowerOf(b)}");
            if (levels && b.level == 1)
            {
                var up = Act(actions, "upgrade", () => $"강화\n<size=11><color=#a3adc8>{UpgradeText(b.type)}</color></size>", () => Do(S.Construction.UpgradeBuilding(b)), () => b.Built);
                Prices(up, stats.upgradeOre, stats.upgradeCrystal, stats.upgradePower);
            }
            if (b.type == BuildingType.RepairBay) Production(b);
            if (b.type == BuildingType.Hq) Command(() => b.Active);
            string crystals = S.Construction.CrystalRefundOf(b) > 0 ? $", 결정 {S.Construction.CrystalRefundOf(b)}" : "";
            BuildFirst(() => !b.Built && !b.builder, () => b.order, () => S.Construction.BuildFirst(b));
            SwitchAndRemove(() => b.Built, () => b.enabled, S.Power.IsPassive(b.type) ? null : () => Do(S.Construction.SetBuildingEnabled(b, !b.enabled)), $"{Mathf.FloorToInt(b.spent / 2f)}{crystals}", () => S.Construction.DemolishBuilding(b));
        }

        string UpgradeText(BuildingType type) => type switch
        {
            BuildingType.Gun => $"초당 {S.Lab.GunDps(2):0.#} 피해",
            BuildingType.Mortar => $"한 발에 {S.Lab.ShellDamage(2):0.#} 피해",
            BuildingType.Laser => $"초당 {S.Lab.LaserDps(2):0.#} 피해",
            BuildingType.Solar => "출력 2배",
            _ => "속도 2배"
        };

        static readonly string[] MechInfo = { "먼 거리에서 한 마리씩 쏩니다", "적을 막고 공격을 끌어옵니다", "좁은 범위를 태웁니다" };

        int NextBreak(MechType t) => (S.Lab.LevelOf(t) / ResearchLab.BreakEvery + 1) * ResearchLab.BreakEvery;

        string BuyMech(MechType t)
        {
            float squad = S.Lab.SquadBonus;
            string err = S.Lab.BuyMech(t);
            if (err != null) return err;
            if (S.Lab.LevelOf(t) % ResearchLab.BreakEvery == 0) S.Notices.Add($"{Names.Of(t)} 돌파! 피해 ×{ResearchLab.BreakStep}");
            if (S.Lab.SquadBonus > squad) S.Notices.Add($"혼성 편대! 모든 메카 피해 ×{ResearchLab.SquadStep}");
            return null;
        }

        string MechTrait(MechType t) => t switch
        {
            MechType.Kestrel => $"사거리가 늘어납니다. 지금 {S.Lab.RangeOf(t):0.#}",
            MechType.Bastion => $"거리 {ResearchLab.GuardRadius:0} 안의 메카가 받는 피해가 줄어듭니다. 지금 -{100f * S.Lab.GuardShare:0}%",
            _ => $"화염이 넓어집니다. 지금 반경 {S.Lab.SplashOf(t):0.#}"
        };

        static string TraitText(int level, int trait, string what) =>
            $"{ResearchLab.TraitEvery}단계마다 {what}\n<color=#a3adc8>{(trait >= ResearchLab.MaxTrait ? "이 특성은 다 올렸습니다" : $"{ResearchLab.TraitEvery - level % ResearchLab.TraitEvery}단계 더 올리면 강해집니다")}</color>";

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
                Tip(make, () => $"{MechInfo[(int)t]}\nHP {S.Lab.MaxHpOf(t):0} · 초당 피해 {S.Lab.DpsOf(t):0.#} · 사거리 {S.Lab.RangeOf(t):0.#} · 전력 {m.power} · {m.buildTime:0.#}초");
            }
            var ups = Box(actions, "grid");
            foreach (MechType t in Enum.GetValues(typeof(MechType)))
            {
                var up = UpgradeRow(ups, () => $"강화 <color=#a3adc8>{S.Lab.LevelOf(t)}/{NextBreak(t)}</color>", () => S.Lab.CostOf(t), () => S.Lab.CrystalsOf(t), () => BuyMech(t));
                up.AddToClassList("mech-upgrade");
                Tip(up, () => $"{Names.Of(t)} 체력 {Num(S.Lab.MaxHpOf(t))}, 초당 피해 {Rate(S.Lab.DpsOf(t))}\n<color=#9ade4f>올리면 둘 다 ×{S.Lab.StepOf(Research.Mech):0.##}</color>\n"
                    + $"<color=#ffc82e>{NextBreak(t)}단계 돌파: 피해 ×{ResearchLab.BreakStep} ({NextBreak(t) - S.Lab.LevelOf(t)}단계 남음)</color>\n"
                    + $"셋 다 {(S.Lab.LowestMech / ResearchLab.SquadEvery + 1) * ResearchLab.SquadEvery}단계: 모든 메카 피해 ×{ResearchLab.SquadStep}\n"
                    + $"{TraitText(S.Lab.LevelOf(t), S.Lab.TraitOf(t), MechTrait(t))}");
            }
            Queue(b.queue.Count, i => b.queue[i].ToString(), () => b.queue.Count > 0 ? b.produce / C.mechs[(int)b.queue[0]].buildTime : 0f, i => S.Factory.CancelMech(b, i));
            var sortie = Box(actions, "sortie");
            Text(sortie, "sortie-text", () => $"메카 {St.sortieSize}기 모이면 자동 출격\n<color=#a3adc8>지금 {S.Squad.Waiting}기 대기</color>");
            Text(Slot(sortie, "step", () => St.sortieSize--, () => St.sortieSize > 1), "step-text", () => "-");
            Text(Slot(sortie, "step", () => St.sortieSize++, () => St.sortieSize < MechSquad.MaxSortie), "step-text", () => "+");
            var stopped = Text(actions, "section", () => "<color=#ffa838>공장이 멈춰 생산도 멈췄습니다</color>");
            Bind(() => Show(stopped, b.queue.Count > 0 && !b.Active));
        }

        void HqCard()
        {
            Card("Hq", () => "본부", () => St.hqLost ? "<color=#ff5544>파괴됨</color>" : "<color=#9ade4f>가동</color>");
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

        // 본부와 추가 본부가 함께 쓰는 로봇 생산
        void Command(Func<bool> can = null)
        {
            float cost = S.Crew.WorkerCost;
            var worker = Act(actions, "crew", () => $"작업 로봇 생산  <color=#a3adc8>{S.Crew.CrewTotal}/{S.Crew.CrewCap}기</color>", () => Do(S.Crew.QueueWorker()), can);
            Prices(worker, cost);
            Tip(worker, () => $"한 기에 {C.crewTime:0.#}초. {C.freeCrew}기를 넘으면 한 기마다 전력 {C.crewPower}을 씁니다");
            var work = UpgradeRow(actions, () => $"작업 로봇 강화 <color=#a3adc8>{S.Lab.LevelOf(Research.Work)}</color>", () => S.Lab.CostOf(Research.Work), () => S.Lab.CrystalsOf(Research.Work), () => S.Lab.BuyResearch(Research.Work),
                () => S.Lab.IsOpen(Research.Work) ? null : $"작업 로봇 강화, 채굴 등급 {C.researchRank[(int)Research.Work]}에 열림");
            Tip(work, () => $"캐기, 짓기, 고치기 속도 <color=#9ade4f>{Times(S.Lab.BonusOf(Research.Work))} → {Times(S.Lab.BonusOf(Research.Work) * S.Lab.StepOf(Research.Work))}</color>\n{TraitText(S.Lab.LevelOf(Research.Work), S.Lab.WorkerTrait, $"이동속도와 채굴기 수입이 오릅니다. 지금 초속 {S.Lab.WorkerSpeed:0.#}, 수입 {Times(S.Lab.DriverBonus)}")}");
            Queue(St.crewQueue.Count, _ => null, () => St.crewProgress / C.crewTime, i => S.Crew.CancelWorker(i));
        }

        IEnumerable<int> MechIds()
        {
            foreach (var m in Game.View.Mechs.Picked) yield return m.id;
        }
    }
}
