using System;
using static DeepColony.Core.ColonyMap;

namespace DeepColony.Core
{
    // 돌과 채굴기에서 광물·결정을 캔다.
    public class Mining
    {
        readonly GameConfig config;
        readonly GameState state;
        readonly ColonyMap map;
        readonly OreField ore;
        readonly Crew crew;
        readonly ResearchLab lab;

        internal Mining(GameConfig config, GameState state, ColonyMap map, OreField ore, Crew crew, ResearchLab lab)
        {
            this.config = config;
            this.state = state;
            this.map = map;
            this.ore = ore;
            this.crew = crew;
            this.lab = lab;
        }

        public float RockIncome => ore.HarvestCell >= 0 ? crew.IdleCrew * config.rockRate * lab.BonusOf(Research.Work) * lab.MineGain : 0f;

        /// <summary>노는 로봇이 이 돌부터 캐게 한다. 다 캐면 다시 가까운 돌로 돌아간다.</summary>
        public string MineFirst(int gx, int gy)
        {
            int cell = gy * map.GridSide + gx;
            if (!map.InGrid(gx, gy) || !ore.CanHarvest(cell)) return "캘 수 있는 돌이 없습니다";
            state.firstRock = cell;
            return null;
        }

        public float OreRateOf(Miner m)
        {
            if (m.crystal) return 0f;
            return BaseRate(m.region, m.onVein) * (m.level > 1 ? config.miner.upgradeOutputMul : 1f) * DigSpeedOf(m);
        }

        /// <summary>이 칸에 강화하지 않은 채굴기를 놓았을 때의 초당 광물.</summary>
        public float OreRateAt(int gx, int gy) => BaseRate(map.RegionOfCell(gx, gy), ore.DepositAt(gx, gy) == Deposit.Vein);

        float BaseRate(int region, bool vein) => config.tierRate[state.regions[region].tier] * (vein ? map.VeinBonus(region) : 1f) * lab.MineGain;

        /// <summary>채굴기가 범위 안에 완전히 들어간 가장 가까운 켜진 채굴 가속기. 없으면 null.</summary>
        public Building DepotFor(Miner m)
        {
            Building best = null;
            float bestD = float.MaxValue;
            foreach (var b in state.buildings)
            {
                if (b.type != BuildingType.Depot || !b.Active) continue;
                var p = map.BuildingCenter(b);
                float d = map.DistToArea(p.x, p.z, m.gx, m.gy, MinerSize, MinerSize);
                if (d >= bestD || !map.Covers(p.x, p.z, config.Of(BuildingType.Depot).range, m.gx, m.gy, MinerSize, MinerSize)) continue;
                bestD = d;
                best = b;
            }
            return best;
        }

        public float DigSpeedOf(Miner m) => DepotFor(m) != null ? config.Of(BuildingType.Depot).digSpeed : 1f;

        public float OreIncome
        {
            get
            {
                float r = RockIncome;
                foreach (var m in state.miners) if (m.Active) r += OreRateOf(m);
                return r;
            }
        }

        internal void StepRocks(float dt)
        {
            var s = state;
            float gain = lab.MineGain, dig = RockIncome * dt / gain;
            while (dig > 1e-6f)
            {
                int i = ore.HarvestCell;
                if (i < 0) break;
                float take = Math.Min(dig, s.rocks[i]);
                s.rocks[i] = s.rocks[i] - take < 1e-4f ? 0f : s.rocks[i] - take;
                s.ore += take * gain;
                s.totalOreMined += take * gain;
                dig -= take;
            }
        }

        internal void StepMiners(float dt)
        {
            var s = state;
            foreach (var m in s.miners)
            {
                if (!m.Active) continue;
                float interval = config.Of(m).crystalInterval;
                if (m.crystal || m.level > 1) m.crystalProgress += dt * DigSpeedOf(m);
                if (m.crystalProgress >= interval - 1e-3f)
                {
                    m.crystalProgress -= interval;
                    s.crystals++;
                }
                float o = OreRateOf(m) * dt;
                s.ore += o;
                s.totalOreMined += o;
            }
        }
    }
}
