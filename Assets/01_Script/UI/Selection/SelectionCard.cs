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
        VisualElement lines, statRow, actions;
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
            card.EnableInClassList("card-rare", cell && S.Ore.DepositAt(gx, gy) == Deposit.Crystal);
            Rebuild(card, () =>
            {
                switch (seen.kind)
                {
                    case SelKind.Region: RegionCard(gx); break;
                    case SelKind.Hq: HqCard(); break;
                    case SelKind.Mech: squad.Build(card); break;
                    case SelKind.Cell when miner != null: MinerCard(miner); break;
                    case SelKind.Cell when building != null: BuildingCard(building); break;
                    case SelKind.Cell when menu.Hovered != null: PlanCard(menu.Hovered, gx, gy); break;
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
            statRow = null;
            actions = Box(card, "card-actions");
        }

        Label Line(Func<string> text) => Text(lines, "line", text);

        // 카드 맨 위에 두는 한 줄. 무엇을 하는 것인지부터 읽히게 한다
        void Role(string text) => Text(lines, "line role", () => text);

        /// <summary>수치 한 칸. tone은 얻는 값이면 gain, 드는 값이면 cost.</summary>
        VisualElement Stat(string name, Func<string> value, string tone = "plain")
        {
            statRow ??= Box(lines, "stats");
            return Chip(statRow, name, value, tone);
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
            Act(row, "remove", () => $"철거 <color=#a3adc8>{refund} 환급</color>", () => { remove(); SoundManager.Play(Sfx.Demolish); Game.Sel = default; }).AddToClassList(toggle != null ? "half" : "whole");
        }

        // 로봇을 기다리는 현장에만 보인다. 철거 버튼이 밀리지 않게 그보다 위에 둔다
        void BuildFirst(Func<bool> waiting, Func<int> order, Action first)
        {
            var b = Act(actions, "crew", () => S.Construction.IsNext(order()) ? "다음 차례" : "먼저 짓기", first, () => !S.Construction.IsNext(order()));
            Tip(b, () => S.Crew.Builders > 0 ? "다음에 손이 비는 엔지니어가 이곳부터 짓습니다" : "엔지니어가 모두 일하고 있습니다. 채굴기를 멈추거나 엔지니어를 더 만드세요");
            Bind(() => Show(b, waiting()));
        }

        string SiteState(bool rocks, bool builder, float walk, float build) =>
            rocks ? "<color=#ffa838>돌 먼저 캐는 중</color>" :
            !builder ? "<color=#ffa838>엔지니어 대기</color>"
            : walk > 0f ? $"<color=#ffc82e>엔지니어 이동 {Mathf.CeilToInt(walk)}초</color>"
            : $"<color=#ffc82e>건설 중 {build / S.Lab.BonusOf(Research.Work):0.0}초</color>";

        static string RunState(bool linked, bool running, bool starved = false) =>
            !linked ? "<color=#ffa838>전력 영역 밖</color>" : running ? "<color=#9ade4f>가동</color>" : starved ? "<color=#ffa838>전력 부족</color>" : "<color=#a3adc8>정지</color>";

        // ───── 선택한 것마다의 카드 ─────

        void PlanCard(BuildMenu.Plan p, int gx, int gy)
        {
            Card(p.thumb, () => p.name, () => $"<color=#a3adc8>{p.w}×{p.h}칸, {p.time:0.#}초</color>");
            if (p.type is BuildingType type)
            {
                Role(RoleOf(type));
                BuildingStats(type, 1, null);
            }
            else
            {
                bool crystal = S.Ore.DepositAt(gx, gy) == Deposit.Crystal;
                Role(MinerRole(crystal));
                Stat("얻는 것", () => YieldText(gx, gy), "gain");
                Stat("진동", () => $"+{S.Map.BaseNoise(S.Map.RegionOfCell(gx, gy)):0.##}/초", "cost");
                if (crystal) DeepCrystal();
            }
            Line(() => !p.fits() ? "<color=#ff5544>이 자리에는 지을 수 없습니다</color>" : PowerAfter(p));
            Line(() => p.rocks() ? "<color=#ffa838>진하게 표시한 돌을 먼저 캔 뒤 짓습니다</color>" : "");
            Line(() => Powered(p) ? "" : "<color=#ffa838>전력 영역 밖. 중계기로 이으세요</color>");
        }

        bool Powered(BuildMenu.Plan p) => p.type is BuildingType t && S.Power.IsPowerRoot(t) || S.Power.HasPowerAt(p.spot().x, p.spot().y, p.w, p.h);

        // 완공될 때의 판정(Construction.StepConstruction)과 같은 값으로 센다
        string PowerAfter(BuildMenu.Plan p)
        {
            int gain = !Powered(p) ? 0 : p.type == BuildingType.Solar ? S.Power.SolarPower(1, S.Day.IsNight) : p.type == BuildingType.Hq ? C.hq.power : 0;
            int left = S.Power.PowerSupply + gain - S.Power.PowerCommitted(p.crew) - p.power;
            if (left >= 0) return $"지은 뒤 남는 전력 {left}";
            return p.type is BuildingType t && S.Power.IsPassive(t) ? $"<color=#ffa838>지어도 전력 {-left} 부족</color>" : $"<color=#ffa838>전력 {-left} 부족. 정지 상태로 짓습니다</color>";
        }

        void GroundCard(int gx, int gy, bool ground)
        {
            if (!ground)
            {
                bool rock = S.Ore.RockAt(gx, gy) > 0f;
                Card(null, () => rock ? "페라이트" : "암반 대지");
                Role(rock ? "캐면 광물이 나오는 돌입니다. 노는 엔지니어가 다 캐면 이 자리에 지을 수 있습니다" : "위에는 지을 수 없습니다");
                if (!rock) return;
                Stat("남은 광물", () => $"{S.Ore.RockAt(gx, gy) * S.Lab.MineGain:0}", "gain");
                bool Digging() => S.Ore.HarvestCell == gy * S.Map.GridSide + gx;
                Act(actions, "ore", () => Digging() ? "캐는 중" : "먼저 캐기", () => Do(S.Mining.MineFirst(gx, gy)), () => !Digging());
                return;
            }
            int region = S.Map.RegionOfCell(gx, gy);
            var deposit = S.Ore.DepositAt(gx, gy);
            Card(null, () => deposit == Deposit.Vein ? "황금 페라이트" : deposit == Deposit.Crystal ? $"<color={Rare}>제노 결정맥</color>" : "빈 자리",
                () => $"<color=#a3adc8>칸 {RegionName(region)}</color>");
            Role(deposit == Deposit.Vein ? "채굴기가 광물을 더 많이 캐는 광맥입니다. 다른 시설은 못 짓습니다"
                : deposit == Deposit.Crystal ? "칸마다 한 곳뿐인 귀한 땅입니다. 채굴기를 짓고 깊이 파면 결정을 빨리 캡니다"
                : "시설을 지을 수 있는 빈 땅입니다");
            if (deposit == Deposit.Vein) Stat("채굴기 생산", () => $"×{S.Map.VeinBonus(region)}", "gain");
            if (deposit == Deposit.Crystal) DeepCrystal();
            var gain = Stat("채굴기를 놓으면", () => YieldText(gx, gy), "gain");
            var left = Stat("남은 전력", () => $"{S.Power.PowerSupply - S.Power.PowerCommitted()}");
            var noRoom = Line(() => "<color=#ffa838>채굴기를 놓으려면 2×2칸이 비어야 합니다</color>");
            var noPower = Line(() => "<color=#ffa838>전력 영역 밖. 중계기로 이으세요</color>");
            Bind(() =>
            {
                bool room = CanMineAround(gx, gy), power = S.Power.HasPowerAt(gx, gy, 1, 1);
                Show(gain, room);
                Show(noRoom, !room);
                Show(left, power);
                Show(noPower, !power);
            });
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
            var land = S.Map.LandscapeOf(region);
            Role(land switch
            {
                Landscape.Plain => "넓은 건설 부지가 있는 평원입니다",
                Landscape.Ridge => "암릉입니다. 채굴 진동이 다른 칸과 다릅니다",
                Landscape.OreBelt => "황금 페라이트가 많은 지대입니다",
                Landscape.Wreck => "추락선이 있습니다. 개척하면 광물을 얻습니다",
                _ => "처음 내린 착륙지입니다"
            });
            if (land == Landscape.Ridge) Stat("채굴 진동", () => $"{C.ridgeNoiseScale:0%}", "cost");
            if (land == Landscape.OreBelt) Stat("광맥 생산", () => $"×{S.Map.VeinBonus(region)}", "gain");
            if (land == Landscape.Wreck) Stat("개척 시 광물", () => $"+{S.Map.Salvage(region)}", "gain");
            int veins = S.Ore.DepositsIn(region, Deposit.Vein).Count;
            Stat("황금 페라이트", () => $"{veins}곳");
            if (r.tier >= C.crystalMinTier) Stat("제노 결정맥", () => "1곳", "rare");
            Stat("채굴", () => $"{C.tierRate[r.tier]}/초", "gain");
            Stat("진동", () => $"{S.Map.BaseNoise(region):0.##}/초", "cost");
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
                if (err != null) return;
                SoundManager.Play(Sfx.Success);
                Game.Sel = default;
            });
            Prices(b, C.claimCost[r.tier]);
        }

        void MinerCard(Miner m)
        {
            Card("Miner", () => $"채굴기 Lv{m.level}", () => m.Built ? RunState(m.linked, m.Active) : SiteState(S.Construction.WaitsForRocks(m), m.builder, m.walk, m.build));
            Role(MinerRole(m.crystal));
            Gauge(lines, "", () => 1f - m.harm / S.Lab.MaxHpOf(m), () => $"{Mathf.CeilToInt(S.Lab.MaxHpOf(m) - m.harm)}/{S.Lab.MaxHpOf(m):0}");
            Stat(m.onVein ? "광물 (황금 페라이트)" : "광물", () => $"+{Rate(S.Mining.OreRateOf(m))}/초", "gain");
            if (m.level > 1) Stat(m.crystal ? "결정 (제노 결정맥)" : "결정", () => $"{C.CrystalIntervalOf(m):0.#}초마다 1개", m.crystal ? "rare" : "gain");
            else if (m.crystal) DeepCrystal();
            Stat("진동", () => $"{S.Invasion.NoiseOf(m):0.#}/초", "cost");
            Stat("전력", () => $"{S.Power.PowerOf(m)}", "cost");
            if (m.level == 1)
            {
                var dig = Act(actions, "upgrade", () => $"깊이 파기\n<size=11><color=#a3adc8>생산 ×{C.miner.upgradeOutputMul}, 진동 ×{C.miner.upgradeNoiseMul}, 결정 {C.CrystalIntervalOf(m):0.#}초마다</color></size>", () => Do(S.Construction.UpgradeMiner(m)), () => m.Built);
                Prices(dig, C.miner.upgradeOre, 0, C.miner.upgradePower);
            }
            BuildFirst(() => !m.Built && !m.builder && !S.Construction.WaitsForRocks(m), () => m.order, () => S.Construction.BuildFirst(m));
            SwitchAndRemove(() => m.Built, () => m.enabled, () => Do(S.Construction.SetMinerEnabled(m, !m.enabled)), $"{S.Construction.OreRefundOf(m):0}", () => S.Construction.DemolishMiner(m));
        }

        void BuildingCard(Building b)
        {
            var stats = C.Of(b.type);
            bool levels = Construction.CanUpgrade(b.type);
            Card(b.type.ToString(), () => Names.Of(b.type) + (levels ? $" Lv{b.level}" : ""), () => b.Built ? RunState(b.linked, b.Active, b.starved) : SiteState(S.Construction.WaitsForRocks(b), b.builder, b.walk, b.build));
            Role(RoleOf(b.type));
            Gauge(lines, "", () => 1f - b.harm / S.Lab.MaxHpOf(b), () => $"{Mathf.CeilToInt(S.Lab.MaxHpOf(b) - b.harm)}/{S.Lab.MaxHpOf(b):0}");
            BuildingStats(b.type, b.level, b);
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
            if (b.level < b.MaxLevel)
            {
                bool turret = b.type is BuildingType.Gun or BuildingType.Mortar or BuildingType.Laser;
                var up = Act(actions, "upgrade", () => $"강화 <size=11><color=#ffc82e>{(turret ? "이 포탑만" : "이 시설만")}</color></size>\n<size=11><color=#a3adc8>{UpgradeText(b)}</color></size>", () => Do(S.Construction.UpgradeBuilding(b)), () => b.Built);
                if (turret) Tip(up, () => $"이 {Names.Of(b.type)} 한 대만 올립니다\n모든 포탑을 올리려면 오른쪽 위에서 '{Names.Of(Research.Turret)}'를 사세요");
                Prices(up, S.Construction.UpgradeOreOf(b), stats.upgradeCrystal, stats.upgradePower);
            }
            if (b.type == BuildingType.RepairBay) Production(b);
            if (b.type == BuildingType.Hq) Command(() => b.Active);
            string crystals = S.Construction.CrystalRefundOf(b) > 0 ? $", 결정 {S.Construction.CrystalRefundOf(b)}" : "";
            BuildFirst(() => !b.Built && !b.builder && !S.Construction.WaitsForRocks(b), () => b.order, () => S.Construction.BuildFirst(b));
            SwitchAndRemove(() => b.Built, () => b.enabled, S.Power.IsPassive(b.type) ? null : () => Do(S.Construction.SetBuildingEnabled(b, !b.enabled)), $"{S.Construction.OreRefundOf(b):0}{crystals}", () => S.Construction.DemolishBuilding(b));
        }

        const string Rare = "#d078ff";

        static string MinerRole(bool crystal) => crystal
            ? "엔지니어 한 기가 붙어 광물을 캡니다. 제노 결정맥 위라서 깊이 파면 결정을 빨리 캡니다"
            : "엔지니어 한 기가 붙어 광물을 캡니다. 깊이 파면 결정도 조금씩 나옵니다";

        // 결정맥 위에서 깊이 팠을 때 얻는 것을 보통 땅과 견주어 보여 준다
        void DeepCrystal() => Stat("깊이 파면 결정", () => $"{C.crystalMiner.crystalInterval:0.#}초마다 1개 <size=11><color=#a3adc8>(보통 땅 {C.miner.crystalInterval:0.#}초)</color></size>", "rare");

        static string RoleOf(BuildingType t) => t switch
        {
            BuildingType.Gun => "사거리 안에서 본부에 가장 가까운 적을 쏩니다. 나는 적도 맞힙니다",
            BuildingType.Mortar => "멀리 모인 적 떼에 포탄을 떨어뜨립니다. 가까운 적은 겨누지 못하고, 나는 적은 맞히지 못합니다",
            BuildingType.Laser => "남는 전력을 모아 두었다가 한 마리에 몰아서 쏩니다",
            BuildingType.Solar => "전력을 만듭니다. 밤에는 덜 나옵니다",
            BuildingType.Battery => "남는 전력을 모아 두었다가 모자랄 때 내보냅니다",
            BuildingType.Relay => "전력 영역을 넓혀 먼 시설까지 전력을 보냅니다",
            BuildingType.Cooler => "채굴 진동을 줄여 침공을 늦춥니다",
            BuildingType.Radar => "다음 침공 방향을 미리 알리고 먼 적을 지도에 보여 줍니다. 경보부터 침공까지 시간도 늘리는데, 이 시간은 한 대만 쳐 줍니다",
            BuildingType.RepairBay => "메카를 만들고, 가까이 온 메카를 수리합니다",
            BuildingType.Depot => "광물을 결정으로 바꿉니다",
            BuildingType.Hq => "전력을 만들고, 엔지니어 생산과 업그레이드를 맡습니다",
            _ => "엔지니어와 메카의 인구 상한을 늘립니다"
        };

        // b가 null이면 아직 짓지 않은 것이라 지금 상태에 딸린 칸은 뺀다
        void BuildingStats(BuildingType t, int level, Building b)
        {
            var s = C.Of(t);
            switch (t)
            {
                case BuildingType.Gun:
                    Stat("피해", () => $"{S.Lab.GunDps(level):0.#}/초");
                    Stat("사거리", () => $"{s.range}");
                    break;
                case BuildingType.Mortar:
                    Stat("피해", () => $"{S.Lab.ShellDamage(level):0.#}");
                    Stat("발사", () => $"{s.reload:0.#}초마다");
                    Stat("폭발 반경", () => $"{s.splash:0.#}");
                    Stat("사거리", () => $"{s.minRange:0.#}~{s.range}");
                    break;
                case BuildingType.Laser:
                    Stat("피해", () => $"{S.Lab.LaserDps(level):0.#}/초");
                    Stat("사거리", () => $"{s.range}");
                    Stat("쏠 때 충전", () => $"-{s.chargeUse:0.#}/초", "cost");
                    if (s.chargeUse > 0f) Stat("가득 차면", () => $"{s.chargeCapacity / s.chargeUse:0.#}초 사격");
                    break;
                case BuildingType.Solar:
                    if (b != null) Stat("지금 전력", () => $"+{S.Power.SolarOf(b)}", "gain");
                    Stat("낮", () => $"+{S.Power.SolarPower(level, false)}", "gain");
                    Stat("밤", () => $"+{S.Power.SolarPower(level, true)}", "gain");
                    break;
                case BuildingType.Battery:
                    if (b != null) Stat("저장 (저장소 전체)", () => $"{Mathf.FloorToInt(St.stored)}/{S.Power.BatteryCapacity:0}");
                    else Stat("저장", () => $"{s.batteryCapacity:0}", "gain");
                    Stat("부족할 때", () => $"+{s.batteryOutput}", "gain");
                    break;
                case BuildingType.Relay:
                    Stat("전력 반경", () => $"{s.powerRange:0}");
                    break;
                case BuildingType.Cooler:
                    Stat("채굴 진동", () => $"-{s.noiseCut * 100f:0}%", "gain");
                    if (b != null) Stat("모두 합쳐", () => $"-{100f * (1f - S.Invasion.NoiseLeft):0}%", "gain");
                    break;
                case BuildingType.Radar:
                    Stat("침공까지", () => $"+{s.alarmBonus}초", "gain");
                    Stat("탐지 거리", () => $"{s.range}");
                    break;
                case BuildingType.RepairBay:
                    Stat("메카 수리", () => $"+{s.repairHps} HP/초", "gain");
                    break;
                case BuildingType.Depot:
                    Stat("결정 1개에", () => $"광물 {s.crystalOre:0}", "cost");
                    Stat("만드는 시간", () => $"{S.Mining.RefineTime(level):0.#}초");
                    break;
                case BuildingType.Hq:
                    Stat("전력", () => $"+{C.hq.power}", "gain");
                    break;
                default:
                    Stat("인구 상한", () => $"+{s.crewCap}", "gain");
                    break;
            }
            if (b != null && S.Power.PowerOf(b) > 0) Stat("전력", () => $"{S.Power.PowerOf(b)}", "cost");
        }

        string UpgradeText(Building b) => b.type switch
        {
            BuildingType.Gun => $"초당 {S.Lab.GunDps(2):0.#} 피해",
            BuildingType.Mortar => $"한 발에 {S.Lab.ShellDamage(2):0.#} 피해",
            BuildingType.Laser => $"초당 {S.Lab.LaserDps(2):0.#} 피해",
            BuildingType.Solar => $"전력 낮 +{S.Power.SolarPower(2, false)} · 밤 +{S.Power.SolarPower(2, true)}",
            _ => $"결정 1개에 {S.Mining.RefineTime(b.level + 1):0.#}초"
        };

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
                Tip(make, () => MechInfo[(int)t], () => new[]
                {
                    Fact("체력", $"{S.Lab.MaxHpOf(t):0}"), Fact("피해", $"{S.Lab.DpsOf(t):0.#}/초"), Fact("사거리", $"{S.Lab.RangeOf(t):0.#}"),
                    Fact("전력", m.power > 0 ? $"{m.power}" : null, "cost"), Fact("만드는 시간", $"{m.buildTime:0.#}초"),
                });
            }
            Queue(b.queue.Count, i => b.queue[i].ToString(), () => b.queue.Count > 0 ? b.produce / C.mechs[(int)b.queue[0]].buildTime : 0f, i => S.Factory.CancelMech(b, i));
            var sortie = Box(actions, "sortie");
            var info = Box(sortie, "sortie-info");
            Text(info, "sortie-text", () => "모이면 멀리 출격, 적이 오면 바로 출격");
            var gather = Box(info, "stats");
            Chip(gather, "모이는 수", () => $"{St.sortieSize}기");
            Chip(gather, "대기", () => $"{S.Squad.Waiting}기");
            Text(Slot(sortie, "step", () => S.Squad.SetSortieSize(St.sortieSize - 1), () => St.sortieSize > MechSquad.MinSortie), "step-text", () => "-");
            Text(Slot(sortie, "step", () => S.Squad.SetSortieSize(St.sortieSize + 1), () => St.sortieSize < MechSquad.MaxSortie), "step-text", () => "+");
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
            Role("기지의 중심입니다. 엔지니어를 만들고, 다가오는 적을 포로 쏩니다");
            Gauge(lines, "", () => St.hp / S.Lab.HqMaxHp, () => $"{Mathf.CeilToInt(St.hp)}/{S.Lab.HqMaxHp}");
            Stat("본부 포", () => $"{S.Lab.HqCannonDps:0.#}/초");
            Stat("사거리", () => $"{C.hq.range}");
            Stat("무료 충전", () => $"엔지니어 {C.freeCrew}기", "gain");

            var repair = Act(actions, "repair", () => St.repairCooldown > 0f ? $"수리 +{C.repairHp}  <color=#a3adc8>{Mathf.CeilToInt(St.repairCooldown)}초 뒤</color>" : $"수리 +{C.repairHp}", Repair);
            Prices(repair, C.repairCost);
            Command();
        }

        void Repair()
        {
            string err = S.Repair();
            Do(err);
            if (err == null) SoundManager.Play(Sfx.Success);
        }

        // 본부와 추가 본부가 함께 쓰는 로봇 생산
        void Command(Func<bool> can = null)
        {
            float cost = S.Crew.WorkerCost;
            var worker = Act(actions, "crew", () => $"엔지니어 생산  <color=#a3adc8>{S.Crew.CrewTotal}/{S.Crew.CrewCap}기</color>", () => Do(S.Crew.QueueWorker()), can);
            Prices(worker, cost);
            Tip(worker, () => "캐고, 짓고, 고치는 일꾼입니다. 무료 충전을 넘는 엔지니어는 한 기마다 전력을 씁니다",
                () => new[] { Fact("만드는 시간", $"{C.crewTime:0.#}초"), Fact("무료 충전", $"{C.freeCrew}기까지", "gain"), Fact("넘으면 한 기마다 전력", $"{C.crewPower}", "cost") });
            Queue(St.crewQueue.Count, _ => null, () => St.crewProgress / C.crewTime, i => S.Crew.CancelWorker(i));
        }

        IEnumerable<int> MechIds()
        {
            foreach (var m in Game.View.Mechs.Picked) yield return m.id;
        }
    }
}
