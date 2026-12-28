using System;
using System.Collections.Generic;
using static DeepColony.Core.ColonyMap;

namespace DeepColony.Core
{
    // 적 무리의 전략. 침공 차수가 오를수록 집결, 역할별 표적, 산개, 약한 길 찾기를 차례로 배운다.
    // 수치를 GameConfig에 두면 서버 표에도 행이 있어야 로그인되므로 여기 상수로 둔다
    public class Swarm
    {
        public const int MusterFrom = 4, RolesFrom = 5, ScatterFrom = 6, FlankFrom = 7;
        /// <summary>집결지에서 가장 오래 기다리는 초. 이만큼 지나면 덜 모여도 돌격해서 전투가 늘 끝난다.</summary>
        public const float MusterTime = 20f;
        // 가장 바깥 시설에서 기관포 사거리보다 조금 더 떨어진 곳에 모인다
        const float MusterGap = 16f, MusterMin = 30f;
        // 이 초당 피해가 닿는 블록 하나를 지나느니 한 블록 돌아간다
        const float DangerDps = 8f;
        const float ScatterWidth = 2f;
        const float BlockedCost = 1000f;

        readonly GameConfig config;
        readonly GameState state;
        readonly List<Notice> notices;
        readonly ColonyMap map;
        readonly ResearchLab lab;

        readonly float[] musterAt = new float[Dirs.Count];
        float[] danger;
        int[] flank, siege;
        int plannedLayout = -1, plannedWave = -1, noticedWave = -1;

        internal Swarm(GameConfig config, GameState state, List<Notice> notices, ColonyMap map, ResearchLab lab)
        {
            this.config = config;
            this.state = state;
            this.notices = notices;
            this.map = map;
            this.lab = lab;
        }

        static bool IsPowerSource(Building b) => b.type is BuildingType.Solar or BuildingType.Relay or BuildingType.Battery;

        bool Roles => state.waveNumber >= RolesFrom && !state.hqLost;

        /// <summary>포탑을 찾아가는 중이라 길을 막지 않는 다른 시설은 그냥 지나치는지.</summary>
        internal bool Sieges(Enemy e) => HuntsTowers(e) && e.targetBlock >= 0 && !Occupied(e.targetBlock);

        bool HuntsTowers(Enemy e) => Roles && siege != null && e.type == MonsterType.Spitter;

        internal bool Holds(Enemy e) => !e.charging && state.waveNumber >= MusterFrom && !state.hqLost && map.DistToHq(e) <= musterAt[e.dir];

        /// <summary>표적 후보에 더하는 점수. 브루트는 닿는 것 가운데 화력이 센 포탑을, 스피터는 멀리 쏘는 박격포를 먼저 노린다.</summary>
        internal float LureOf(Enemy e, Building b)
        {
            if (!Roles || !b.IsTower || !(e.type is MonsterType.Stomper or MonsterType.Spitter)) return 0f;
            return 100f + 10f * (e.type == MonsterType.Spitter ? (b.type == BuildingType.Mortar ? 1f : 0f) : DpsOf(b) / DangerDps);
        }

        float DpsOf(Building b) => b.type == BuildingType.Gun ? lab.GunDps(b.level) : b.type == BuildingType.Laser ? lab.LaserDps(b.level) : 0f;

        internal int NextBlock(Enemy e, int block)
        {
            if (HuntsTowers(e) && siege[block] >= 0 && siege[block] != block) return siege[block];
            return flank != null && state.waveNumber >= FlankFrom && !state.hqLost && flank[block] >= 0 ? flank[block] : map.NextBlock(block);
        }

        internal (float x, float z) LaneOf(Enemy e) => !e.scattered ? (0f, 0f)
            : (((e.id * 37 % 11) / 5f - 1f) * ScatterWidth, ((e.id * 53 % 13) / 6f - 1f) * ScatterWidth);

        /// <summary>범위 피해에 맞은 무리는 뭉치지 않고 벌어져 온다.</summary>
        internal void HitByBlast(Enemy e) => e.scattered |= state.waveNumber >= ScatterFrom;

        internal void Step(float dt)
        {
            if (state.waveNumber < MusterFrom || state.enemies.Count == 0) return;
            if (plannedLayout != map.LayoutVersion || plannedWave != state.waveNumber) Plan();
            Muster(dt);
            foreach (var e in state.enemies)
                if (e.type == MonsterType.Flapper)
                {
                    // 모두 전력으로 가면 본부가 오히려 편해져서 절반은 본부로 간다
                    if (!Roles || !e.charging || (e.id % 2 == 0 && !e.elite)) e.prey = null;
                    else if (e.prey == null || !state.buildings.Contains(e.prey)) e.prey = PreyOf(e);
                }
        }

        // 모이는 중에는 맞는 즉시, 아니면 같은 방향이 다 모이거나 기다릴 만큼 기다렸을 때 함께 달려든다
        void Muster(float dt)
        {
            var charge = new bool[Dirs.Count];
            var late = new bool[Dirs.Count];
            var slowest = new float[Dirs.Count];
            Array.Fill(slowest, float.MaxValue);
            foreach (var p in state.spawnQueue) late[p.dir] = true;
            foreach (var e in state.enemies)
            {
                if (musterAt[e.dir] <= 0f) e.charging = true;
                if (e.charging) continue;
                if (!Holds(e))
                {
                    if (e.hp < e.maxHp) e.charging = true;
                    else late[e.dir] = true;
                    continue;
                }
                e.waited += dt;
                slowest[e.dir] = Math.Min(slowest[e.dir], config.monsterSpeed[(int)e.type]);
                if (e.hp < e.maxHp || e.waited >= MusterTime) charge[e.dir] = true;
                if (noticedWave == state.waveNumber) continue;
                noticedWave = state.waveNumber;
                notices.Add(new Notice(NoticeKind.Muster, $"{Dirs.Names[e.dir]}쪽에 적 집결 중"));
            }
            foreach (var e in state.enemies)
            {
                if (e.charging || !Holds(e) || (!charge[e.dir] && late[e.dir])) continue;
                e.charging = true;
                e.pace = slowest[e.dir] / config.monsterSpeed[(int)e.type];
            }
        }

        // 태양광, 중계기, 저장소 가운데 포탑이 덜 지키고 가까운 곳
        Building PreyOf(Enemy e)
        {
            Building best = null;
            float bestCost = float.MaxValue;
            foreach (var b in state.buildings)
            {
                if (!IsPowerSource(b)) continue;
                var c = map.BuildingCenter(b);
                float cost = Dist(e.x, e.z, c.x, c.z) + 10f * danger[map.EntryBlock(c.x, c.z)];
                if (cost >= bestCost) continue;
                (best, bestCost) = (b, cost);
            }
            return best;
        }

        void Plan()
        {
            plannedLayout = map.LayoutVersion;
            plannedWave = state.waveNumber;
            var hq = map.HqPos;
            Array.Fill(musterAt, MusterMin);
            void Reach((float x, float z) c)
            {
                for (int d = 0; d < Dirs.Count; d++)
                    if ((c.x - hq.x) * Dirs.X[d] + (c.z - hq.z) * Dirs.Z[d] is float ahead && ahead >= 0.7f * Dist(c.x, c.z, hq.x, hq.z))
                        musterAt[d] = Math.Max(musterAt[d], Math.Min(map.HalfWorld - 6f, Dist(c.x, c.z, hq.x, hq.z) + MusterGap));
            }
            foreach (var b in state.buildings) Reach(map.BuildingCenter(b));
            foreach (var m in state.miners) Reach(map.CellCenter(m.gx, m.gy));
            // 사거리 밖에서 모여도 뭉쳐 들어오다 포탄 한 발에 함께 쓰러지므로, 박격포가 지키는 방향에서는 모이지 않는다
            foreach (var b in state.buildings)
            {
                if (b.type != BuildingType.Mortar || !b.Active) continue;
                var c = map.BuildingCenter(b);
                float range = config.Of(b.type).range;
                for (int d = 0; d < Dirs.Count; d++)
                    if (Dist(c.x, c.z, hq.x, hq.z) <= range || Dist(c.x, c.z, hq.x + Dirs.X[d] * musterAt[d], hq.z + Dirs.Z[d] * musterAt[d]) <= range) musterAt[d] = 0f;
            }

            int n = map.BlocksPerSide;
            danger = new float[n * n];
            var towers = new List<int>();
            foreach (var b in state.buildings)
            {
                if (!b.IsTower) continue;
                var c = map.BuildingCenter(b);
                var size = SizeOf(b.type);
                for (int y = b.gy / 2; y <= (b.gy + size.h - 1) / 2; y++)
                    for (int x = b.gx / 2; x <= (b.gx + size.w - 1) / 2; x++) towers.Add(y * n + x);
                float range = config.Of(b.type).range, dps = b.Active ? DpsOf(b) / DangerDps : 0f;
                if (dps <= 0f) continue;
                for (int i = 0; i < danger.Length; i++)
                    if (Dist((i % n * 2 + 1) * config.cellSize - map.HalfWorld, (i / n * 2 + 1) * config.cellSize - map.HalfWorld, c.x, c.z) <= range) danger[i] += dps;
            }
            siege = towers.Count > 0 ? Field(towers) : null;
            var gates = new List<int>();
            for (int i = 0; i < danger.Length; i++) if (map.NextBlock(i) == i) gates.Add(i);
            flank = Field(gates);
        }

        bool Occupied(int block)
        {
            int n = map.BlocksPerSide, cell = block / n * 2 * map.GridSide + block % n * 2;
            return map.IsBlocked(cell) || map.IsBlocked(cell + 1) || map.IsBlocked(cell + map.GridSide) || map.IsBlocked(cell + map.GridSide + 1);
        }

        // ColonyMap.BuildRoutes와 같은 길 규칙에, 포탑이 지키는 블록을 비싸게 쳐서 roots까지 가는 길을 구한다
        int[] Field(List<int> roots)
        {
            int n = map.BlocksPerSide;
            var next = new int[n * n];
            var cost = new float[n * n];
            Array.Fill(next, -1);
            Array.Fill(cost, float.MaxValue);
            var open = new SortedSet<(float cost, int block)>();
            foreach (int r in roots)
            {
                next[r] = r;
                cost[r] = 0f;
                open.Add((0f, r));
            }
            while (open.Count > 0)
            {
                var (c, i) = open.Min;
                open.Remove((c, i));
                for (int d = 0; d < Dirs.Count; d++)
                {
                    int j = TerrainGen.Neighbor(i, d, n);
                    if (j < 0 || !TerrainGen.CanStep(map.Terrain, map.RampDirs, n, i, d)) continue;
                    float to = c + 1f + danger[j] + (Occupied(j) ? BlockedCost : 0f);
                    if (to >= cost[j]) continue;
                    open.Remove((cost[j], j));
                    cost[j] = to;
                    next[j] = i;
                    open.Add((to, j));
                }
            }
            return next;
        }
    }
}
