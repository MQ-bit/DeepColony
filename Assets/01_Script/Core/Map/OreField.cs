using System;
using System.Collections.Generic;
using static DeepColony.Core.ColonyMap;

namespace DeepColony.Core
{
    // 광맥·결정맥의 자리와 칸마다 남은 매장량, 땅 위의 돌.
    public class OreField
    {
        readonly GameConfig config;
        readonly GameState state;
        readonly ColonyMap map;
        readonly ResearchLab lab;
        readonly Deposit[] deposits;

        internal OreField(GameConfig config, GameState state, ColonyMap map, ResearchLab lab)
        {
            this.config = config;
            this.state = state;
            this.map = map;
            this.lab = lab;
            deposits = new Deposit[map.GridSide * map.GridSide];
            PlaceDeposits();
            state.ground = new float[map.GridSide * map.GridSide];
            for (int i = 0; i < state.ground.Length; i++) state.ground[i] = CapacityOf(i % map.GridSide, i / map.GridSide);
            PlaceRocks();
        }

        /// <summary>다 캔 매장물은 None이다.</summary>
        public Deposit DepositAt(int gx, int gy)
        {
            if (!map.InGrid(gx, gy)) return Deposit.None;
            int i = BlockOf(gx, gy);
            return deposits[i] != Deposit.None && state.ground[i] > 0f ? deposits[i] : Deposit.None;
        }

        int BlockOf(int gx, int gy) => (gy - gy % MinerSize) * map.GridSide + gx - gx % MinerSize;

        // 칸 하나에 처음 묻힌 양
        float CapacityOf(int gx, int gy)
        {
            int block = BlockOf(gx, gy), region = map.RegionOfCell(gx, gy);
            float rate = config.tierRate[state.regions[region].tier];
            float total = deposits[block] switch
            {
                Deposit.Crystal => config.crystalGround,
                Deposit.Vein => rate * map.VeinBonus(region) * config.veinGroundTime,
                _ => rate * config.groundTime
            };
            // 시드 0은 고정 배치라 매장량도 고르게 둔다
            if (config.mapSeed != 0)
            {
                uint h = (config.mapSeed + 1u) * 2654435761u ^ (uint)(block + 1) * 2246822519u;
                h ^= h >> 15; h *= 3266489917u; h ^= h >> 13;
                total *= 1f + config.groundSpread * (h % 1000 / 499.5f - 1f);
            }
            return total / (MinerSize * MinerSize);
        }

        float SumBlock(int gx, int gy, Func<int, int, float> amount)
        {
            float sum = 0f;
            for (int y = gy; y < gy + MinerSize; y++)
                for (int x = gx; x < gx + MinerSize; x++)
                    if (map.InGrid(x, y)) sum += amount(x, y);
            return sum;
        }

        /// <summary>이 자리에 채굴기를 놓으면 캘 수 있는 양. 결정맥이면 결정 개수다.</summary>
        public float GroundAt(int gx, int gy)
        {
            (gx, gy) = MinerOrigin(gx, gy);
            return SumBlock(gx, gy, (x, y) => state.ground[y * map.GridSide + x]);
        }

        /// <summary>강화하지 않은 채굴기를 놓았을 때 실제로 얻는 양.</summary>
        public float ReserveAt(int gx, int gy) =>
            GroundAt(gx, gy) * (DepositAt(gx, gy) == Deposit.Crystal ? 1f : lab.BonusOf(Research.Mining));
        public float ReserveOf(Miner m) => GroundAt(m.gx, m.gy) * YieldOf(m);
        /// <summary>처음 묻혀 있던 양 가운데 캐낸 비율.</summary>
        public float DugOf(Miner m) => 1f - GroundAt(m.gx, m.gy) / SumBlock(m.gx, m.gy, CapacityOf);

        // 채굴량 연구는 캐는 속도와 얻는 양을 함께 늘려, 자리가 마르는 시간은 그대로다
        internal float YieldOf(Miner m) => m.crystal ? 1f : (m.level > 1 ? config.miner.upgradeYieldMul : 1f) * lab.BonusOf(Research.Mining);

        // 네 칸이 같은 비율로 줄어 함께 바닥난다
        internal void DigGround(Miner m, float amount)
        {
            float keep = Math.Max(0f, 1f - amount / GroundAt(m.gx, m.gy));
            for (int y = m.gy; y < m.gy + MinerSize; y++)
                for (int x = m.gx; x < m.gx + MinerSize; x++)
                    state.ground[y * map.GridSide + x] *= keep;
        }

        /// <summary>남은 양을 비우고 구덩이로 남긴다.</summary>
        internal void MarkExhausted(Miner m)
        {
            for (int y = m.gy; y < m.gy + MinerSize; y++)
                for (int x = m.gx; x < m.gx + MinerSize; x++)
                    state.ground[y * map.GridSide + x] = 0f;
            state.pits.Add(m.gy * map.GridSide + m.gx);
        }

        public (int x, int y) MinerOrigin(int gx, int gy) => DepositAt(gx, gy) == Deposit.None
            ? (gx, gy) : (gx - gx % MinerSize, gy - gy % MinerSize);

        public List<(int gx, int gy)> DepositsIn(int region, Deposit kind)
        {
            var list = new List<(int, int)>();
            int c = config.cellsPerRegion, ox = region % config.regionsPerSide * c, oy = region / config.regionsPerSide * c;
            for (int ly = 0; ly < c; ly++)
                for (int lx = 0; lx < c; lx++)
                    if (deposits[(oy + ly) * map.GridSide + ox + lx] == kind && DepositAt(ox + lx, oy + ly) == kind) list.Add((ox + lx, oy + ly));
            return list;
        }

        // 시드 0(테스트·데모)은 고정 배치, 그 밖에는 칸마다 평지 빈 자리에서 시드로 고른다. 지형처럼 시드에서 다시 만들어 저장하지 않는다
        static readonly (int lx, int ly)[] FixedVeins = { (2, 12), (12, 12), (12, 4) };
        static readonly (int lx, int ly) FixedCrystal = (14, 8);

        void PlaceDeposits()
        {
            int c = config.cellsPerRegion;
            for (int r = 0; r < state.regions.Count; r++)
            {
                int ox = r % config.regionsPerSide * c, oy = r / config.regionsPerSide * c;
                bool crystal = state.regions[r].tier >= config.crystalMinTier;
                if (config.mapSeed == 0)
                {
                    for (int k = 0; k < Math.Min(config.veinsPerRegion, FixedVeins.Length); k++)
                        deposits[(oy + FixedVeins[k].ly) * map.GridSide + ox + FixedVeins[k].lx] = Deposit.Vein;
                    if (crystal) deposits[(oy + FixedCrystal.ly) * map.GridSide + ox + FixedCrystal.lx] = Deposit.Crystal;
                    continue;
                }
                var free = new List<int>();
                // 각 2×2 평지 블록의 남서쪽을 매장물 기준점으로 둔다.
                for (int ly = 0; ly < c; ly += MinerSize)
                    for (int lx = 0; lx < c; lx += MinerSize)
                    {
                        int gx = ox + lx, gy = oy + ly;
                        if (map.LandscapeOf(r) == Landscape.Wreck && Math.Abs(2 * lx + 1 - c) <= 3
                            && Math.Abs(2 * ly + 1 - c) <= 3) continue;
                        if (map.LevelAt(gx, gy) == 0 && !map.IsReservedCell(gx, gy)) free.Add(gy * map.GridSide + gx);
                    }
                uint h = config.mapSeed * 2654435761u ^ (uint)(r + 1) * 40503u;
                if (h == 0) h = 1;
                var kind = map.LandscapeOf(r);
                int veins = config.veinsPerRegion;
                if (veins > 0 && kind == Landscape.Plain) veins = Math.Max(1, veins - 2);
                if (veins > 0 && kind == Landscape.OreBelt) veins += 2;
                int want = veins + (crystal ? 1 : 0);
                int anchor = -1;
                for (int k = 0; k < want && free.Count > 0; k++)
                {
                    h ^= h << 13; h ^= h >> 17; h ^= h << 5;
                    int pick = (int)(h % (uint)free.Count);
                    if (kind == Landscape.OreBelt && k < veins)
                    {
                        if (anchor < 0) anchor = free[pick];
                        else
                        {
                            int Distance(int cell) => Math.Abs(cell % map.GridSide - anchor % map.GridSide)
                                + Math.Abs(cell / map.GridSide - anchor / map.GridSide);
                            for (int j = 0; j < free.Count; j++)
                                if (Distance(free[j]) < Distance(free[pick])) pick = j;
                        }
                    }
                    deposits[free[pick]] = k == veins ? Deposit.Crystal : Deposit.Vein;
                    free.RemoveAt(pick);
                }
            }
        }

        // 매장물이 없는 평지 칸에 구역마다 같은 수를 시드로 뿌린다. 지형처럼 시드에서 다시 만든다
        int[] rockOrder = new int[0];

        void PlaceRocks()
        {
            state.rocks = new float[map.GridSide * map.GridSide];
            int c = config.cellsPerRegion;
            var placed = new List<int>();
            for (int r = 0; r < state.regions.Count; r++)
            {
                int ox = r % config.regionsPerSide * c, oy = r / config.regionsPerSide * c;
                var free = new List<int>();
                for (int ly = 0; ly < c; ly++)
                    for (int lx = 0; lx < c; lx++)
                    {
                        int gx = ox + lx, gy = oy + ly;
                        if (map.LevelAt(gx, gy) == 0 && !map.IsReservedCell(gx, gy) && DepositAt(gx, gy) == Deposit.None)
                            free.Add(gy * map.GridSide + gx);
                    }
                uint h = (config.mapSeed + 1u) * 2246822519u ^ (uint)(r + 1) * 3266489917u;
                if (h == 0) h = 1;
                for (int k = 0; k < config.rocksPerRegion && free.Count > 0; k++)
                {
                    h ^= h << 13; h ^= h >> 17; h ^= h << 5;
                    int pick = (int)(h % (uint)free.Count);
                    state.rocks[free[pick]] = config.rockOre;
                    placed.Add(free[pick]);
                    free.RemoveAt(pick);
                }
            }
            var hq = map.HqPos;
            float DistOf(int i)
            {
                var p = map.CellCenter(i % map.GridSide, i / map.GridSide);
                return Dist(p.x, p.z, hq.x, hq.z);
            }
            placed.Sort((a, b) => DistOf(a) != DistOf(b) ? DistOf(a).CompareTo(DistOf(b)) : a.CompareTo(b));
            rockOrder = placed.ToArray();
        }

        public float RockAt(int gx, int gy) => map.InGrid(gx, gy) ? state.rocks[gy * map.GridSide + gx] : 0f;

        /// <summary>지금 캐는 돌의 칸 번호(gy * GridSide + gx). 먼저 캐라고 고른 돌, 그다음은 본부에서 가까운 순이다. 개척한 칸에 남은 돌이 없으면 -1.</summary>
        public int HarvestCell
        {
            get
            {
                if (CanHarvest(state.firstRock)) return state.firstRock;
                foreach (int i in rockOrder) if (CanHarvest(i)) return i;
                return -1;
            }
        }

        internal bool CanHarvest(int i) => i >= 0 && state.rocks[i] > 0f && state.regions[map.RegionOfCell(i % map.GridSide, i / map.GridSide)].claimed;
    }
}
