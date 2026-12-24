using System;
using System.Collections.Generic;
using static DeepColony.Core.ColonyMap;

namespace DeepColony.Core
{
    // 광맥·결정맥의 자리와 땅 위의 돌.
    public class OreField
    {
        readonly GameConfig config;
        readonly GameState state;
        readonly ColonyMap map;
        readonly Deposit[] deposits;

        internal OreField(GameConfig config, GameState state, ColonyMap map)
        {
            this.config = config;
            this.state = state;
            this.map = map;
            deposits = new Deposit[map.GridSide * map.GridSide];
            PlaceDeposits();
            if (state.rocks.Length == 0) PlaceRocks();
            SortCells();
        }

        public Deposit DepositAt(int gx, int gy) =>
            map.InGrid(gx, gy) ? deposits[(gy - gy % MinerSize) * map.GridSide + gx - gx % MinerSize] : Deposit.None;

        public (int x, int y) MinerOrigin(int gx, int gy) => DepositAt(gx, gy) == Deposit.None
            ? (gx, gy) : (gx - gx % MinerSize, gy - gy % MinerSize);

        public List<(int gx, int gy)> DepositsIn(int region, Deposit kind)
        {
            var list = new List<(int, int)>();
            int c = config.cellsPerRegion, ox = region % config.regionsPerSide * c, oy = region / config.regionsPerSide * c;
            for (int ly = 0; ly < c; ly++)
                for (int lx = 0; lx < c; lx++)
                    if (deposits[(oy + ly) * map.GridSide + ox + lx] == kind) list.Add((ox + lx, oy + ly));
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

        // 매장물이 없는 평지 칸에 구역마다 같은 수를 시드로 뿌린다
        void PlaceRocks()
        {
            state.rocks = new float[map.GridSide * map.GridSide];
            int c = config.cellsPerRegion;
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
                    free.RemoveAt(pick);
                }
            }
        }

        int[] rockOrder = new int[0], veinOrder = new int[0];

        // 캐는 순서대로, 본부에서 가까운 칸부터
        void SortCells()
        {
            var hq = map.HqPos;
            float DistOf(int i)
            {
                var p = map.CellCenter(i % map.GridSide, i / map.GridSide);
                return Dist(p.x, p.z, hq.x, hq.z);
            }
            int Nearer(int a, int b) => DistOf(a) != DistOf(b) ? DistOf(a).CompareTo(DistOf(b)) : a.CompareTo(b);
            var rocks = new List<int>();
            for (int i = 0; i < state.rocks.Length; i++) if (state.rocks[i] > 0f) rocks.Add(i);
            rocks.Sort(Nearer);
            rockOrder = rocks.ToArray();
            var veins = new List<int>();
            for (int gy = 0; gy < map.GridSide; gy += MinerSize)
                for (int gx = 0; gx < map.GridSide; gx += MinerSize)
                    if (DepositAt(gx, gy) == Deposit.Vein) veins.Add(gy * map.GridSide + gx);
            veins.Sort(Nearer);
            veinOrder = veins.ToArray();
        }

        public float RockAt(int gx, int gy) => map.InGrid(gx, gy) ? state.rocks[gy * map.GridSide + gx] : 0f;

        /// <summary>지금 캐는 돌의 칸 번호(gy * GridSide + gx). 먼저 캐라고 고른 돌, 그다음은 본부에서 가까운 순이다. 개척한 칸에 남은 돌이 없으면 -1.</summary>
        public int HarvestCell
        {
            get
            {
                foreach (int i in HarvestCells()) return i;
                return -1;
            }
        }

        /// <summary>이 자리에 아직 캐지 않은 돌이 있는지.</summary>
        public bool RocksIn(int gx, int gy, int w, int h)
        {
            for (int y = gy; y < gy + h; y++)
                for (int x = gx; x < gx + w; x++)
                    if (RockAt(x, y) > 0f) return true;
            return false;
        }

        // 돌 위에 주문한 현장은 그 돌을 다 캐야 지을 수 있다. 먼저 주문한 현장부터
        IEnumerable<int> SiteRocks()
        {
            foreach (var m in state.miners)
                if (!m.Built)
                    foreach (int i in RocksOf(m.gx, m.gy, MinerSize, MinerSize)) yield return i;
            foreach (var b in state.buildings)
            {
                if (b.Built) continue;
                var (w, h) = SizeOf(b.type);
                foreach (int i in RocksOf(b.gx, b.gy, w, h)) yield return i;
            }
        }

        IEnumerable<int> RocksOf(int gx, int gy, int w, int h)
        {
            for (int y = gy; y < gy + h; y++)
                for (int x = gx; x < gx + w; x++)
                    if (CanHarvest(y * map.GridSide + x)) yield return y * map.GridSide + x;
        }

        /// <summary>캘 수 있는 돌을 캐는 순서대로. 먼저 캐라고 고른 돌, 현장에 깔린 돌, 그다음은 본부에서 가까운 순이다.</summary>
        public IEnumerable<int> HarvestCells()
        {
            if (CanHarvest(state.firstRock)) yield return state.firstRock;
            foreach (int i in SiteRocks()) if (i != state.firstRock) yield return i;
            foreach (int i in rockOrder)
            {
                int gx = i % map.GridSide, gy = i / map.GridSide;
                if (i != state.firstRock && CanHarvest(i) && map.BuildingAt(gx, gy) == null && map.MinerAt(gx, gy) == null) yield return i;
            }
        }

        /// <summary>채굴기도 시설도 없는 개척한 칸의 광맥(왼쪽 아래 칸 번호). 본부에서 가까운 순이다.</summary>
        public IEnumerable<int> BareVeins()
        {
            foreach (int i in veinOrder)
            {
                int gx = i % map.GridSide, gy = i / map.GridSide;
                if (!state.regions[map.RegionOfCell(gx, gy)].claimed) continue;
                bool bare = true;
                for (int k = 0; k < MinerSize * MinerSize; k++) bare &= !map.IsBlocked(i + k % MinerSize + k / MinerSize * map.GridSide);
                if (bare) yield return i;
            }
        }

        /// <summary>노는 로봇이 지금 캐는 칸. 돌이 먼저고, 돌이 없으면 빈 광맥이다. 둘 다 없으면 -1.</summary>
        public int DigCell
        {
            get
            {
                foreach (int i in HarvestCells()) return i;
                foreach (int i in BareVeins()) return i;
                return -1;
            }
        }

        internal bool CanHarvest(int i) => i >= 0 && state.rocks[i] > 0f && state.regions[map.RegionOfCell(i % map.GridSide, i / map.GridSide)].claimed;
    }
}
