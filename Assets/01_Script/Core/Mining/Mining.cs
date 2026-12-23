using System;
using static DeepColony.Core.ColonyMap;

namespace DeepColony.Core
{
    // 돌과 채굴기에서 광물·결정을 캐고, 정제소에서 광물을 결정으로 바꾼다.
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

        // 채굴기 한 대가 로봇 한 기로 초당 3을 캐므로, 손으로는 그 10분의 1만 캐야 채굴기를 지을 이유가 남는다
        const float HandShare = 0.5f;

        float DigRate => crew.IdleCrew * config.rockRate * lab.BonusOf(Research.Work) * lab.MineGain;

        public float RockIncome => ore.HarvestCell >= 0 ? DigRate : 0f;

        /// <summary>돌이 다 떨어졌을 때 노는 로봇이 빈 광맥을 손으로 캐서 얻는 초당 광물.</summary>
        public float HandIncome => ore.HarvestCell < 0 && ore.DigCell >= 0 ? DigRate * HandShare : 0f;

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
            return BaseRate(m.region, m.onVein) * (m.level > 1 ? config.miner.upgradeOutputMul : 1f);
        }

        /// <summary>이 칸에 강화하지 않은 채굴기를 놓았을 때의 초당 광물.</summary>
        public float OreRateAt(int gx, int gy) => BaseRate(map.RegionOfCell(gx, gy), ore.DepositAt(gx, gy) == Deposit.Vein);

        float BaseRate(int region, bool vein) => config.tierRate[state.regions[region].tier] * (vein ? map.VeinBonus(region) : 1f) * lab.DriverBonus * lab.MineGain;

        public float OreIncome => RockIncome + HandIncome + (state.allOut > 0f ? 0f : MinerIncome);

        /// <summary>총력전으로 멈춘 채굴기까지 넣은 수입. 방어 보상이 총력전 때문에 줄지 않게 한다.</summary>
        public float FullIncome => RockIncome + HandIncome + MinerIncome;

        float MinerIncome
        {
            get
            {
                float r = 0f;
                foreach (var m in state.miners) if (m.Active) r += OreRateOf(m);
                return r;
            }
        }

        /// <summary>지금 돌아가는 정제소와 채굴기가 1분에 만드는 결정. 처치 보상은 넣지 않는다.</summary>
        public float CrystalsPerMinute
        {
            get
            {
                float r = 0f, cost = config.Of(BuildingType.Depot).crystalOre;
                foreach (var b in state.buildings)
                    if (b.type == BuildingType.Depot && b.Active && state.ore >= cost) r += 60f / RefineTime(b.level);
                if (state.allOut > 0f) return r;
                foreach (var m in state.miners)
                    if (m.Active && (m.crystal || m.level > 1)) r += 60f / config.Of(m).crystalInterval;
                return r;
            }
        }

        /// <summary>정제소가 결정 하나를 만드는 시간(초).</summary>
        public float RefineTime(int level) => config.Of(BuildingType.Depot).crystalInterval / level;

        internal void StepRefineries(float dt)
        {
            float cost = config.Of(BuildingType.Depot).crystalOre;
            foreach (var b in state.buildings)
            {
                if (b.type != BuildingType.Depot || !b.Active) continue;
                float time = RefineTime(b.level);
                b.produce = Math.Min(time, b.produce + dt);
                if (b.produce < time - 1e-3f || state.ore < cost) continue;
                b.produce = 0f;
                state.ore -= cost;
                state.crystals++;
            }
        }

        internal void StepRocks(float dt)
        {
            var s = state;
            float hand = HandIncome * dt;
            s.ore += hand;
            s.totalOreMined += hand;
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
            if (s.allOut > 0f) return;
            foreach (var m in s.miners)
            {
                if (!m.Active) continue;
                float interval = config.Of(m).crystalInterval;
                if (m.crystal || m.level > 1) m.crystalProgress += dt;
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
