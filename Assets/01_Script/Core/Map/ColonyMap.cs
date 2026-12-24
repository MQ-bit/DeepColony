using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    // 지형, 좌표, 구역과 몬스터가 따라가는 길 지도. 무엇이 어느 칸에 서 있는지도 여기서 찾는다.
    public class ColonyMap
    {
        readonly GameConfig config;
        readonly GameState state;
        int[] nextBlock;
        // 화면이 매 프레임 칸 수천 개의 주인을 물어서, 목록을 훑지 않게 칸마다 적어 둔다
        Building[] buildingGrid;
        Miner[] minerGrid;

        internal ColonyMap(GameConfig config, GameState state)
        {
            this.config = config;
            this.state = state;
            Terrain = TerrainGen.Generate(config.mapSeed, BlocksPerSide, config.cellsPerRegion / 2, config.startRegion, out var ramps);
            RampDirs = ramps;
            BuildRoutes();
        }

        public int GridSide => config.regionsPerSide * config.cellsPerRegion;
        public int BlocksPerSide => GridSide / 2;
        /// <summary>블록(2×2칸)마다 높이. 시드에서 다시 만들 수 있어 저장하지 않는다.</summary>
        public int[] Terrain { get; }
        public int[] RampDirs { get; }
        public bool Reachable(int block) => nextBlock[block] >= 0;
        public int NextBlock(int block) => nextBlock[block];
        /// <summary>시설이나 채굴기가 서거나 사라질 때마다 오른다.</summary>
        public int LayoutVersion { get; private set; }

        // 건설·철거 시 본부(본부를 잃으면 남은 시설 모두)에서 역탐색한다. 열린 통로를 모두 탐색한 뒤에만
        // 막힌 블록을 통과시켜, 본부를 완전히 둘러싸도 웨이브가 멈추지 않는다.
        internal void BuildRoutes()
        {
            int n = BlocksPerSide;
            nextBlock = new int[n * n];
            Array.Fill(nextBlock, -1);
            var queue = new Queue<int>();
            var blocked = new Queue<int>();
            var occupied = new bool[n * n];
            LayoutVersion++;
            buildingGrid = new Building[GridSide * GridSide];
            minerGrid = new Miner[GridSide * GridSide];
            void Mark<T>(T[] grid, T owner, int gx, int gy, int w, int h)
            {
                for (int y = gy; y < gy + h; y++)
                    for (int x = gx; x < gx + w; x++)
                        grid[y * GridSide + x] = owner;
                for (int by = gy / 2; by <= (gy + h - 1) / 2; by++)
                    for (int bx = gx / 2; bx <= (gx + w - 1) / 2; bx++)
                        occupied[by * n + bx] = true;
            }
            foreach (var b in state.buildings)
            {
                var size = SizeOf(b.type);
                Mark(buildingGrid, b, b.gx, b.gy, size.w, size.h);
            }
            foreach (var m in state.miners) Mark(minerGrid, m, m.gx, m.gy, MinerSize, MinerSize);
            int x = (int)((HqPos.x + HalfWorld) / (2 * config.cellSize));
            int y = (int)((HqPos.z + HalfWorld) / (2 * config.cellSize));
            void Root(int i)
            {
                nextBlock[i] = i;
                queue.Enqueue(i);
            }
            if (state.hqLost)
            {
                for (int i = 0; i < occupied.Length; i++) if (occupied[i]) Root(i);
            }
            else
                for (int dy = -1; dy <= 0; dy++)
                    for (int dx = -1; dx <= 0; dx++) Root((y + dy) * n + x + dx);
            while (queue.Count > 0 || blocked.Count > 0)
            {
                if (queue.Count == 0) (queue, blocked) = (blocked, queue);
                int i = queue.Dequeue();
                for (int d = 0; d < 4; d++)
                {
                    int j = TerrainGen.Neighbor(i, d, n);
                    if (j < 0 || nextBlock[j] >= 0 || !TerrainGen.CanStep(Terrain, RampDirs, n, i, d)) continue;
                    nextBlock[j] = i;
                    if (occupied[j]) blocked.Enqueue(j);
                    else queue.Enqueue(j);
                }
            }
        }

        public float GroundHeight(float x, float z)
        {
            float size = config.cellSize * 2f;
            float u = (x + HalfWorld) / size, v = (z + HalfWorld) / size;
            if (u < 0 || v < 0 || u >= BlocksPerSide || v >= BlocksPerSide) return 0;
            int i = (int)v * BlocksPerSide + (int)u;
            int d = RampDirs[i];
            if (d < 0) return Terrain[i] * config.cellSize;
            return config.cellSize * (0.5f - (u - (int)u - 0.5f) * Dirs.X[d] - (v - (int)v - 0.5f) * Dirs.Z[d]);
        }

        public int BlockLevel(int bx, int by) => Terrain[by * BlocksPerSide + bx];
        public int LevelAt(int gx, int gy) => BlockLevel(gx / 2, gy / 2);
        public float HalfWorld => GridSide * config.cellSize * 0.5f;

        public (float x, float z) CellCenter(int gx, int gy) =>
            ((gx + 0.5f) * config.cellSize - HalfWorld, (gy + 0.5f) * config.cellSize - HalfWorld);

        // 구역의 월드 중심
        public (float x, float z) RegionCenter(int region)
        {
            var r = state.regions[region];
            int c = config.cellsPerRegion;
            return ((r.x * c + c / 2) * config.cellSize - HalfWorld, (r.y * c + c / 2) * config.cellSize - HalfWorld);
        }

        public (float x, float z) HqPos => RegionCenter(state.startRegion);

        public bool InGrid(int gx, int gy) => gx >= 0 && gy >= 0 && gx < GridSide && gy < GridSide;

        public int RegionOfCell(int gx, int gy) =>
            gy / config.cellsPerRegion * config.regionsPerSide + gx / config.cellsPerRegion;

        /// <summary>첫 본부가 차지한 시작 칸 가운데 4×4. 본부가 부서지면 빈 땅이 된다.</summary>
        public bool IsReservedCell(int gx, int gy)
        {
            int c = config.cellsPerRegion, lx = gx % c, ly = gy % c;
            return !state.hqLost && InGrid(gx, gy) && RegionOfCell(gx, gy) == state.startRegion &&
                lx >= (c - HqSize) / 2 && lx < (c + HqSize) / 2 &&
                ly >= (c - HqSize) / 2 && ly < (c + HqSize) / 2;
        }

        public Landscape LandscapeOf(int region) =>
            TerrainGen.LandscapeAt(state.mapSeed, region, config.regionsPerSide, state.startRegion);

        public float VeinBonus(int region) => LandscapeOf(region) == Landscape.OreBelt ? config.oreBeltBonus : config.veinBonus;
        public float BaseNoise(int region) => config.tierNoise[state.regions[region].tier] *
            (LandscapeOf(region) == Landscape.Ridge ? config.ridgeNoiseScale : 1f);
        public float Salvage(int region) => LandscapeOf(region) == Landscape.Wreck
            ? (float)Math.Floor(config.claimCost[state.regions[region].tier] * config.salvageFraction) : 0f;

        public int TierOf(Miner m) => state.regions[m.region].tier;

        public const int HqSize = 4, MinerSize = 2;

        public static (int w, int h) SizeOf(BuildingType type) => type switch
        {
            BuildingType.Gun or BuildingType.Relay => (1, 1),
            BuildingType.RepairBay => (3, 2),
            BuildingType.LandingPad => (3, 3),
            BuildingType.Hq => (HqSize, HqSize),
            _ => (2, 2)
        };

        public bool IsClaimable(int region)
        {
            var r = state.regions[region];
            if (r.claimed) return false;
            int n = config.regionsPerSide;
            return Claimed(r.x + 1, r.y, n) || Claimed(r.x - 1, r.y, n) || Claimed(r.x, r.y + 1, n) || Claimed(r.x, r.y - 1, n);
        }

        bool Claimed(int x, int y, int n) => x >= 0 && y >= 0 && x < n && y < n && state.regions[y * n + x].claimed;

        public static float Dist(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public Miner MinerAt(int gx, int gy) => InGrid(gx, gy) ? minerGrid[gy * GridSide + gx] : null;

        public Building BuildingAt(int gx, int gy) => InGrid(gx, gy) ? buildingGrid[gy * GridSide + gx] : null;

        public (float x, float z) BuildingCenter(Building b)
        {
            var size = SizeOf(b.type);
            var c = CellCenter(b.gx, b.gy);
            return (c.x + (size.w - 1) * config.cellSize * 0.5f, c.z + (size.h - 1) * config.cellSize * 0.5f);
        }

        public (float x, float z) MinerCenter(Miner m)
        {
            var c = CellCenter(m.gx, m.gy);
            float half = (MinerSize - 1) * config.cellSize * 0.5f;
            return (c.x + half, c.z + half);
        }

        internal (float x, float z) CellCenter(int cell) => CellCenter(cell % GridSide, cell / GridSide);

        internal int CellOf(float x, float z)
        {
            int Axis(float coord) => Math.Max(0, Math.Min(GridSide - 1, (int)((coord + HalfWorld) / config.cellSize)));
            return Axis(z) * GridSide + Axis(x);
        }

        /// <summary>본부·시설·채굴기가 선 칸. 짓는 중인 자리도 막힌 것으로 본다.</summary>
        internal bool IsBlocked(int cell)
        {
            int gx = cell % GridSide, gy = cell / GridSide;
            return IsReservedCell(gx, gy) || BuildingAt(gx, gy) != null || MinerAt(gx, gy) != null;
        }

        // 메카는 다른 시설은 지나가고 본부만 돌아간다
        internal bool IsWall(int cell)
        {
            int gx = cell % GridSide, gy = cell / GridSide;
            return IsReservedCell(gx, gy) || BuildingAt(gx, gy)?.type == BuildingType.Hq;
        }

        public float SpawnDistance => HalfWorld + config.spawnMargin;

        public (float x, float z) SpawnPoint(int dir, float offset) =>
            (Dirs.X[dir] * SpawnDistance - Dirs.Z[dir] * offset,
             Dirs.Z[dir] * SpawnDistance + Dirs.X[dir] * offset);

        internal int EntryBlock(float x, float z)
        {
            int n = BlocksPerSide;
            int Axis(float coord) => Math.Max(0, Math.Min(n - 1, (int)((coord + HalfWorld) / (config.cellSize * 2))));
            return Axis(z) * n + Axis(x);
        }

        // 큰 시설도 옆에 붙으면 닿도록 중심이 아니라 가장 가까운 변까지 잰다
        internal float DistToArea(float x, float z, int gx, int gy, int w, int h)
        {
            float half = config.cellSize * 0.5f;
            var lo = CellCenter(gx, gy);
            var hi = CellCenter(gx + w - 1, gy + h - 1);
            float dx = Math.Max(0f, Math.Max(lo.x - half - x, x - hi.x - half));
            float dz = Math.Max(0f, Math.Max(lo.z - half - z, z - hi.z - half));
            return Dist(dx, dz, 0f, 0f);
        }

        // 걸치기만 한 것은 치지 않는다. 가장 먼 모서리까지 들어와야 한다
        internal bool Covers(float x, float z, float range, int gx, int gy, int w, int h)
        {
            float half = config.cellSize * 0.5f;
            var lo = CellCenter(gx, gy);
            var hi = CellCenter(gx + w - 1, gy + h - 1);
            float dx = Math.Max(x - lo.x + half, hi.x + half - x);
            float dz = Math.Max(z - lo.z + half, hi.z + half - z);
            return Dist(dx, dz, 0f, 0f) <= range + 1e-3f;
        }

        public float DistToHq(Enemy e)
        {
            var hq = HqPos;
            return Dist(e.x, e.z, hq.x, hq.z);
        }
    }
}
