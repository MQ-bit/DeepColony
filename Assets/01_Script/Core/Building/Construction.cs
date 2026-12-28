using System;
using System.Collections.Generic;
using static DeepColony.Core.ColonyMap;

namespace DeepColony.Core
{
    // 짓기·강화·철거·개척 명령과 건설 현장. 명령은 실패 사유 문자열을 돌려주고 성공이면 null.
    public class Construction
    {
        readonly GameConfig config;
        readonly GameState state;
        readonly List<Notice> notices;
        readonly ColonyMap map;
        readonly OreField ore;
        readonly Crew crew;
        readonly PowerGrid power;
        readonly MechFactory factory;
        readonly ResearchLab lab;

        internal Construction(GameConfig config, GameState state, List<Notice> notices, ColonyMap map, OreField ore, Crew crew, PowerGrid power, MechFactory factory, ResearchLab lab)
        {
            this.config = config;
            this.state = state;
            this.notices = notices;
            this.map = map;
            this.ore = ore;
            this.crew = crew;
            this.power = power;
            this.factory = factory;
            this.lab = lab;
        }

        // 남서쪽 칸이 기준점이다. 시설 하나는 한 구역 안에 있어야 한다.
        bool AreaFree(int gx, int gy, int w, int h, bool miner, bool ignoreRocks = false)
        {
            if (!map.InGrid(gx, gy) || !map.InGrid(gx + w - 1, gy + h - 1)) return false;
            int region = map.RegionOfCell(gx, gy);
            if (!state.regions[region].claimed || region != map.RegionOfCell(gx + w - 1, gy + h - 1)) return false;
            for (int y = gy; y < gy + h; y++)
                for (int x = gx; x < gx + w; x++)
                {
                    if (map.IsReservedCell(x, y) || (!ignoreRocks && ore.RockAt(x, y) > 0f) || map.LevelAt(x, y) != 0 || map.BuildingAt(x, y) != null || map.MinerAt(x, y) != null)
                        return false;
                    if (ore.DepositAt(x, y) != Deposit.None && (!miner || ore.MinerOrigin(x, y) != (gx, gy))) return false;
                }
            return true;
        }

        public bool CanBuildAt(int gx, int gy, BuildingType type = BuildingType.Gun)
        {
            var size = SizeOf(type);
            return AreaFree(gx, gy, size.w, size.h, false);
        }

        public bool CanPlaceMinerAt(int gx, int gy)
        {
            var origin = ore.MinerOrigin(gx, gy);
            return AreaFree(origin.x, origin.y, MinerSize, MinerSize, true);
        }

        // type이 null이면 채굴기다
        bool Fits(int gx, int gy, BuildingType? type, bool ignoreRocks)
        {
            if (type is BuildingType t)
            {
                var size = SizeOf(t);
                return AreaFree(gx, gy, size.w, size.h, false, ignoreRocks);
            }
            return ore.MinerOrigin(gx, gy) == (gx, gy) && AreaFree(gx, gy, MinerSize, MinerSize, true, ignoreRocks);
        }

        /// <summary>누른 칸을 포함해 지을 수 있는 자리의 남서쪽 칸. 없으면 돌만 치우면 되는 자리, 그것도 없으면 누른 칸이다. type이 null이면 채굴기다.</summary>
        public (int x, int y) SpotFor(int gx, int gy, BuildingType? type)
        {
            var (w, h) = type is BuildingType t ? SizeOf(t) : (MinerSize, MinerSize);
            foreach (bool ignoreRocks in new[] { false, true })
                for (int y = gy; y > gy - h; y--)
                    for (int x = gx; x > gx - w; x--)
                        if (Fits(x, y, type, ignoreRocks)) return (x, y);
            return (gx, gy);
        }

        /// <summary>남은 돌만 캐면 지을 수 있는 자리인지. type이 null이면 채굴기다.</summary>
        public bool BlockedByRocks(int gx, int gy, BuildingType? type) => !Fits(gx, gy, type, false) && Fits(gx, gy, type, true);

        /// <summary>돌 위에 주문해서 돌을 다 캘 때까지 기다리는 현장인지.</summary>
        public bool WaitsForRocks(Miner m) => !m.Built && ore.RocksIn(m.gx, m.gy, MinerSize, MinerSize);
        public bool WaitsForRocks(Building b) => !b.Built && ore.RocksIn(b.gx, b.gy, SizeOf(b.type).w, SizeOf(b.type).h);

        public float CostOf(BuildingType t) => config.Of(t).ore;

        public string PlaceMiner(int gx, int gy)
        {
            if (state.Over) return "게임이 끝났습니다";
            (gx, gy) = ore.MinerOrigin(gx, gy);
            if (!Fits(gx, gy, null, true)) return "같은 구역 안에 2×2 평지가 필요합니다";
            int region = map.RegionOfCell(gx, gy);
            var deposit = ore.DepositAt(gx, gy);
            float cost = config.miner.ore;
            if (state.ore < cost) return $"광물 {Math.Ceiling(cost - state.ore)} 부족";
            state.ore -= cost;
            state.miners.Add(new Miner
            {
                id = state.nextId++,
                region = region,
                gx = gx,
                gy = gy,
                crystal = deposit == Deposit.Crystal,
                onVein = deposit == Deposit.Vein,
                build = config.miner.buildTime,
                spent = cost,
                order = state.nextOrder++,
            });
            map.BuildRoutes();
            state.envClockStarted = true;
            return null;
        }

        public string Build(int gx, int gy, BuildingType type)
        {
            if (state.Over) return "게임이 끝났습니다";
            if (!Fits(gx, gy, type, true)) return "같은 구역 안에 건물 크기만큼 빈 평지가 필요합니다";
            float cost = CostOf(type);
            if (state.ore < cost) return $"광물 {Math.Ceiling(cost - state.ore)} 부족";
            state.ore -= cost;
            state.buildings.Add(new Building
            {
                id = state.nextId++,
                gx = gx,
                gy = gy,
                type = type,
                build = config.Of(type).buildTime,
                spent = cost,
                order = state.nextOrder++,
            });
            map.BuildRoutes();
            state.envClockStarted = true;
            return null;
        }

        public string UpgradeMiner(Miner m)
        {
            if (state.Over) return "게임이 끝났습니다";
            if (m.level > 1) return "이미 강화했습니다";
            if (!m.Built) return "건설 중입니다";
            if (state.ore < config.miner.upgradeOre) return $"광물 {Math.Ceiling(config.miner.upgradeOre - state.ore)} 부족";
            state.ore -= config.miner.upgradeOre;
            m.spent += config.miner.upgradeOre;
            m.level = 2;
            m.enabled = false;
            m.starved = false;
            m.build = config.miner.buildTime;
            m.order = state.nextOrder++;
            return null;
        }

        public static bool CanUpgrade(BuildingType t) => t is BuildingType.Gun or BuildingType.Mortar or BuildingType.Laser or BuildingType.Solar or BuildingType.Depot;
        public float UpgradeOreOf(Building b) => config.Of(b.type).upgradeOre * b.level;

        public string UpgradeBuilding(Building b)
        {
            if (state.Over) return "게임이 끝났습니다";
            if (!CanUpgrade(b.type)) return "강화할 수 없는 시설입니다";
            if (b.level >= b.MaxLevel) return "이미 강화했습니다";
            if (!b.Built) return "건설 중입니다";
            float cost = UpgradeOreOf(b);
            int crystals = config.Of(b.type).upgradeCrystal;
            if (state.ore < cost) return $"광물 {Math.Ceiling(cost - state.ore)} 부족";
            if (state.crystals < crystals) return $"결정 {crystals - state.crystals}개 부족";
            state.ore -= cost;
            state.crystals -= crystals;
            b.spent += cost;
            b.level++;
            b.enabled = false;
            b.starved = false;
            b.build = config.Of(b.type).buildTime;
            b.order = state.nextOrder++;
            return null;
        }

        public string SetMinerEnabled(Miner m, bool on)
        {
            if (!m.Built) return "건설 중입니다";
            if (on && !m.enabled)
            {
                int lack = power.PowerCommitted(1) + power.PowerOf(m) - power.PowerSupply;
                if (lack > 0) return $"전력 {lack} 부족";
                if (crew.Spare <= 0) return "엔지니어 부족 — 본부에서 생산하세요";
            }
            m.enabled = on;
            m.starved = false;
            return null;
        }

        public string SetBuildingEnabled(Building b, bool on)
        {
            if (power.IsPassive(b.type)) return "끌 수 없는 시설입니다";
            if (!b.Built) return "건설 중입니다";
            if (on && !b.enabled)
            {
                int lack = power.PowerCommitted() + power.PowerOf(b) - power.PowerSupply;
                if (lack > 0) return $"전력 {lack} 부족";
            }
            b.enabled = on;
            b.starved = false;
            return null;
        }

        public void DemolishMiner(Miner m)
        {
            state.ore += OreRefundOf(m);
            RemoveMiner(m);
        }

        internal void RemoveMiner(Miner m)
        {
            state.miners.Remove(m);
            map.BuildRoutes();
        }

        public float OreRefundOf(Miner m) => (float)Math.Floor(m.spent / 2f);
        public float OreRefundOf(Building b) => (float)Math.Floor(b.spent / 2f);
        public int CrystalRefundOf(Building b) => b.level > 1 ? config.Of(b.type).upgradeCrystal / 2 : 0;

        public void DemolishBuilding(Building b)
        {
            state.ore += OreRefundOf(b);
            state.crystals += CrystalRefundOf(b);
            RemoveBuilding(b);
        }

        internal void RemoveBuilding(Building b)
        {
            while (b.queue.Count > 0) factory.CancelMech(b, b.queue.Count - 1);
            state.buildings.Remove(b);
            if (!state.HasHq) crew.RefundCrewQueue();
            map.BuildRoutes();
            power.EnforcePower();
        }

        public string ClaimRegion(int region)
        {
            if (state.Over) return "게임이 끝났습니다";
            if (region < 0 || region >= state.regions.Count) return "잘못된 칸입니다";
            var r = state.regions[region];
            if (r.claimed) return "이미 개척했습니다";
            if (!map.IsClaimable(region)) return "개척한 칸과 붙은 칸만 개척할 수 있습니다";
            int need = config.claimDefenses[r.tier];
            if (state.defenses < need) return $"침공 방어 {need}회 필요 (현재 {state.defenses}회)";
            float cost = config.claimCost[r.tier];
            if (state.ore < cost) return $"광물 {Math.Ceiling(cost - state.ore)} 부족";
            state.ore -= cost;
            r.claimed = true;
            float salvage = map.Salvage(region);
            if (salvage > 0)
            {
                state.ore += salvage;
                notices.Add(new Notice(NoticeKind.Salvage, "추락선 잔해 회수!", $"광물 +{salvage}"));
            }
            return null;
        }

        // 놀고 있는 로봇은 캐던 자리(없으면 본부 가장자리)에서 출발한다
        // shortcut: 맨해튼 거리에 30%를 더해 길이 꺾이는 것을 어림한다. 화면 로봇이 늦게 닿으면 실제 경로 길이로 바꾼다
        public float WalkTime(int gx, int gy)
        {
            var c = map.CellCenter(gx, gy);
            // 움직이는 로봇이 없으면 본부 앞에서 쉬던 로봇이 나간다
            int rock = crew.IdleCrew > 0 ? ore.DigCell : -1;
            var from = rock >= 0 ? map.CellCenter(rock % map.GridSide, rock / map.GridSide) : map.HqPos;
            float d = Math.Abs(c.x - from.x) + Math.Abs(c.z - from.z) - (rock >= 0 ? 0f : HqSize * config.cellSize * 0.5f);
            return Math.Max(0f, d) * 1.3f / lab.WorkerSpeed;
        }

        int FirstWaiting
        {
            get
            {
                int first = int.MaxValue;
                foreach (var m in state.miners) if (!m.Built && !m.builder && !WaitsForRocks(m)) first = Math.Min(first, m.order);
                foreach (var b in state.buildings) if (!b.Built && !b.builder && !WaitsForRocks(b)) first = Math.Min(first, b.order);
                return first;
            }
        }

        /// <summary>로봇을 기다리는 현장 중 다음 차례인지.</summary>
        public bool IsNext(int order) => order <= FirstWaiting;

        /// <summary>다음에 손이 비는 로봇이 이 현장부터 짓게 한다.</summary>
        public void BuildFirst(Building b) => b.order = FirstWaiting - 1;
        public void BuildFirst(Miner m) => m.order = FirstWaiting - 1;

        // 놀고 있는 로봇이 있는 동안 먼저 주문한 현장부터 한 기씩 보낸다
        void AssignBuilders()
        {
            while (crew.IdleCrew + state.crewOff > 0)
            {
                Miner miner = null;
                Building building = null;
                int first = int.MaxValue;
                foreach (var m in state.miners)
                    if (!m.Built && !m.builder && m.order < first && !WaitsForRocks(m)) { miner = m; first = m.order; }
                foreach (var b in state.buildings)
                    if (!b.Built && !b.builder && b.order < first && !WaitsForRocks(b)) { building = b; first = b.order; }
                if (building != null)
                {
                    building.walk = WalkTime(building.gx, building.gy);
                    building.builder = true;
                }
                else if (miner != null)
                {
                    miner.walk = WalkTime(miner.gx, miner.gy);
                    miner.builder = true;
                }
                else return;
                power.SettleWorkers();
            }
        }

        // 로봇이 도착한 뒤에야 건설이 진행된다
        bool StepSite(ref bool builder, ref float walk, ref float build, float dt)
        {
            if (!builder) return false;
            if (walk > 0f)
            {
                walk -= dt;
                return false;
            }
            build -= dt * lab.BonusOf(Research.Work);
            if (build > 1e-3f) return false;
            builder = false;
            return true;
        }

        internal void StepConstruction(float dt)
        {
            AssignBuilders();
            foreach (var m in state.miners)
            {
                if (m.Built || !StepSite(ref m.builder, ref m.walk, ref m.build, dt)) continue;
                m.enabled = power.PowerCommitted(1) + power.PowerOf(m) <= power.PowerSupply && crew.Spare > 0;
                m.starved = !m.enabled;
            }
            foreach (var b in state.buildings)
            {
                if (b.Built || !StepSite(ref b.builder, ref b.walk, ref b.build, dt)) continue;
                b.enabled = power.IsPassive(b.type) || power.PowerCommitted() + power.PowerOf(b) <= power.PowerSupply;
                b.starved = !b.enabled;
            }
        }
    }
}
