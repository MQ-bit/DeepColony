using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    // 한 판의 상태와 규칙. 명령은 실패 사유 문자열을 돌려주고 성공이면 null.
    public partial class GameSession
    {
        public readonly GameConfig Config;
        public readonly GameState State;
        public readonly List<string> Notices = new List<string>();

        public GameSession(GameConfig config)
        {
            Config = config;
            State = new GameState { hp = config.hq.hp, ore = config.startOre, startRegion = config.startRegion, mapSeed = config.mapSeed };
            Terrain = TerrainGen.Generate(config.mapSeed, BlocksPerSide, config.cellsPerRegion / 2, config.startRegion, out var ramps);
            RampDirs = ramps;
            int n = config.regionsPerSide;
            int sx = config.startRegion % n, sy = config.startRegion / n;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int tier = Math.Min(Math.Max(Math.Abs(x - sx), Math.Abs(y - sy)), config.tierRate.Length - 1);
                    State.regions.Add(new Region { x = x, y = y, tier = tier });
                }
            deposits = new Deposit[GridSide * GridSide];
            BuildRoutes();
            PlaceDeposits();
            State.ground = new float[GridSide * GridSide];
            for (int i = 0; i < State.ground.Length; i++) State.ground[i] = CapacityOf(i % GridSide, i / GridSide);
            PlaceRocks();
            State.regions[config.startRegion].claimed = true;
            State.crew = config.startCrew;
            if (config.mapSeed != 0) State.rng = unchecked(config.mapSeed * 2654435761u);
            State.nextDirs = ShuffledDirs();
        }

        public bool Over => State.phase == Phase.Lost;

        // ───── 격자 ─────

        public int GridSide => Config.regionsPerSide * Config.cellsPerRegion;
        public int BlocksPerSide => GridSide / 2;
        /// <summary>블록(2×2칸)마다 높이. 시드에서 다시 만들 수 있어 저장하지 않는다.</summary>
        public int[] Terrain { get; }
        public int[] RampDirs { get; }
        int[] nextBlock;
        public bool Reachable(int block) => nextBlock[block] >= 0;
        public int NextBlock(int block) => nextBlock[block];

        // 건설·철거 시 본부(본부를 잃으면 남은 시설 모두)에서 역탐색한다. 열린 통로를 모두 탐색한 뒤에만
        // 막힌 블록을 통과시켜, 본부를 완전히 둘러싸도 웨이브가 멈추지 않는다.
        void BuildRoutes()
        {
            int n = BlocksPerSide;
            nextBlock = new int[n * n];
            Array.Fill(nextBlock, -1);
            var queue = new Queue<int>();
            var blocked = new Queue<int>();
            var occupied = new bool[n * n];
            void Mark(int gx, int gy, int w, int h)
            {
                for (int by = gy / 2; by <= (gy + h - 1) / 2; by++)
                    for (int bx = gx / 2; bx <= (gx + w - 1) / 2; bx++)
                        occupied[by * n + bx] = true;
            }
            foreach (var b in State.buildings)
            {
                var size = SizeOf(b.type);
                Mark(b.gx, b.gy, size.w, size.h);
            }
            foreach (var m in State.miners) Mark(m.gx, m.gy, MinerSize, MinerSize);
            int x = (int)((HqPos.x + HalfWorld) / (2 * Config.cellSize));
            int y = (int)((HqPos.z + HalfWorld) / (2 * Config.cellSize));
            void Root(int i)
            {
                nextBlock[i] = i;
                queue.Enqueue(i);
            }
            if (State.hqLost)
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
            float size = Config.cellSize * 2f;
            float u = (x + HalfWorld) / size, v = (z + HalfWorld) / size;
            if (u < 0 || v < 0 || u >= BlocksPerSide || v >= BlocksPerSide) return 0;
            int i = (int)v * BlocksPerSide + (int)u;
            int d = RampDirs[i];
            if (d < 0) return Terrain[i] * Config.cellSize;
            return Config.cellSize * (0.5f - (u - (int)u - 0.5f) * Dirs.X[d] - (v - (int)v - 0.5f) * Dirs.Z[d]);
        }

        public int BlockLevel(int bx, int by) => Terrain[by * BlocksPerSide + bx];
        public int LevelAt(int gx, int gy) => BlockLevel(gx / 2, gy / 2);
        public float HalfWorld => GridSide * Config.cellSize * 0.5f;

        public (float x, float z) CellCenter(int gx, int gy) =>
            ((gx + 0.5f) * Config.cellSize - HalfWorld, (gy + 0.5f) * Config.cellSize - HalfWorld);

        // 구역의 월드 중심
        public (float x, float z) RegionCenter(int region)
        {
            var r = State.regions[region];
            int c = Config.cellsPerRegion;
            return ((r.x * c + c / 2) * Config.cellSize - HalfWorld, (r.y * c + c / 2) * Config.cellSize - HalfWorld);
        }

        public (float x, float z) HqPos => RegionCenter(State.startRegion);

        public bool InGrid(int gx, int gy) => gx >= 0 && gy >= 0 && gx < GridSide && gy < GridSide;

        public int RegionOfCell(int gx, int gy) =>
            gy / Config.cellsPerRegion * Config.regionsPerSide + gx / Config.cellsPerRegion;

        /// <summary>첫 본부가 차지한 시작 칸 가운데 4×4. 본부가 부서지면 빈 땅이 된다.</summary>
        public bool IsReservedCell(int gx, int gy)
        {
            int c = Config.cellsPerRegion, lx = gx % c, ly = gy % c;
            return !State.hqLost && InGrid(gx, gy) && RegionOfCell(gx, gy) == State.startRegion &&
                lx >= (c - HqSize) / 2 && lx < (c + HqSize) / 2 &&
                ly >= (c - HqSize) / 2 && ly < (c + HqSize) / 2;
        }

        // ───── 매장물 ─────

        Deposit[] deposits;

        /// <summary>다 캔 매장물은 None이다.</summary>
        public Deposit DepositAt(int gx, int gy)
        {
            if (!InGrid(gx, gy)) return Deposit.None;
            int i = BlockOf(gx, gy);
            return deposits[i] != Deposit.None && State.ground[i] > 0f ? deposits[i] : Deposit.None;
        }

        int BlockOf(int gx, int gy) => (gy - gy % MinerSize) * GridSide + gx - gx % MinerSize;

        // 칸 하나에 처음 묻힌 양
        float CapacityOf(int gx, int gy)
        {
            int block = BlockOf(gx, gy), region = RegionOfCell(gx, gy);
            float rate = Config.tierRate[State.regions[region].tier];
            float total = deposits[block] switch
            {
                Deposit.Crystal => Config.crystalGround,
                Deposit.Vein => rate * VeinBonus(region) * Config.veinGroundTime,
                _ => rate * Config.groundTime
            };
            // 시드 0은 고정 배치라 매장량도 고르게 둔다
            if (Config.mapSeed != 0)
            {
                uint h = (Config.mapSeed + 1u) * 2654435761u ^ (uint)(block + 1) * 2246822519u;
                h ^= h >> 15; h *= 3266489917u; h ^= h >> 13;
                total *= 1f + Config.groundSpread * (h % 1000 / 499.5f - 1f);
            }
            return total / (MinerSize * MinerSize);
        }

        float SumBlock(int gx, int gy, Func<int, int, float> amount)
        {
            float sum = 0f;
            for (int y = gy; y < gy + MinerSize; y++)
                for (int x = gx; x < gx + MinerSize; x++)
                    if (InGrid(x, y)) sum += amount(x, y);
            return sum;
        }

        /// <summary>이 자리에 채굴기를 놓으면 캘 수 있는 양. 결정맥이면 결정 개수다.</summary>
        public float GroundAt(int gx, int gy)
        {
            (gx, gy) = MinerOrigin(gx, gy);
            return SumBlock(gx, gy, (x, y) => State.ground[y * GridSide + x]);
        }

        /// <summary>강화하지 않은 채굴기를 놓았을 때 실제로 얻는 양.</summary>
        public float ReserveAt(int gx, int gy) =>
            GroundAt(gx, gy) * (DepositAt(gx, gy) == Deposit.Crystal ? 1f : BonusOf(Research.Mining));
        public float ReserveOf(Miner m) => GroundAt(m.gx, m.gy) * YieldOf(m);
        /// <summary>처음 묻혀 있던 양 가운데 캐낸 비율.</summary>
        public float DugOf(Miner m) => 1f - GroundAt(m.gx, m.gy) / SumBlock(m.gx, m.gy, CapacityOf);

        // 채굴량 연구는 캐는 속도와 얻는 양을 함께 늘려, 자리가 마르는 시간은 그대로다
        float YieldOf(Miner m) => m.crystal ? 1f : (m.level > 1 ? Config.miner.upgradeYieldMul : 1f) * BonusOf(Research.Mining);

        // 네 칸이 같은 비율로 줄어 함께 바닥난다
        void DigGround(Miner m, float amount)
        {
            float keep = Math.Max(0f, 1f - amount / GroundAt(m.gx, m.gy));
            for (int y = m.gy; y < m.gy + MinerSize; y++)
                for (int x = m.gx; x < m.gx + MinerSize; x++)
                    State.ground[y * GridSide + x] *= keep;
        }

        void Exhaust(Miner m)
        {
            for (int y = m.gy; y < m.gy + MinerSize; y++)
                for (int x = m.gx; x < m.gx + MinerSize; x++)
                    State.ground[y * GridSide + x] = 0f;
            State.pits.Add(m.gy * GridSide + m.gx);
            Notices.Add($"{(m.crystal ? "제노 결정맥" : m.onVein ? "황금 페라이트 광맥" : "땅")}을 다 캤습니다 — 채굴기 철거, 광물 +{Math.Floor(m.spent / 2f)}");
            DemolishMiner(m);
        }

        public (int x, int y) MinerOrigin(int gx, int gy) => DepositAt(gx, gy) == Deposit.None
            ? (gx, gy) : (gx - gx % MinerSize, gy - gy % MinerSize);

        public List<(int gx, int gy)> DepositsIn(int region, Deposit kind)
        {
            var list = new List<(int, int)>();
            int c = Config.cellsPerRegion, ox = region % Config.regionsPerSide * c, oy = region / Config.regionsPerSide * c;
            for (int ly = 0; ly < c; ly++)
                for (int lx = 0; lx < c; lx++)
                    if (deposits[(oy + ly) * GridSide + ox + lx] == kind && DepositAt(ox + lx, oy + ly) == kind) list.Add((ox + lx, oy + ly));
            return list;
        }

        // 시드 0(테스트·데모)은 고정 배치, 그 밖에는 칸마다 평지 빈 자리에서 시드로 고른다. 지형처럼 시드에서 다시 만들어 저장하지 않는다
        static readonly (int lx, int ly)[] FixedVeins = { (2, 12), (12, 12), (12, 4) };
        static readonly (int lx, int ly) FixedCrystal = (14, 8);

        public Landscape LandscapeOf(int region) =>
            TerrainGen.LandscapeAt(State.mapSeed, region, Config.regionsPerSide, State.startRegion);

        public float VeinBonus(int region) => LandscapeOf(region) == Landscape.OreBelt ? Config.oreBeltBonus : Config.veinBonus;
        public float BaseNoise(int region) => Config.tierNoise[State.regions[region].tier] *
            (LandscapeOf(region) == Landscape.Ridge ? Config.ridgeNoiseScale : 1f);
        public float Salvage(int region) => LandscapeOf(region) == Landscape.Wreck
            ? (float)Math.Floor(Config.claimCost[State.regions[region].tier] * Config.salvageFraction) : 0f;

        void PlaceDeposits()
        {
            int c = Config.cellsPerRegion;
            for (int r = 0; r < State.regions.Count; r++)
            {
                int ox = r % Config.regionsPerSide * c, oy = r / Config.regionsPerSide * c;
                bool crystal = State.regions[r].tier >= Config.crystalMinTier;
                if (Config.mapSeed == 0)
                {
                    for (int k = 0; k < Math.Min(Config.veinsPerRegion, FixedVeins.Length); k++)
                        deposits[(oy + FixedVeins[k].ly) * GridSide + ox + FixedVeins[k].lx] = Deposit.Vein;
                    if (crystal) deposits[(oy + FixedCrystal.ly) * GridSide + ox + FixedCrystal.lx] = Deposit.Crystal;
                    continue;
                }
                var free = new List<int>();
                // 각 2×2 평지 블록의 남서쪽을 매장물 기준점으로 둔다.
                for (int ly = 0; ly < c; ly += MinerSize)
                    for (int lx = 0; lx < c; lx += MinerSize)
                    {
                        int gx = ox + lx, gy = oy + ly;
                        if (LandscapeOf(r) == Landscape.Wreck && Math.Abs(2 * lx + 1 - c) <= 3
                            && Math.Abs(2 * ly + 1 - c) <= 3) continue;
                        if (LevelAt(gx, gy) == 0 && !IsReservedCell(gx, gy)) free.Add(gy * GridSide + gx);
                    }
                uint h = Config.mapSeed * 2654435761u ^ (uint)(r + 1) * 40503u;
                if (h == 0) h = 1;
                var kind = LandscapeOf(r);
                int veins = Config.veinsPerRegion;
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
                            int Distance(int cell) => Math.Abs(cell % GridSide - anchor % GridSide)
                                + Math.Abs(cell / GridSide - anchor / GridSide);
                            for (int j = 0; j < free.Count; j++)
                                if (Distance(free[j]) < Distance(free[pick])) pick = j;
                        }
                    }
                    deposits[free[pick]] = k == veins ? Deposit.Crystal : Deposit.Vein;
                    free.RemoveAt(pick);
                }
            }
        }

        public const int HqSize = 4, MinerSize = 2;

        public static (int w, int h) SizeOf(BuildingType type) => type switch
        {
            BuildingType.Gun or BuildingType.Relay => (1, 1),
            BuildingType.RepairBay => (3, 2),
            BuildingType.LandingPad => (3, 3),
            BuildingType.Hq => (HqSize, HqSize),
            _ => (2, 2)
        };

        public static string NameOf(BuildingType type) => type switch
        {
            BuildingType.Gun => "기관포",
            BuildingType.Solar => "태양광 패널",
            BuildingType.Battery => "전력 저장소",
            BuildingType.Relay => "전력 중계기",
            BuildingType.Cooler => "진동 흡수기",
            BuildingType.Radar => "레이더 탑",
            BuildingType.RepairBay => "메카 공장",
            BuildingType.Depot => "채굴 가속기",
            BuildingType.Hq => "추가 본부",
            _ => "격납고"
        };

        // 남서쪽 칸이 기준점이다. 시설 하나는 한 구역 안에 있어야 한다.
        bool AreaFree(int gx, int gy, int w, int h, bool miner)
        {
            if (!InGrid(gx, gy) || !InGrid(gx + w - 1, gy + h - 1)) return false;
            int region = RegionOfCell(gx, gy);
            if (!State.regions[region].claimed || region != RegionOfCell(gx + w - 1, gy + h - 1)) return false;
            for (int y = gy; y < gy + h; y++)
                for (int x = gx; x < gx + w; x++)
                {
                    if (IsReservedCell(x, y) || RockAt(x, y) > 0f || LevelAt(x, y) != 0 || BuildingAt(x, y) != null || MinerAt(x, y) != null)
                        return false;
                    if (DepositAt(x, y) != Deposit.None && (!miner || MinerOrigin(x, y) != (gx, gy))) return false;
                }
            return true;
        }

        // 매장물이 없는 평지 칸에 구역마다 같은 수를 시드로 뿌린다. 지형처럼 시드에서 다시 만든다
        int[] rockOrder = new int[0];

        void PlaceRocks()
        {
            State.rocks = new float[GridSide * GridSide];
            int c = Config.cellsPerRegion;
            var placed = new List<int>();
            for (int r = 0; r < State.regions.Count; r++)
            {
                int ox = r % Config.regionsPerSide * c, oy = r / Config.regionsPerSide * c;
                var free = new List<int>();
                for (int ly = 0; ly < c; ly++)
                    for (int lx = 0; lx < c; lx++)
                    {
                        int gx = ox + lx, gy = oy + ly;
                        if (LevelAt(gx, gy) == 0 && !IsReservedCell(gx, gy) && DepositAt(gx, gy) == Deposit.None)
                            free.Add(gy * GridSide + gx);
                    }
                uint h = (Config.mapSeed + 1u) * 2246822519u ^ (uint)(r + 1) * 3266489917u;
                if (h == 0) h = 1;
                for (int k = 0; k < Config.rocksPerRegion && free.Count > 0; k++)
                {
                    h ^= h << 13; h ^= h >> 17; h ^= h << 5;
                    int pick = (int)(h % (uint)free.Count);
                    State.rocks[free[pick]] = Config.rockOre;
                    placed.Add(free[pick]);
                    free.RemoveAt(pick);
                }
            }
            var hq = HqPos;
            float DistOf(int i)
            {
                var p = CellCenter(i % GridSide, i / GridSide);
                return Dist(p.x, p.z, hq.x, hq.z);
            }
            placed.Sort((a, b) => DistOf(a) != DistOf(b) ? DistOf(a).CompareTo(DistOf(b)) : a.CompareTo(b));
            rockOrder = placed.ToArray();
        }

        public float RockAt(int gx, int gy) => InGrid(gx, gy) ? State.rocks[gy * GridSide + gx] : 0f;

        /// <summary>지금 캐는 돌의 칸 번호(gy * GridSide + gx). 개척한 칸에 남은 돌이 없으면 -1.</summary>
        public int HarvestCell
        {
            get
            {
                foreach (int i in rockOrder)
                    if (State.rocks[i] > 0f && State.regions[RegionOfCell(i % GridSide, i / GridSide)].claimed) return i;
                return -1;
            }
        }

        public bool CanBuildAt(int gx, int gy, BuildingType type = BuildingType.Gun)
        {
            var size = SizeOf(type);
            return AreaFree(gx, gy, size.w, size.h, false);
        }

        public bool CanPlaceMinerAt(int gx, int gy)
        {
            var origin = MinerOrigin(gx, gy);
            return AreaFree(origin.x, origin.y, MinerSize, MinerSize, true) && GroundAt(gx, gy) >= 1f;
        }

        public bool IsClaimable(int region)
        {
            var r = State.regions[region];
            if (r.claimed) return false;
            int n = Config.regionsPerSide;
            return Claimed(r.x + 1, r.y, n) || Claimed(r.x - 1, r.y, n) || Claimed(r.x, r.y + 1, n) || Claimed(r.x, r.y - 1, n);
        }

        bool Claimed(int x, int y, int n) => x >= 0 && y >= 0 && x < n && y < n && State.regions[y * n + x].claimed;

        public static float Dist(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        // ───── 조회 ─────

        public float CycleLength => Config.dayLength + Config.nightLength;
        public bool IsNight => State.time % CycleLength >= Config.dayLength - 1e-4f;

        /// <summary>다음 낮밤 전환까지 남은 초.</summary>
        public float SecondsToSwitch
        {
            get
            {
                float t = State.time % CycleLength;
                return IsNight ? CycleLength - t : Config.dayLength - t;
            }
        }

        public int SolarOf(Building b) => b.type == BuildingType.Solar && b.Active
            ? (IsNight ? Config.Of(BuildingType.Solar).solarNight : Config.Of(BuildingType.Solar).solarDay) * b.level : 0;

        /// <summary>본부 여유 전력과 태양광. 저장소 방전은 뺀다.</summary>
        public int GeneratedPower
        {
            get
            {
                int s = (CountOf(BuildingType.Hq, true) + (State.hqLost ? 0 : 1)) * Config.hq.power;
                foreach (var b in State.buildings) s += SolarOf(b);
                return s;
            }
        }

        public float BatteryCapacity => Config.Of(BuildingType.Battery).batteryCapacity * CountOf(BuildingType.Battery, true);

        /// <summary>저장소에 전력이 남아 있으면 부족분을 이만큼까지 메운다.</summary>
        public int BatteryOutput => State.stored > 1e-3f ? Config.Of(BuildingType.Battery).batteryOutput * CountOf(BuildingType.Battery, true) : 0;

        public int PowerSupply => GeneratedPower + BatteryOutput;

        // 저장소가 바닥났다가 조금 차자마자 다시 켜면 켜졌다 꺼졌다를 되풀이하므로 4분의 1은 찰 때까지 기다린다
        int RestartSupply => GeneratedPower + (State.stored >= 0.25f * BatteryCapacity ? BatteryOutput : 0);

        int CrewPowerOf(int running) => Math.Max(0, running - Config.freeCrew) * Config.crewPower;

        // 건설하는 로봇은 본부가 충전한다. 전력이 꽉 차도 태양광을 지을 수 있어야 한다
        public int PowerUsed => DevicePower + CrewPowerOf(CrewUsed + IdleCrew);

        /// <summary>돌 캐는 로봇을 모두 멈췄을 때의 사용량. 그 로봇들은 남는 전력만 쓰므로 무엇을 켤 수 있는지는 이 값으로 정한다.</summary>
        public int PowerCommitted(int moreCrew = 0) => DevicePower + CrewPowerOf(Math.Min(State.crew, CrewUsed + moreCrew));

        int DevicePower
        {
            get
            {
                int u = 0;
                foreach (var m in State.miners) if (m.Active) u += PowerOf(m);
                foreach (var b in State.buildings) if (b.Active) u += PowerOf(b);
                foreach (var m in State.mechs) if (m.Active) u += PowerOf(m);
                return u;
            }
        }

        public int PowerOf(Miner m) =>
            Config.Of(m).power + (m.level - 1) * Config.Of(m).upgradePower;

        public int PowerOf(Building b) => PowerOf(b.type) + (b.level - 1) * Config.Of(b.type).upgradePower;

        public int PowerOf(BuildingType t) => Config.Of(t).power;

        public float CostOf(BuildingType t) => Config.Of(t).ore;

        // 전력을 쓰지 않는 시설은 완공되면 항상 켜져 있고 끌 수 없다
        public bool IsPassive(BuildingType t) => PowerOf(t) == 0;

        public int CountOf(BuildingType t, bool activeOnly)
        {
            int n = 0;
            foreach (var b in State.buildings) if (b.type == t && (activeOnly ? b.Active : true)) n++;
            return n;
        }

        public int CrewCap => Config.baseCrewCap + Config.Of(BuildingType.LandingPad).crewCap * CountOf(BuildingType.LandingPad, true);

        /// <summary>메카에 탔거나 메카 생산에 들어간 작업 로봇 수.</summary>
        public int CrewInMechs
        {
            get
            {
                int n = 0;
                foreach (var m in State.mechs) n += Config.mechs[(int)m.type].crew;
                foreach (var b in State.buildings) foreach (var t in b.queue) n += Config.mechs[(int)t].crew;
                return n;
            }
        }

        public int CrewTotal => State.crew + CrewInMechs;

        // 로봇이 하나도 없으면 광물을 캐지도 격납고를 짓지도 못하므로, 한 기는 상한과 상관없이 공짜로 만든다
        bool NoWorkers => State.crew == 0 && State.crewQueue.Count == 0;

        public float WorkerCost => NoWorkers ? 0f : Config.crewCost;

        /// <summary>로봇 생산과 연구를 할 수 있는 본부가 하나라도 있는지.</summary>
        public bool HasHq => !State.hqLost || CountOf(BuildingType.Hq, true) > 0;

        public string QueueWorker()
        {
            if (Over) return "게임이 끝났습니다";
            if (!HasHq) return "본부가 부서졌습니다";
            if (State.crewQueue.Count >= Config.crewQueueMax) return $"대기열은 {Config.crewQueueMax}기까지입니다";
            if (!NoWorkers && CrewTotal + State.crewQueue.Count >= CrewCap) return $"로봇 상한 {CrewCap}기 — 격납고를 지으면 {Config.Of(BuildingType.LandingPad).crewCap}기 늘어납니다";
            float cost = WorkerCost;
            if (State.ore < cost) return $"광물 {Math.Ceiling(cost - State.ore)} 부족";
            State.ore -= cost;
            State.crewQueue.Add(cost);
            return null;
        }

        public void CancelWorker(int index)
        {
            if (index < 0 || index >= State.crewQueue.Count) return;
            State.ore += State.crewQueue[index];
            State.crewQueue.RemoveAt(index);
            if (index == 0) State.crewProgress = 0f;
        }

        void RefundCrewQueue()
        {
            while (State.crewQueue.Count > 0) CancelWorker(State.crewQueue.Count - 1);
        }

        public int CrewUsed
        {
            get
            {
                int n = 0;
                foreach (var m in State.miners) if (m.Active) n++;
                return n;
            }
        }

        /// <summary>건설 현장에 가 있거나 가는 중인 작업 로봇 수.</summary>
        public int Builders
        {
            get
            {
                int n = 0;
                foreach (var m in State.miners) if (!m.Built && m.builder) n++;
                foreach (var b in State.buildings) if (!b.Built && b.builder) n++;
                return n;
            }
        }

        /// <summary>채굴기에도 건설에도 묶이지 않아 돌을 캐는 작업 로봇 수.</summary>
        public int IdleCrew => Math.Max(0, State.crew - State.crewOff - CrewUsed - Builders);

        public float RockIncome => HarvestCell >= 0 ? IdleCrew * Config.rockRate * BonusOf(Research.Mining) : 0f;

        public float AlarmDuration =>
            Config.alarmDuration + (HasRadar ? Config.Of(BuildingType.Radar).alarmBonus : 0f);

        public bool HasRadar => CountOf(BuildingType.Radar, true) > 0;

        public float OreRateOf(Miner m)
        {
            if (m.crystal) return 0f;
            float r = Config.tierRate[TierOf(m)];
            if (m.onVein) r *= VeinBonus(m.region);
            if (m.level > 1) r *= Config.miner.upgradeOutputMul;
            return r * BonusOf(Research.Mining) * DigSpeedOf(m);
        }

        /// <summary>채굴기가 범위 안에 완전히 들어간 가장 가까운 켜진 채굴 가속기. 없으면 null.</summary>
        public Building DepotFor(Miner m)
        {
            Building best = null;
            float bestD = float.MaxValue;
            foreach (var b in State.buildings)
            {
                if (b.type != BuildingType.Depot || !b.Active) continue;
                var p = BuildingCenter(b);
                float d = DistToArea(p.x, p.z, m.gx, m.gy, MinerSize, MinerSize);
                if (d >= bestD || !Covers(p.x, p.z, Config.Of(BuildingType.Depot).range, m.gx, m.gy, MinerSize, MinerSize)) continue;
                bestD = d;
                best = b;
            }
            return best;
        }

        public float DigSpeedOf(Miner m) => DepotFor(m) != null ? Config.Of(BuildingType.Depot).digSpeed : 1f;

        public float OreIncome
        {
            get
            {
                float r = RockIncome;
                foreach (var m in State.miners) if (m.Active) r += OreRateOf(m);
                return r;
            }
        }

        public float NoiseOf(Miner m)
        {
            float n = BaseNoise(m.region);
            if (m.level > 1) n *= Config.miner.upgradeNoiseMul;
            return n;
        }

        public int TierOf(Miner m) => State.regions[m.region].tier;

        /// <summary>진동 흡수기를 모두 합쳐 남는 진동 비율.</summary>
        public float NoiseLeft => (float)Math.Pow(1f - Config.Of(BuildingType.Cooler).noiseCut, CountOf(BuildingType.Cooler, true));

        public float NoiseRate
        {
            get
            {
                if (State.phase != Phase.Mining) return 0f;
                float n = 0f;
                foreach (var m in State.miners) if (m.Active) n += NoiseOf(m);
                n *= NoiseLeft;
                return DisasterActive ? n * Config.disasterNoiseMul : n;
            }
        }

        bool DisasterEligible => State.phase == Phase.Mining && State.defenses >= Config.disasterFromDefense;

        public bool DisasterActive =>
            DisasterEligible && State.sinceMaintenance >= Config.disasterDelay &&
            State.sinceMaintenance < Config.disasterDelay + Config.disasterDuration;

        public bool DisasterWarning =>
            DisasterEligible && State.sinceMaintenance >= Config.disasterDelay - Config.disasterWarn &&
            State.sinceMaintenance < Config.disasterDelay;

        public float SecondsToAlarm
        {
            get
            {
                if (State.phase != Phase.Mining) return float.PositiveInfinity;
                float t = float.PositiveInfinity;
                float rate = NoiseRate;
                if (rate > 0f) t = (Config.alarmThreshold - State.vibration) / rate;
                if (State.envClockStarted) t = Math.Min(t, Config.envAlarmTime - State.sinceMaintenance);
                return Math.Max(0f, t);
            }
        }

        public float PhaseRemaining
        {
            get
            {
                switch (State.phase)
                {
                    case Phase.Alarm: return AlarmDuration - State.phaseTimer;
                    case Phase.Maintenance: return Config.maintenanceDuration - State.phaseTimer;
                    default: return 0f;
                }
            }
        }

        public Miner MinerAt(int gx, int gy)
        {
            foreach (var m in State.miners)
                if (gx >= m.gx && gx < m.gx + MinerSize && gy >= m.gy && gy < m.gy + MinerSize) return m;
            return null;
        }

        public Building BuildingAt(int gx, int gy)
        {
            foreach (var b in State.buildings)
            {
                var size = SizeOf(b.type);
                if (gx >= b.gx && gx < b.gx + size.w && gy >= b.gy && gy < b.gy + size.h) return b;
            }
            return null;
        }

        // ───── 명령 ─────

        public string PlaceMiner(int gx, int gy)
        {
            if (Over) return "게임이 끝났습니다";
            (gx, gy) = MinerOrigin(gx, gy);
            if (GroundAt(gx, gy) < 1f) return "이미 다 캔 자리입니다";
            if (!CanPlaceMinerAt(gx, gy)) return "같은 구역 안에 2×2 평지가 필요합니다";
            int region = RegionOfCell(gx, gy);
            var deposit = DepositAt(gx, gy);
            bool crystal = deposit == Deposit.Crystal;
            float cost = (crystal ? Config.crystalMiner : Config.miner).ore;
            if (State.ore < cost) return $"광물 {Math.Ceiling(cost - State.ore)} 부족";
            State.ore -= cost;
            State.miners.Add(new Miner
            {
                id = State.nextId++,
                region = region,
                gx = gx,
                gy = gy,
                crystal = crystal,
                onVein = deposit == Deposit.Vein,
                build = (crystal ? Config.crystalMiner : Config.miner).buildTime,
                spent = cost,
                order = State.nextOrder++,
            });
            BuildRoutes();
            State.envClockStarted = true;
            return null;
        }

        public string Build(int gx, int gy, BuildingType type)
        {
            if (Over) return "게임이 끝났습니다";
            if (!CanBuildAt(gx, gy, type)) return "같은 구역 안에 건물 크기만큼 빈 평지가 필요합니다";
            float cost = CostOf(type);
            if (State.ore < cost) return $"광물 {Math.Ceiling(cost - State.ore)} 부족";
            State.ore -= cost;
            State.buildings.Add(new Building
            {
                id = State.nextId++,
                gx = gx,
                gy = gy,
                type = type,
                build = Config.Of(type).buildTime,
                spent = cost,
                order = State.nextOrder++,
            });
            BuildRoutes();
            State.envClockStarted = true;
            return null;
        }

        public string UpgradeMiner(Miner m)
        {
            if (Over) return "게임이 끝났습니다";
            if (m.crystal) return "결정 채굴기는 강화할 수 없습니다";
            if (m.level > 1) return "이미 강화했습니다";
            if (!m.Built) return "건설 중입니다";
            if (State.ore < Config.miner.upgradeOre) return $"광물 {Math.Ceiling(Config.miner.upgradeOre - State.ore)} 부족";
            State.ore -= Config.miner.upgradeOre;
            m.spent += Config.miner.upgradeOre;
            m.level = 2;
            m.enabled = false;
            m.starved = false;
            m.build = Config.Of(m).buildTime;
            m.order = State.nextOrder++;
            return null;
        }

        public string UpgradeBuilding(Building b)
        {
            if (Over) return "게임이 끝났습니다";
            if (b.type != BuildingType.Gun && b.type != BuildingType.Solar) return "강화할 수 없는 시설입니다";
            if (b.level > 1) return "이미 강화했습니다";
            if (!b.Built) return "건설 중입니다";
            float cost = Config.Of(b.type).upgradeOre;
            int crystals = Config.Of(b.type).upgradeCrystal;
            if (State.ore < cost) return $"광물 {Math.Ceiling(cost - State.ore)} 부족";
            if (State.crystals < crystals) return $"결정 {crystals - State.crystals}개 부족";
            State.ore -= cost;
            State.crystals -= crystals;
            b.spent += cost;
            b.level = 2;
            b.enabled = false;
            b.starved = false;
            b.build = Config.Of(b.type).buildTime;
            b.order = State.nextOrder++;
            return null;
        }

        public string SetMinerEnabled(Miner m, bool on)
        {
            if (!m.Built) return "건설 중입니다";
            if (on && !m.enabled)
            {
                int lack = PowerCommitted(1) + PowerOf(m) - PowerSupply;
                if (lack > 0) return $"전력 {lack} 부족";
                if (CrewUsed >= State.crew) return "작업 로봇 부족 — 본부에서 생산하세요";
            }
            m.enabled = on;
            m.starved = false;
            return null;
        }

        public string SetBuildingEnabled(Building b, bool on)
        {
            if (IsPassive(b.type)) return "끌 수 없는 시설입니다";
            if (!b.Built) return "건설 중입니다";
            if (on && !b.enabled)
            {
                int lack = PowerCommitted() + PowerOf(b) - PowerSupply;
                if (lack > 0) return $"전력 {lack} 부족";
            }
            b.enabled = on;
            b.starved = false;
            return null;
        }

        public void DemolishMiner(Miner m)
        {
            State.ore += (float)Math.Floor(m.spent / 2f);
            RemoveMiner(m);
        }

        void RemoveMiner(Miner m)
        {
            State.miners.Remove(m);
            BuildRoutes();
        }

        public int CrystalRefundOf(Building b) => b.level > 1 ? Config.Of(b.type).upgradeCrystal / 2 : 0;

        public void DemolishBuilding(Building b)
        {
            State.ore += (float)Math.Floor(b.spent / 2f);
            State.crystals += CrystalRefundOf(b);
            RemoveBuilding(b);
        }

        void RemoveBuilding(Building b)
        {
            while (b.queue.Count > 0) CancelMech(b, b.queue.Count - 1);
            State.buildings.Remove(b);
            if (!HasHq) RefundCrewQueue();
            BuildRoutes();
            EnforcePower();
        }

        public string ClaimRegion(int region)
        {
            if (Over) return "게임이 끝났습니다";
            if (region < 0 || region >= State.regions.Count) return "잘못된 칸입니다";
            var r = State.regions[region];
            if (r.claimed) return "이미 개척했습니다";
            if (!IsClaimable(region)) return "개척한 칸과 붙은 칸만 개척할 수 있습니다";
            int need = Config.claimDefenses[r.tier];
            if (State.defenses < need) return $"침공 방어 {need}회 필요 (현재 {State.defenses}회)";
            float cost = Config.claimCost[r.tier];
            if (State.ore < cost) return $"광물 {Math.Ceiling(cost - State.ore)} 부족";
            State.ore -= cost;
            r.claimed = true;
            float salvage = Salvage(region);
            if (salvage > 0)
            {
                State.ore += salvage;
                Notices.Add($"추락선 잔해 회수! 광물 +{salvage}");
            }
            return null;
        }

        public string Repair()
        {
            if (Over) return "게임이 끝났습니다";
            if (State.hqLost) return "본부가 부서졌습니다";
            if (State.repairCooldown > 0f) return $"재사용까지 {Math.Ceiling(State.repairCooldown)}초";
            if (State.hp >= HqMaxHp) return "체력이 가득합니다";
            if (State.ore < Config.repairCost) return $"광물 {Math.Ceiling(Config.repairCost - State.ore)} 부족";
            State.ore -= Config.repairCost;
            State.hp = Math.Min(HqMaxHp, State.hp + Config.repairHp);
            State.repairCooldown = Config.repairCooldown;
            return null;
        }

        public string EmergencyFire(float x, float z)
        {
            if (Over) return "게임이 끝났습니다";
            if (State.emergencyCooldown > 0f) return $"재사용까지 {Math.Ceiling(State.emergencyCooldown)}초";
            foreach (var e in State.enemies)
                if (Dist(e.x, e.z, x, z) <= Config.emergencyRadius) e.hp -= EmergencyDamage;
            RemoveDead();
            State.emergencyCooldown = Config.emergencyCooldown;
            return null;
        }

        // 정지한 포탑을 설치 순서대로 켜고, 모자란 전력은 등급 낮은 칸의 채굴기부터 꺼서 마련한다.
        public void DefensePriority()
        {
            foreach (var b in State.buildings)
            {
                if (b.type != BuildingType.Gun || !b.Built || !b.linked || b.enabled) continue;
                while (PowerCommitted() + PowerOf(b) > PowerSupply)
                {
                    var m = LowestTierActiveMiner();
                    if (m == null) break;
                    m.enabled = false;
                }
                if (PowerCommitted() + PowerOf(b) <= PowerSupply) b.enabled = true;
            }
        }

        // ───── 시뮬레이션: 전력 → 생산 → 경보·스폰 → 공격 → 이동·피해 → 승패 ─────

        public void Tick(float dt)
        {
            if (Over) return;
            var s = State;
            bool wasNight = IsNight;
            float warnAt = Config.dayLength - Config.nightWarn;
            bool beforeWarn = s.time % CycleLength < warnAt;
            s.time += dt;
            // 짓지 않고 기다리면 침공 없이 돌을 다 캘 수 있어서 시계를 늦어도 이때 돌린다
            if (s.time >= Config.clockGrace) s.envClockStarted = true;
            if (s.envClockStarted) s.survived += dt;
            if (IsNight != wasNight) Notices.Add(IsNight ? "밤이 되었습니다 — 태양광 출력 감소" : "해가 떴습니다 — 태양광 출력 회복");
            else if (!IsNight && beforeWarn && s.time % CycleLength >= warnAt) Notices.Add($"{Config.nightWarn:0}초 뒤 밤이 됩니다");
            s.repairCooldown = Math.Max(0f, s.repairCooldown - dt);
            s.emergencyCooldown = Math.Max(0f, s.emergencyCooldown - dt);

            StepConstruction(dt);
            LinkPower();
            EnforcePower();
            StepProduction(dt);
            StepPhase(dt);
            StepAttack(dt);
            StepMechChase();
            StepMechMovement(dt);
            StepMechSeparation(dt);
            StepMovement(dt);
            StepMechLosses();
            StepStructures(dt);
            StepOutcome();
            StepGoals();
        }

        // 놀고 있는 로봇은 캐던 돌(없으면 본부 가장자리)에서 출발한다
        // shortcut: 맨해튼 거리에 30%를 더해 길이 꺾이는 것을 어림한다. 화면 로봇이 늦게 닿으면 실제 경로 길이로 바꾼다
        public float WalkTime(int gx, int gy)
        {
            var c = CellCenter(gx, gy);
            // 움직이는 로봇이 없으면 본부 앞에서 쉬던 로봇이 나간다
            int rock = IdleCrew > 0 ? HarvestCell : -1;
            var from = rock >= 0 ? CellCenter(rock % GridSide, rock / GridSide) : HqPos;
            float d = Math.Abs(c.x - from.x) + Math.Abs(c.z - from.z) - (rock >= 0 ? 0f : HqSize * Config.cellSize * 0.5f);
            return Math.Max(0f, d) * 1.3f / Config.workerSpeed;
        }

        // 놀고 있는 로봇이 있는 동안 먼저 주문한 현장부터 한 기씩 보낸다
        void AssignBuilders()
        {
            while (IdleCrew + State.crewOff > 0)
            {
                Miner miner = null;
                Building building = null;
                int first = int.MaxValue;
                foreach (var m in State.miners)
                    if (!m.Built && !m.builder && m.order < first) { miner = m; first = m.order; }
                foreach (var b in State.buildings)
                    if (!b.Built && !b.builder && b.order < first) { building = b; first = b.order; }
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
                SettleWorkers();
            }
        }

        // 로봇이 도착한 뒤에야 건설이 진행된다
        static bool StepSite(ref bool builder, ref float walk, ref float build, float dt)
        {
            if (!builder) return false;
            if (walk > 0f)
            {
                walk -= dt;
                return false;
            }
            build -= dt;
            if (build > 1e-3f) return false;
            builder = false;
            return true;
        }

        void StepConstruction(float dt)
        {
            AssignBuilders();
            foreach (var m in State.miners)
            {
                if (m.Built || !StepSite(ref m.builder, ref m.walk, ref m.build, dt)) continue;
                m.enabled = PowerCommitted(1) + PowerOf(m) <= PowerSupply && CrewUsed < State.crew;
                m.starved = !m.enabled;
            }
            foreach (var b in State.buildings)
            {
                if (b.Built || !StepSite(ref b.builder, ref b.walk, ref b.build, dt)) continue;
                b.enabled = IsPassive(b.type) || PowerCommitted() + PowerOf(b) <= PowerSupply;
                b.starved = !b.enabled;
            }
        }

        // 모자라면 끄고, 여유가 생기면 부족해서 꺼졌던 것을 시설·채굴기 순서로 다시 켠다
        void EnforcePower()
        {
            while (CrewUsed > State.crew)
            {
                Miner last = null;
                foreach (var m in State.miners) if (m.Active) last = m;
                last.enabled = false;
                last.starved = true;
            }
            while (PowerCommitted() > PowerSupply)
            {
                var m = LowestTierActiveMiner();
                if (m != null) { m.enabled = false; m.starved = true; continue; }
                Mech lastMech = null;
                foreach (var x in State.mechs) if (x.Active) lastMech = x;
                if (lastMech != null) { lastMech.enabled = false; lastMech.starved = true; continue; }
                Building last = null;
                foreach (var b in State.buildings) if (b.Active && PowerOf(b) > 0) last = b;
                if (last == null) break;
                last.enabled = false;
                last.starved = true;
            }
            int supply = RestartSupply;
            foreach (var b in State.buildings)
                if (b.starved && b.Built && !b.enabled && PowerCommitted() + PowerOf(b) <= supply)
                {
                    b.enabled = true;
                    b.starved = false;
                }
            foreach (var x in State.mechs)
                if (x.starved && !x.enabled && x.hp > 0f && PowerCommitted() + PowerOf(x) <= supply)
                {
                    x.enabled = true;
                    x.starved = false;
                }
            foreach (var m in State.miners)
                if (m.starved && m.Built && !m.enabled && PowerCommitted(1) + PowerOf(m) <= supply && CrewUsed < State.crew)
                {
                    m.enabled = true;
                    m.starved = false;
                }
            SettleWorkers();
        }

        // 놀고 있는 로봇은 다른 곳에 쓰고 남은 전력만큼만 움직인다.
        // 움직이던 로봇은 저장소가 바닥날 때까지, 멈춘 로봇은 저장소가 4분의 1 찬 뒤에 움직인다
        void SettleWorkers()
        {
            int busy = CrewUsed, idle = Math.Max(0, State.crew - busy - Builders), power = DevicePower;
            int Running(int supply)
            {
                int n = Math.Min(idle, Math.Max(0, Config.freeCrew - busy));
                while (n < idle && power + CrewPowerOf(busy + n + 1) <= supply) n++;
                return n;
            }
            State.crewOff = idle - Math.Max(Math.Min(idle - State.crewOff, Running(PowerSupply)), Running(RestartSupply));
        }

        Miner LowestTierActiveMiner()
        {
            Miner best = null;
            foreach (var m in State.miners)
                if (m.Active && (best == null || TierOf(m) < TierOf(best))) best = m;
            return best;
        }

        // xorshift32: 상태가 숫자 하나라 저장·복원해도 같은 순서가 나온다
        float NextRandom()
        {
            uint x = State.rng;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            State.rng = x;
            return (x & 0xFFFFFF) / (float)0x1000000;
        }

        float RandomOffset() => (NextRandom() * 2f - 1f) * Config.spawnSpread;

        public float SpawnDistance => HalfWorld + Config.spawnMargin;

        public (float x, float z) SpawnPoint(int dir, float offset) =>
            (Dirs.X[dir] * SpawnDistance - Dirs.Z[dir] * offset,
             Dirs.Z[dir] * SpawnDistance + Dirs.X[dir] * offset);

        int EntryBlock(float x, float z)
        {
            int n = BlocksPerSide;
            int Axis(float coord) => Math.Max(0, Math.Min(n - 1, (int)((coord + HalfWorld) / (Config.cellSize * 2))));
            return Axis(z) * n + Axis(x);
        }

        void StepProduction(float dt)
        {
            var s = State;
            float gain = BonusOf(Research.Mining), dig = RockIncome * dt / gain;
            while (dig > 1e-6f)
            {
                int i = HarvestCell;
                if (i < 0) break;
                float take = Math.Min(dig, s.rocks[i]);
                s.rocks[i] = s.rocks[i] - take < 1e-4f ? 0f : s.rocks[i] - take;
                s.ore += take * gain;
                s.totalOreMined += take * gain;
                dig -= take;
            }
            StepMechProduction(dt);
            // 남는 발전량은 저장소에 모으고 모자라는 만큼 꺼내 쓴다
            s.stored = Math.Max(0f, Math.Min(BatteryCapacity, s.stored + (GeneratedPower - PowerUsed) * dt));
            if (s.crewQueue.Count > 0)
            {
                s.crewProgress += dt;
                if (s.crewProgress >= Config.crewTime - 1e-3f)
                {
                    s.crewProgress = 0f;
                    s.crewQueue.RemoveAt(0);
                    s.crew++;
                    int off = s.crewOff;
                    SettleWorkers();
                    Notices.Add(s.crewOff > off ? "작업 로봇 완성 — 전력 부족으로 대기" : "작업 로봇 완성");
                }
            }
            // 다 캔 채굴기는 목록에서 빠지므로 뒤에서부터 돈다
            for (int i = s.miners.Count - 1; i >= 0; i--)
            {
                var m = s.miners[i];
                if (!m.Active) continue;
                float interval = Config.Of(m).crystalInterval;
                if (m.crystal || m.level > 1) m.crystalProgress += dt * DigSpeedOf(m);
                if (m.crystalProgress >= interval - 1e-3f)
                {
                    m.crystalProgress -= interval;
                    s.crystals++;
                    if (m.crystal) DigGround(m, 1f);
                }
                if (!m.crystal)
                {
                    float o = Math.Min(OreRateOf(m) * dt, ReserveOf(m));
                    s.ore += o;
                    s.totalOreMined += o;
                    DigGround(m, o / YieldOf(m));
                }
                if (ReserveOf(m) < (m.crystal ? 0.99f : 0.01f)) Exhaust(m);
            }
        }

        void StepPhase(float dt)
        {
            var s = State;
            switch (s.phase)
            {
                case Phase.Mining:
                    s.vibration += NoiseRate * dt;
                    if (s.envClockStarted) s.sinceMaintenance += dt;
                    if (s.vibration >= Config.alarmThreshold ||
                        (s.envClockStarted && s.sinceMaintenance >= Config.envAlarmTime))
                        StartAlarm();
                    break;

                case Phase.Alarm:
                    s.phaseTimer += dt;
                    foreach (var m in s.miners) if (m.Active) m.alarmActive += dt;
                    if (s.phaseTimer >= AlarmDuration - 1e-3f) StartCombat();
                    break;

                case Phase.Combat:
                    s.phaseTimer += dt;
                    float now = s.phaseTimer + 1e-3f;
                    for (int i = 0; i < s.spawnQueue.Count && s.enemies.Count < Config.maxMonsters; i++)
                    {
                        var p = s.spawnQueue[i];
                        if (p.at > now) continue;
                        s.spawnQueue.RemoveAt(i--);
                        var at = SpawnPoint(p.dir, p.offset);
                        s.enemies.Add(new Enemy
                        {
                            id = s.nextId++,
                            type = p.type,
                            dir = p.dir,
                            x = at.x,
                            z = at.z,
                            targetBlock = FirstBlock(p.type, at.x, at.z),
                            hp = p.hp,
                            maxHp = p.hp,
                            speed = Config.monsterSpeed[(int)p.type],
                            damage = Config.scoutDamage,
                        });
                    }
                    if (s.phaseTimer >= Config.combatLimit && s.spawnQueue.Count == 0 && s.enemies.Count > 0) StartAlarm();
                    break;

                case Phase.Maintenance:
                    s.phaseTimer += dt;
                    if (s.phaseTimer >= Config.maintenanceDuration - 1e-3f)
                    {
                        s.phase = Phase.Mining;
                        s.phaseTimer = 0f;
                        s.sinceMaintenance = 0f;
                    }
                    break;
            }
        }

        // 방향 수가 시간에 따라 늘어도 레이더가 이미 알려 준 방향은 바뀌지 않게 네 방향을 미리 섞어 둔다
        int[] ShuffledDirs()
        {
            var dirs = new[] { 0, 1, 2, 3 };
            for (int i = dirs.Length - 1; i > 0; i--)
            {
                int j = (int)(NextRandom() * (i + 1)) % (i + 1);
                (dirs[i], dirs[j]) = (dirs[j], dirs[i]);
            }
            return dirs;
        }

        /// <summary>지금 경보가 울리면 침공이 올 방향. 첫 침공은 하나, 이후는 둘에서 시작해 시간이 지나면 넷까지 는다.</summary>
        public int[] NextDirs
        {
            get
            {
                int n = 1;
                if (State.waveNumber > 0)
                {
                    n = 2;
                    foreach (float t in Config.waveDirTimes) if (State.survived >= t) n++;
                }
                var dirs = new int[Math.Min(n, State.nextDirs.Length)];
                Array.Copy(State.nextDirs, dirs, dirs.Length);
                return dirs;
            }
        }

        void StartAlarm()
        {
            var s = State;
            s.phase = Phase.Alarm;
            s.phaseTimer = 0f;
            s.waveDirs = NextDirs;
            s.nextDirs = ShuffledDirs();
            s.waveNumber++;
            float minutes = s.survived / 60f;
            s.waveSize = Math.Min(Config.waveCountMax, Config.waveCount + (int)(minutes * Config.waveCountPerMinute));
            s.waveHp = Config.waveHp * (float)Math.Pow(Config.waveHpGrowth, minutes);
            foreach (var m in s.miners) m.alarmActive = 0f;
            Notices.Add($"경보! {DirText(s.waveDirs)}쪽에서 {s.waveSize}마리 접근{WaveMix()}");
        }

        public static string DirText(int[] dirs)
        {
            var parts = new string[dirs.Length];
            for (int i = 0; i < dirs.Length; i++) parts[i] = Dirs.Names[dirs[i]];
            return string.Join("·", parts);
        }

        void StartCombat()
        {
            var s = State;
            int extra = 0;
            foreach (var m in s.miners) if (m.alarmActive >= Config.extraScoutMinActive - 1e-3f) extra++;
            extra = Math.Min(extra, Config.maxExtraScouts);
            int total = s.waveSize + extra;
            s.spawnQueue.Clear();
            for (int i = 0; i < total; i++)
                QueueSpawn(TypeAt(i, total, CountInWave(MonsterType.Spitter), CountInWave(MonsterType.Stomper), CountInWave(MonsterType.Flapper)),
                    s.waveDirs[i % s.waveDirs.Length], s.waveHp, i * Config.spawnInterval);
            s.phase = Phase.Combat;
            s.phaseTimer = 0f;
            if (extra > 0) Notices.Add($"채굴 소음으로 {NameOf(MonsterType.Nibbler)} {extra}마리 추가");
        }

        void StepAttack(float dt)
        {
            var s = State;
            foreach (var b in s.buildings)
            {
                var target = TargetOf(b);
                if (target != null) target.hp -= GunDps(b.level) * dt;
            }
            var hqTarget = HqTarget();
            if (hqTarget != null) hqTarget.hp -= HqCannonDps * dt;
            StepMechAttack(dt);
            RemoveDead();
        }

        public Enemy TargetOf(Building b)
        {
            if (!b.Active || b.type != BuildingType.Gun) return null;
            var c = CellCenter(b.gx, b.gy);
            return PickTarget(e => Dist(e.x, e.z, c.x, c.z) <= Config.Of(BuildingType.Gun).range);
        }

        public Enemy HqTarget() => State.hqLost ? null : PickTarget(e => DistToHq(e) <= Config.hq.range);

        public float DistToHq(Enemy e)
        {
            var hq = HqPos;
            return Dist(e.x, e.z, hq.x, hq.z);
        }

        // 본부에 가장 가까운 적, 같으면 먼저 등장한 적
        Enemy PickTarget(Predicate<Enemy> inRange)
        {
            Enemy best = null;
            float bestD = 0f;
            foreach (var e in State.enemies)
            {
                if (e.hp <= 0f || !inRange(e)) continue;
                float d = DistToHq(e);
                if (best == null || d < bestD - 1e-4f || (Math.Abs(d - bestD) <= 1e-4f && e.id < best.id))
                {
                    best = e;
                    bestD = d;
                }
            }
            return best;
        }

        void StepMovement(float dt)
        {
            var s = State;
            for (int i = s.enemies.Count - 1; i >= 0; i--)
            {
                var e = s.enemies[i];
                if (StepMonsterAttack(e, dt)) continue;
                var goal = GoalOf(e);
                float d = Dist(e.x, e.z, goal.x, goal.z), stop = s.hqLost ? 0f : Config.hqRadius;
                if (d > stop)
                {
                    // 블록 중심에 도착하고 남은 거리는 같은 틱의 다음 구간으로 넘긴다.
                    float step = (d > 14f ? Config.approachSpeed * Config.monsterSpeed[(int)e.type] / Config.monsterSpeed[0] : e.speed) * PaceOf(e) * dt;
                    while (step > 0 && Dist(e.x, e.z, goal.x, goal.z) > stop)
                    {
                        float tx = goal.x, tz = goal.z;
                        int target = e.targetBlock;
                        if (target >= 0 && nextBlock[target] != target)
                        {
                            tx = (target % BlocksPerSide * 2 + 1) * Config.cellSize - HalfWorld;
                            tz = (target / BlocksPerSide * 2 + 1) * Config.cellSize - HalfWorld;
                        }
                        float remaining = Dist(e.x, e.z, tx, tz);
                        if (remaining <= step)
                        {
                            e.x = tx;
                            e.z = tz;
                            step -= remaining;
                            if (target >= 0) e.targetBlock = nextBlock[target];
                        }
                        else
                        {
                            e.x += (tx - e.x) / remaining * step;
                            e.z += (tz - e.z) / remaining * step;
                            break;
                        }
                    }
                    if (Dist(e.x, e.z, goal.x, goal.z) > stop) continue;
                }
                if (s.hqLost) continue;
                s.hp -= e.damage;
                s.lastDamageCause = CauseOf(e);
                s.enemies.RemoveAt(i);
            }
        }

        /// <summary>본부 말고 다 지은 건물이 하나라도 남았는지. 강화 중인 것도 센다.</summary>
        bool AnyStanding => State.buildings.Exists(b => b.Built || b.level > 1) || State.miners.Exists(m => m.Built || m.level > 1);

        void LoseHq()
        {
            State.hp = 0f;
            State.hqLost = true;
            if (!HasHq) RefundCrewQueue();
            BuildRoutes();
            if (AnyStanding) Notices.Add("본부 파괴! 남은 건물이 모두 부서지면 끝납니다");
        }

        void StepOutcome()
        {
            var s = State;
            if (s.hp <= 0f && !s.hqLost) LoseHq();
            if (s.hqLost && !AnyStanding)
            {
                s.phase = Phase.Lost;
                return;
            }
            bool cleared = s.spawnQueue.Count == 0 && s.enemies.Count == 0;
            if (s.phase == Phase.Combat && cleared)
            {
                s.defenses++;
                s.ore += Config.waveReward;
                s.vibration = 0f;
                s.phase = Phase.Maintenance;
                s.phaseTimer = 0f;
                Notices.Add($"방어 성공! 광물 +{Config.waveReward}");
            }
        }
    }
}
