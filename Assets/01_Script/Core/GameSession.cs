using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    // 한 판의 상태와 규칙. 명령은 실패 사유 문자열을 돌려주고 성공이면 null.
    public class GameSession
    {
        public readonly GameConfig Config;
        public readonly GameState State;
        public readonly List<string> Notices = new List<string>();

        public GameSession(GameConfig config)
        {
            Config = config;
            State = new GameState { hp = config.hqMaxHp, ore = config.startOre, startRegion = config.startRegion, mapSeed = config.mapSeed };
            Terrain = TerrainGen.Generate(config.mapSeed, BlocksPerSide, config.cellsPerRegion / 2);
            int n = config.regionsPerSide;
            int sx = config.startRegion % n, sy = config.startRegion / n;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int tier = Math.Min(Math.Max(Math.Abs(x - sx), Math.Abs(y - sy)), config.tierRate.Length - 1);
                State.regions.Add(new Region { x = x, y = y, tier = tier, mine = DepthState.Create(tier) });
            }
            State.regions[config.startRegion].claimed = true;
            State.crew = config.startCrew;
            State.nextDirs = DirsForWave(1);
        }

        public bool Over => State.phase == Phase.Won || State.phase == Phase.Lost;

        // ───── 격자 ─────

        public int GridSide => Config.regionsPerSide * Config.cellsPerRegion;
        public int BlocksPerSide => GridSide / 2;
        /// <summary>블록(2×2칸)마다 높이. 시드에서 다시 만들 수 있어 저장하지 않는다.</summary>
        public int[] Terrain { get; }
        public int BlockLevel(int bx, int by) => Terrain[by * BlocksPerSide + bx];
        public int LevelAt(int gx, int gy) => BlockLevel(gx / 2, gy / 2);
        public float HalfWorld => GridSide * Config.cellSize * 0.5f;

        public (float x, float z) CellCenter(int gx, int gy) =>
            ((gx + 0.5f) * Config.cellSize - HalfWorld, (gy + 0.5f) * Config.cellSize - HalfWorld);

        // 칸 가운데 2×2 격자는 본부나 광산 입구 자리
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

        public bool IsReservedCell(int gx, int gy)
        {
            int c = Config.cellsPerRegion, lx = gx % c, ly = gy % c;
            return (lx == c / 2 - 1 || lx == c / 2) && (ly == c / 2 - 1 || ly == c / 2);
        }

        public bool CanBuildAt(int gx, int gy) =>
            InGrid(gx, gy) && State.regions[RegionOfCell(gx, gy)].claimed && !IsReservedCell(gx, gy) && LevelAt(gx, gy) == 0 && BuildingAt(gx, gy) == null;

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

        public int PowerSupply
        {
            get
            {
                int s = Config.startPower;
                foreach (var b in State.buildings)
                    if (b.type == BuildingType.Generator && b.Built) s += Config.generatorSupply * b.level;
                return s;
            }
        }

        public int PowerUsed
        {
            get
            {
                int u = 0;
                foreach (var m in State.miners) if (m.Active) u += PowerOf(m);
                foreach (var b in State.buildings) if (b.Active) u += PowerOf(b);
                return u;
            }
        }

        public int PowerOf(Miner m) =>
            m.crystal ? Config.crystalMinerPower : Config.minerPower + (m.level - 1) * Config.minerUpgradePower;

        public int PowerOf(Building b) => b.type == BuildingType.Gun
            ? Config.gunPower + (b.level - 1) * Config.gunUpgradePower
            : PowerOf(b.type);

        public int PowerOf(BuildingType t)
        {
            switch (t)
            {
                case BuildingType.Gun: return Config.gunPower;
                case BuildingType.Cooler: return Config.coolerPower;
                case BuildingType.Radar: return Config.radarPower;
                case BuildingType.RepairBay: return Config.repairBayPower;
                default: return 0;
            }
        }

        public float CostOf(BuildingType t)
        {
            switch (t)
            {
                case BuildingType.Gun: return Config.gunCost;
                case BuildingType.Generator: return Config.generatorCost;
                case BuildingType.Cooler: return Config.coolerCost;
                case BuildingType.Radar: return Config.radarCost;
                case BuildingType.RepairBay: return Config.repairBayCost;
                case BuildingType.Depot: return Config.depotCost;
                default: return Config.landingPadCost;
            }
        }

        public int MaxOf(BuildingType t) =>
            t == BuildingType.Cooler ? Config.coolerMax : t == BuildingType.Radar ? Config.radarMax : int.MaxValue;

        // 전력을 쓰지 않는 시설은 완공되면 항상 켜져 있고 끌 수 없다
        public bool IsPassive(BuildingType t) => PowerOf(t) == 0;

        public int CountOf(BuildingType t, bool activeOnly)
        {
            int n = 0;
            foreach (var b in State.buildings) if (b.type == t && (activeOnly ? b.Active : true)) n++;
            return n;
        }

        public int CrewCap => Config.startCrew + Config.landingPadCrew * CountOf(BuildingType.LandingPad, true);

        public int CrewUsed
        {
            get
            {
                int n = 0;
                foreach (var m in State.miners) if (m.Active) n++;
                return n;
            }
        }

        public float CrewEta =>
            CountOf(BuildingType.LandingPad, true) == 0 || State.crew >= CrewCap ? float.PositiveInfinity : Config.crewInterval - State.crewProgress;

        public float AlarmDuration =>
            Config.alarmDuration + Config.radarAlarmBonus * Math.Min(CountOf(BuildingType.Radar, true), Config.radarMax);

        public bool HasRadar => CountOf(BuildingType.Radar, true) > 0;

        public float OreRateOf(Miner m)
        {
            if (m.crystal) return 0f;
            float r = Config.tierRate[TierOf(m)];
            if (m.onVein) r *= Config.veinBonus;
            if (m.level > 1) r *= Config.minerUpgradeOutputMul;
            return r;
        }

        public float OreIncome
        {
            get
            {
                float r = BaseIncome;
                foreach (var m in State.miners) if (m.Active) r += OreRateOf(m);
                return r;
            }
        }

        public float BaseIncome => Config.hqIncome + Config.depotIncome * CountOf(BuildingType.Depot, true);

        public float NoiseOf(Miner m)
        {
            float n = Config.tierNoise[TierOf(m)];
            if (m.level > 1) n *= Config.minerUpgradeNoiseMul;
            return n;
        }

        public int TierOf(Miner m) => State.regions[m.region].tier;

        public float NoiseRate
        {
            get
            {
                if (State.phase != Phase.Mining) return 0f;
                float n = 0f;
                foreach (var m in State.miners) if (m.Active) n += NoiseOf(m);
                n *= 1f - Config.coolerNoiseCut * Math.Min(CountOf(BuildingType.Cooler, true), Config.coolerMax);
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
                    case Phase.Final: return Config.finalDuration - State.phaseTimer;
                    default: return 0f;
                }
            }
        }

        public bool CanActivateBeacon =>
            (State.phase == Phase.Mining || State.phase == Phase.Maintenance) && State.crystals >= Config.crystalGoal;

        public Miner MinerAt(int region, int x, int y) =>
            State.miners.Find(m => m.region == region && m.x == x && m.y == y);

        public Building BuildingAt(int gx, int gy) => State.buildings.Find(b => b.gx == gx && b.gy == gy);

        public int MinerCount(int region) => State.miners.FindAll(m => m.region == region).Count;

        bool ValidMine(int region) => region >= 0 && region < State.regions.Count && State.regions[region].claimed;

        public bool CanDig(int region, int x, int y)
        {
            if (!ValidMine(region) || !DepthState.InBounds(x, y)) return false;
            var d = State.regions[region].mine;
            if (d.At(x, y).open) return false;
            return IsOpen(d, x + 1, y) || IsOpen(d, x - 1, y) || IsOpen(d, x, y + 1) || IsOpen(d, x, y - 1);
        }

        static bool IsOpen(DepthState d, int x, int y) => DepthState.InBounds(x, y) && d.At(x, y).open;

        public int HitsRequired(Tile t) => t.kind == TileKind.Rock ? Config.rockHits : Config.veinHits;

        // ───── 명령 ─────

        public string Dig(int region, int x, int y)
        {
            if (Over) return "게임이 끝났습니다";
            if (!CanDig(region, x, y)) return "열린 칸과 붙은 곳만 뚫을 수 있습니다";
            var t = State.regions[region].mine.At(x, y);
            t.hits++;
            State.envClockStarted = true;
            if (State.phase == Phase.Mining) State.vibration += Config.digNoise;
            if (t.hits >= HitsRequired(t))
            {
                t.open = true;
                float reward = t.kind == TileKind.Rock ? Config.rockOre : Config.veinOre;
                State.ore += reward;
                State.totalOreMined += reward;
            }
            return null;
        }

        public string PlaceMiner(int region, int x, int y)
        {
            if (Over) return "게임이 끝났습니다";
            if (!ValidMine(region) || !DepthState.InBounds(x, y)) return "개척하지 않은 칸입니다";
            var t = State.regions[region].mine.At(x, y);
            if (!t.Minable) return "직접 뚫은 칸에만 설치할 수 있습니다";
            if (MinerAt(region, x, y) != null) return "이미 채굴기가 있습니다";
            if (MinerCount(region) >= Config.minersPerDepth) return $"광산마다 채굴기는 {Config.minersPerDepth}대까지입니다";
            bool crystal = t.kind == TileKind.Crystal;
            float cost = crystal ? Config.crystalMinerCost : Config.minerCost;
            if (State.ore < cost) return $"광물 {Math.Ceiling(cost - State.ore)} 부족";
            State.ore -= cost;
            State.miners.Add(new Miner
            {
                id = State.nextId++, region = region, x = x, y = y, crystal = crystal,
                onVein = t.kind == TileKind.Vein, build = Config.buildTime, spent = cost,
            });
            return null;
        }

        public string Build(int gx, int gy, BuildingType type)
        {
            if (Over) return "게임이 끝났습니다";
            if (!CanBuildAt(gx, gy)) return "개척한 칸의 빈 자리에만 지을 수 있습니다";
            if (CountOf(type, false) >= MaxOf(type)) return $"이 시설은 {MaxOf(type)}기까지입니다";
            float cost = CostOf(type);
            if (State.ore < cost) return $"광물 {Math.Ceiling(cost - State.ore)} 부족";
            State.ore -= cost;
            State.buildings.Add(new Building
            {
                id = State.nextId++, gx = gx, gy = gy, type = type, build = Config.buildTime, spent = cost,
            });
            return null;
        }

        public string UpgradeMiner(Miner m)
        {
            if (Over) return "게임이 끝났습니다";
            if (m.crystal) return "결정 채굴기는 강화할 수 없습니다";
            if (m.level > 1) return "이미 강화했습니다";
            if (!m.Built) return "건설 중입니다";
            if (State.ore < Config.minerUpgradeCost) return $"광물 {Math.Ceiling(Config.minerUpgradeCost - State.ore)} 부족";
            State.ore -= Config.minerUpgradeCost;
            m.spent += Config.minerUpgradeCost;
            m.level = 2;
            m.enabled = false;
            m.build = Config.buildTime;
            return null;
        }

        public string UpgradeBuilding(Building b)
        {
            if (Over) return "게임이 끝났습니다";
            if (b.type != BuildingType.Gun && b.type != BuildingType.Generator) return "강화할 수 없는 시설입니다";
            if (b.level > 1) return "이미 강화했습니다";
            if (!b.Built) return "건설 중입니다";
            float cost = b.type == BuildingType.Gun ? Config.gunUpgradeCost : Config.generatorUpgradeCost;
            if (State.ore < cost) return $"광물 {Math.Ceiling(cost - State.ore)} 부족";
            State.ore -= cost;
            b.spent += cost;
            b.level = 2;
            b.enabled = false;
            b.build = Config.buildTime;
            return null;
        }

        public string SetMinerEnabled(Miner m, bool on)
        {
            if (!m.Built) return "건설 중입니다";
            if (on && !m.enabled)
            {
                int lack = PowerUsed + PowerOf(m) - PowerSupply;
                if (lack > 0) return $"전력 {lack} 부족";
                if (CrewUsed >= State.crew) return "인원 부족 — 착륙장을 지으세요";
            }
            m.enabled = on;
            return null;
        }

        public string SetBuildingEnabled(Building b, bool on)
        {
            if (IsPassive(b.type)) return "끌 수 없는 시설입니다";
            if (!b.Built) return "건설 중입니다";
            if (on && !b.enabled)
            {
                int lack = PowerUsed + PowerOf(b) - PowerSupply;
                if (lack > 0) return $"전력 {lack} 부족";
            }
            b.enabled = on;
            return null;
        }

        public void DemolishMiner(Miner m)
        {
            State.ore += (float)Math.Floor(m.spent / 2f);
            State.miners.Remove(m);
        }

        public void DemolishBuilding(Building b)
        {
            State.ore += (float)Math.Floor(b.spent / 2f);
            State.buildings.Remove(b);
            State.crew = Math.Min(State.crew, CrewCap);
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
            return null;
        }

        public string Repair()
        {
            if (Over) return "게임이 끝났습니다";
            if (State.repairCooldown > 0f) return $"재사용까지 {Math.Ceiling(State.repairCooldown)}초";
            if (State.hp >= Config.hqMaxHp) return "체력이 가득합니다";
            if (State.ore < Config.repairCost) return $"광물 {Math.Ceiling(Config.repairCost - State.ore)} 부족";
            State.ore -= Config.repairCost;
            State.hp = Math.Min(Config.hqMaxHp, State.hp + Config.repairHp);
            State.repairCooldown = Config.repairCooldown;
            return null;
        }

        public string EmergencyFire(float x, float z)
        {
            if (Over) return "게임이 끝났습니다";
            if (State.emergencyCooldown > 0f) return $"재사용까지 {Math.Ceiling(State.emergencyCooldown)}초";
            foreach (var e in State.enemies)
                if (Dist(e.x, e.z, x, z) <= Config.emergencyRadius) e.hp -= Config.emergencyDamage;
            State.enemies.RemoveAll(e => e.hp <= 0f);
            State.emergencyCooldown = Config.emergencyCooldown;
            return null;
        }

        // 정지한 포탑을 설치 순서대로 켜고, 모자란 전력은 등급 낮은 칸의 채굴기부터 꺼서 마련한다.
        public void DefensePriority()
        {
            foreach (var b in State.buildings)
            {
                if (b.type != BuildingType.Gun || !b.Built || b.enabled) continue;
                while (PowerUsed + PowerOf(b) > PowerSupply)
                {
                    var m = LowestTierActiveMiner();
                    if (m == null) break;
                    m.enabled = false;
                }
                if (PowerUsed + PowerOf(b) <= PowerSupply) b.enabled = true;
            }
        }

        public string ActivateBeacon()
        {
            if (Over) return "게임이 끝났습니다";
            if (State.phase != Phase.Mining && State.phase != Phase.Maintenance) return "경보·침공 중에는 가동할 수 없습니다";
            if (State.crystals < Config.crystalGoal) return $"결정 {Config.crystalGoal - State.crystals}개 부족";
            State.crystals -= Config.crystalGoal;
            State.phase = Phase.Final;
            State.phaseTimer = 0f;
            State.spawnQueue.Clear();
            int i = 0;
            foreach (float start in Config.finalGroupTimes)
                for (int k = 0; k < Config.finalGroupCount; k++, i++)
                    State.spawnQueue.Add(new PendingSpawn
                        { dir = i % Dirs.Count, offset = RandomOffset(), hp = Config.finalHp, at = start + k * Config.finalSpawnInterval });
            Notices.Add("구조 신호기 가동! 45초를 버티세요");
            return null;
        }

        // ───── 시뮬레이션: 전력 → 생산 → 경보·스폰 → 공격 → 이동·피해 → 승패 ─────

        public void Tick(float dt)
        {
            if (Over) return;
            var s = State;
            s.time += dt;
            s.repairCooldown = Math.Max(0f, s.repairCooldown - dt);
            s.emergencyCooldown = Math.Max(0f, s.emergencyCooldown - dt);

            StepConstruction(dt);
            EnforcePower();
            StepProduction(dt);
            StepPhase(dt);
            StepAttack(dt);
            StepMovement(dt);
            StepOutcome();
        }

        void StepConstruction(float dt)
        {
            foreach (var m in State.miners)
            {
                if (m.Built) continue;
                m.build -= dt;
                if (m.Built) m.enabled = PowerUsed + PowerOf(m) <= PowerSupply && CrewUsed < State.crew;
            }
            foreach (var b in State.buildings)
            {
                if (b.Built) continue;
                b.build -= dt;
                if (b.Built) b.enabled = IsPassive(b.type) || PowerUsed + PowerOf(b) <= PowerSupply;
            }
        }

        void EnforcePower()
        {
            while (CrewUsed > State.crew)
            {
                Miner last = null;
                foreach (var m in State.miners) if (m.Active) last = m;
                last.enabled = false;
            }
            while (PowerUsed > PowerSupply)
            {
                var m = LowestTierActiveMiner();
                if (m != null) { m.enabled = false; continue; }
                Building last = null;
                foreach (var b in State.buildings) if (b.Active && PowerOf(b) > 0) last = b;
                if (last == null) break;
                last.enabled = false;
            }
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

        public (float x, float z) SpawnPoint(int dir, float offset)
        {
            var hq = HqPos;
            float px = -Dirs.Z[dir], pz = Dirs.X[dir];
            // 가장자리에 착륙해도 적이 맵 밖 허공에서 나오지 않게 한다
            float lim = HalfWorld - Config.cellSize;
            return (Math.Max(-lim, Math.Min(lim, hq.x + Dirs.X[dir] * Config.spawnDistance + px * offset)),
                    Math.Max(-lim, Math.Min(lim, hq.z + Dirs.Z[dir] * Config.spawnDistance + pz * offset)));
        }

        void StepProduction(float dt)
        {
            var s = State;
            s.ore += BaseIncome * dt;
            if ((s.phase == Phase.Mining || s.phase == Phase.Maintenance) && s.hp < Config.hqMaxHp)
                s.hp = Math.Min(Config.hqMaxHp, s.hp + Config.repairBayHps * CountOf(BuildingType.RepairBay, true) * dt);
            if (float.IsInfinity(CrewEta)) s.crewProgress = 0f;
            else
            {
                s.crewProgress += dt;
                if (s.crewProgress >= Config.crewInterval - 1e-3f)
                {
                    s.crewProgress = 0f;
                    s.crew++;
                    Notices.Add("착륙선 도착: 인원 +1");
                }
            }
            foreach (var m in s.miners)
            {
                if (!m.Active) continue;
                if (m.crystal)
                {
                    m.crystalProgress += dt;
                    while (m.crystalProgress >= Config.crystalInterval - 1e-3f)
                    {
                        m.crystalProgress -= Config.crystalInterval;
                        s.crystals++;
                    }
                }
                else
                {
                    float o = OreRateOf(m) * dt;
                    s.ore += o;
                    s.totalOreMined += o;
                }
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
                case Phase.Final:
                    s.phaseTimer += dt;
                    float now = s.phaseTimer + 1e-3f;
                    foreach (var p in s.spawnQueue)
                    {
                        if (p.at > now) continue;
                        var at = SpawnPoint(p.dir, p.offset);
                        s.enemies.Add(new Enemy
                        {
                            id = s.nextId++, dir = p.dir, x = at.x, z = at.z, hp = p.hp, maxHp = p.hp,
                            speed = Config.enemySpeed, damage = Config.scoutDamage,
                        });
                    }
                    s.spawnQueue.RemoveAll(p => p.at <= now);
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

        // 첫 침공은 한 방향, 이후는 서로 다른 두 방향
        int[] DirsForWave(int wave)
        {
            int a = (int)(NextRandom() * Dirs.Count) % Dirs.Count;
            if (wave <= 1) return new[] { a };
            int b = (a + 1 + (int)(NextRandom() * (Dirs.Count - 1)) % (Dirs.Count - 1)) % Dirs.Count;
            return new[] { a, b };
        }

        static T Pick<T>(T[] arr, int wave) => arr[Math.Min(wave - 1, arr.Length - 1)];

        void StartAlarm()
        {
            var s = State;
            s.phase = Phase.Alarm;
            s.phaseTimer = 0f;
            s.waveNumber++;
            int want = s.waveNumber <= 1 ? 1 : 2;
            s.waveDirs = s.nextDirs.Length == want ? s.nextDirs : DirsForWave(s.waveNumber);
            s.nextDirs = DirsForWave(s.waveNumber + 1);
            s.waveSize = Pick(Config.waveCount, s.waveNumber);
            foreach (var m in s.miners) m.alarmActive = 0f;
            Notices.Add($"경보! {DirText(s.waveDirs)}쪽에서 {s.waveSize}마리 접근");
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
            float hp = Pick(Config.waveHp, s.waveNumber);
            s.spawnQueue.Clear();
            for (int i = 0; i < total; i++)
                s.spawnQueue.Add(new PendingSpawn
                    { dir = s.waveDirs[i % s.waveDirs.Length], offset = RandomOffset(), hp = hp, at = i * Config.spawnInterval });
            s.phase = Phase.Combat;
            s.phaseTimer = 0f;
            if (extra > 0) Notices.Add($"채굴 소음으로 정찰병 {extra}마리 추가");
        }

        void StepAttack(float dt)
        {
            var s = State;
            foreach (var b in s.buildings)
            {
                var target = TargetOf(b);
                if (target != null) target.hp -= (b.level > 1 ? Config.gunUpgradeDps : Config.gunDps) * dt;
            }
            var hq = HqPos;
            var hqTarget = PickTarget(e => Dist(e.x, e.z, hq.x, hq.z) <= Config.hqCannonRange);
            if (hqTarget != null) hqTarget.hp -= Config.hqCannonDps * dt;
            s.enemies.RemoveAll(e => e.hp <= 0f);
        }

        public Enemy TargetOf(Building b)
        {
            if (!b.Active || b.type != BuildingType.Gun) return null;
            var c = CellCenter(b.gx, b.gy);
            return PickTarget(e => Dist(e.x, e.z, c.x, c.z) <= Config.gunRange);
        }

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
                var hq = HqPos;
                float d = Dist(e.x, e.z, hq.x, hq.z);
                float step = e.speed * dt;
                if (d - step > Config.hqRadius)
                {
                    e.x += (hq.x - e.x) / d * step;
                    e.z += (hq.z - e.z) / d * step;
                    continue;
                }
                s.hp -= e.damage;
                s.lastDamageCause = $"{Dirs.Names[e.dir]}쪽에서 들어온 정찰병";
                s.enemies.RemoveAt(i);
            }
        }

        void StepOutcome()
        {
            var s = State;
            if (s.hp <= 0f)
            {
                s.hp = 0f;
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
            else if (s.phase == Phase.Final && s.phaseTimer >= Config.finalDuration - 1e-3f)
            {
                s.phase = Phase.Won;
            }
        }
    }
}
