using System;
using System.Collections.Generic;
using static DeepColony.Core.ColonyMap;

namespace DeepColony.Core
{
    // 돌과 채굴기에서 광물·결정을 캔다.
    public class Mining
    {
        readonly GameConfig config;
        readonly GameState state;
        readonly List<string> notices;
        readonly ColonyMap map;
        readonly OreField ore;
        readonly Crew crew;
        readonly ResearchLab lab;
        readonly Construction construction;

        internal Mining(GameConfig config, GameState state, List<string> notices, ColonyMap map, OreField ore, Crew crew, ResearchLab lab, Construction construction)
        {
            this.config = config;
            this.state = state;
            this.notices = notices;
            this.map = map;
            this.ore = ore;
            this.crew = crew;
            this.lab = lab;
            this.construction = construction;
        }

        public float RockIncome => ore.HarvestCell >= 0 ? crew.IdleCrew * config.rockRate * lab.BonusOf(Research.Mining) : 0f;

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
            float r = config.tierRate[map.TierOf(m)];
            if (m.onVein) r *= map.VeinBonus(m.region);
            if (m.level > 1) r *= config.miner.upgradeOutputMul;
            return r * lab.BonusOf(Research.Mining) * DigSpeedOf(m);
        }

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
            float gain = lab.BonusOf(Research.Mining), dig = RockIncome * dt / gain;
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
            // 다 캔 채굴기는 목록에서 빠지므로 뒤에서부터 돈다
            for (int i = s.miners.Count - 1; i >= 0; i--)
            {
                var m = s.miners[i];
                if (!m.Active) continue;
                float interval = config.Of(m).crystalInterval;
                if (m.crystal || m.level > 1) m.crystalProgress += dt * DigSpeedOf(m);
                if (m.crystalProgress >= interval - 1e-3f)
                {
                    m.crystalProgress -= interval;
                    s.crystals++;
                    if (m.crystal) ore.DigGround(m, 1f);
                }
                if (!m.crystal)
                {
                    float o = Math.Min(OreRateOf(m) * dt, ore.ReserveOf(m));
                    s.ore += o;
                    s.totalOreMined += o;
                    ore.DigGround(m, o / ore.YieldOf(m));
                }
                if (ore.ReserveOf(m) < (m.crystal ? 0.99f : 0.01f)) Exhaust(m);
            }
        }

        void Exhaust(Miner m)
        {
            ore.MarkExhausted(m);
            notices.Add($"{(m.crystal ? "제노 결정맥" : m.onVein ? "황금 페라이트 광맥" : "땅")}을 다 캤습니다 — 채굴기 철거, 광물 +{Math.Floor(m.spent / 2f)}");
            construction.DemolishMiner(m);
        }
    }
}
