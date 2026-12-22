using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    // 메카 생산·전력·이동·전투. 인원은 생산을 걸 때 메카로 넘어가며, 파괴되면 돌아오지 않는다.
    public partial class GameSession
    {
        public static BuildingType ProducerOf(MechType t) => BuildingType.RepairBay;

        public int PowerOf(Mech m) => Config.mechs[(int)m.type].power;

        public (float x, float z) BuildingCenter(Building b)
        {
            var size = SizeOf(b.type);
            var c = CellCenter(b.gx, b.gy);
            return (c.x + (size.w - 1) * Config.cellSize * 0.5f, c.z + (size.h - 1) * Config.cellSize * 0.5f);
        }

        // 남·북·서·동 순으로 비어 있고 같은 높이인 바로 옆 칸에서 나온다. 여러 기가 겹치지 않게 id로 벽을 따라 벌려 세운다
        (float x, float z) RallyOf(Building b, int id)
        {
            var size = SizeOf(b.type);
            int n = BlocksPerSide, level = Terrain[b.gy / 2 * n + b.gx / 2];
            int mx = b.gx + size.w / 2, my = b.gy + size.h / 2;
            var sides = new[] { (mx, b.gy - 1), (mx, b.gy + size.h), (b.gx - 1, my), (b.gx + size.w, my) };
            int side = 0;
            for (int i = 0; i < sides.Length; i++)
            {
                var (gx, gy) = sides[i];
                if (!InGrid(gx, gy) || IsReservedCell(gx, gy) || BuildingAt(gx, gy) != null || MinerAt(gx, gy) != null || Terrain[gy / 2 * n + gx / 2] != level) continue;
                side = i;
                break;
            }
            var c = CellCenter(sides[side].Item1, sides[side].Item2);
            float offset = (id % 3 - 1) * Config.cellSize * 0.9f;
            return side < 2 ? (c.x + offset, c.z) : (c.x, c.z + offset);
        }

        public string QueueMech(Building b, MechType t)
        {
            if (Over) return "게임이 끝났습니다";
            if (b.type != ProducerOf(t)) return "이 시설에서는 만들 수 없습니다";
            if (!b.Built) return "건설 중입니다";
            if (b.queue.Count >= Config.mechQueueMax) return $"대기열은 {Config.mechQueueMax}기까지입니다";
            int i = (int)t;
            if (State.ore < Config.mechs[i].ore) return $"광물 {Math.Ceiling(Config.mechs[i].ore - State.ore)} 부족";
            if (State.crystals < Config.mechs[i].crystal) return $"결정 {Config.mechs[i].crystal - State.crystals}개 부족";
            // 전력이 모자라 멈춘 로봇도 메카에는 탈 수 있다
            int free = IdleCrew + State.crewOff;
            if (free < Config.mechs[i].crew) return $"작업 로봇 {Config.mechs[i].crew - free}기 부족";
            if (CrewTotal > CrewCap) return $"로봇 상한 초과 {CrewTotal}/{CrewCap} — 격납고를 지으세요";
            State.ore -= Config.mechs[i].ore;
            State.crystals -= Config.mechs[i].crystal;
            State.crew -= Config.mechs[i].crew;
            SettleWorkers();
            b.queue.Add(t);
            return null;
        }

        public void CancelMech(Building b, int index)
        {
            if (index < 0 || index >= b.queue.Count) return;
            int i = (int)b.queue[index];
            State.ore += Config.mechs[i].ore;
            State.crystals += Config.mechs[i].crystal;
            State.crew += Config.mechs[i].crew;
            b.queue.RemoveAt(index);
            if (index == 0) b.produce = 0f;
        }

        void StepMechProduction(float dt)
        {
            foreach (var b in State.buildings)
            {
                if (b.queue.Count == 0 || !b.Active) continue;
                b.produce += dt;
                var t = b.queue[0];
                if (b.produce < Config.mechs[(int)t].buildTime - 1e-3f) continue;
                b.produce = 0f;
                b.queue.RemoveAt(0);
                int id = State.nextId++;
                var at = RallyOf(b, id);
                float hp = MaxHpOf(t);
                var m = new Mech { id = id, type = t, x = at.x, z = at.z, hp = hp, maxHp = hp };
                State.mechs.Add(m);
                m.enabled = PowerCommitted() <= PowerSupply;
                m.starved = !m.enabled;
                Notices.Add(m.enabled ? $"{NameOf(t)} 출격" : $"{NameOf(t)} 출격 — 전력 부족으로 대기");
            }
            foreach (var m in State.mechs)
            {
                if (m.hp >= m.maxHp) continue;
                foreach (var b in State.buildings)
                {
                    if (b.type != BuildingType.RepairBay || !b.Active) continue;
                    var c = BuildingCenter(b);
                    if (Dist(m.x, m.z, c.x, c.z) > Config.Of(BuildingType.RepairBay).range) continue;
                    m.hp = Math.Min(m.maxHp, m.hp + Config.Of(BuildingType.RepairBay).repairHps * dt);
                    break;
                }
            }
        }

        (float x, float z) CellCenter(int cell) => CellCenter(cell % GridSide, cell / GridSide);

        int CellOf(float x, float z)
        {
            int Axis(float coord) => Math.Max(0, Math.Min(GridSide - 1, (int)((coord + HalfWorld) / Config.cellSize)));
            return Axis(z) * GridSide + Axis(x);
        }

        /// <summary>본부·시설·채굴기가 선 칸. 짓는 중인 자리도 막힌 것으로 본다.</summary>
        bool IsBlocked(int cell)
        {
            int gx = cell % GridSide, gy = cell / GridSide;
            return IsReservedCell(gx, gy) || BuildingAt(gx, gy) != null || MinerAt(gx, gy) != null;
        }

        // 시설이 덮은 자리에 서 있던 메카는 빠져나올 수 있게 막힌 칸끼리는 지나게 둔다
        bool CanWalk(int from, int dir, int to)
        {
            if (solid[to] && !solid[from]) return false;
            int n = BlocksPerSide;
            int Block(int cell) => cell / GridSide / 2 * n + cell % GridSide / 2;
            return Block(from) == Block(to) || TerrainGen.CanStep(Terrain, RampDirs, n, Block(from), dir);
        }

        /// <summary>그 지점으로 보낸다. 시설은 돌아가고 언덕은 경사로로만 오르며, 닿을 수 없거나 크게 돌아가야 하면 가장 가까이 닿는 칸까지만 간다.</summary>
        public void OrderMove(Mech m, float x, float z)
        {
            m.attackId = 0;
            m.displaced = false;
            PathTo(m, x, z);
        }

        // 가장 큰 메카 둘이 나란히 서는 간격
        const float FormationGap = 2.6f;
        const int FormationRow = 4;

        /// <summary>대형을 지어 보낸다. 적을 붙잡는 메카가 앞줄, 사거리가 긴 메카일수록 뒷줄에 선다.</summary>
        public void OrderMove(IReadOnlyCollection<Mech> group, float x, float z)
        {
            // 물러설 때도 앞줄이 적과 뒷줄 사이에 서도록, 적이 있으면 가는 쪽이 아니라 적 쪽이 앞이다
            float fx = 0f, fz = 0f, nearest = float.PositiveInfinity;
            foreach (var m in group)
            {
                fx += x - m.x;
                fz += z - m.z;
            }
            foreach (var e in State.enemies)
            {
                float d = Dist(e.x, e.z, x, z);
                if (e.hp <= 0f || d >= nearest) continue;
                nearest = d;
                (fx, fz) = (e.x - x, e.z - z);
            }
            float length = Dist(fx, fz, 0f, 0f);
            (fx, fz) = length > 1e-3f ? (fx / length, fz / length) : (0f, 1f);

            // 줄 안에서는 지금 서 있는 좌우 순서를 지켜 서로 엇갈리지 않게 한다
            float Reach(Mech m) => Config.mechs[(int)m.type].block > 0f ? 0f : Config.mechs[(int)m.type].range;
            var line = new List<Mech>(group);
            line.Sort((a, b) => a.type != b.type ? Reach(a).CompareTo(Reach(b)) : (a.x * fz - a.z * fx).CompareTo(b.x * fz - b.z * fx));
            var rows = new List<List<Mech>>();
            foreach (var m in line)
            {
                if (rows.Count == 0 || rows[^1][0].type != m.type || rows[^1].Count == FormationRow) rows.Add(new List<Mech>());
                rows[^1].Add(m);
            }
            for (int r = 0; r < rows.Count; r++)
                for (int i = 0; i < rows[r].Count; i++)
                {
                    float ahead = ((rows.Count - 1) * 0.5f - r) * FormationGap, right = (i - (rows[r].Count - 1) * 0.5f) * FormationGap;
                    var spot = SpotNear(x, z, fx * ahead + fz * right, fz * ahead - fx * right);
                    OrderMove(rows[r][i], spot.x, spot.z);
                }
        }

        // 자리가 시설 위나 다른 높이면 혼자 멀리 돌아가므로 찍은 지점 쪽으로 당긴다
        (float x, float z) SpotNear(float x, float z, float dx, float dz)
        {
            for (float k = 1f; k > 0.2f; k -= 0.25f)
            {
                float sx = x + dx * k, sz = z + dz * k;
                if (Math.Abs(sx) < HalfWorld && Math.Abs(sz) < HalfWorld && !IsBlocked(CellOf(sx, sz))
                    && Terrain[EntryBlock(sx, sz)] == Terrain[EntryBlock(x, z)]) return (sx, sz);
            }
            return (x, z);
        }

        /// <summary>그 적을 쫓아가 먼저 쏜다. 쫓는 동안에는 사거리 안의 다른 적을 쏜다.</summary>
        public void OrderAttack(Mech m, Enemy e)
        {
            m.attackId = e.id;
            ChaseTo(m, e);
        }

        void ChaseTo(Mech m, Enemy e)
        {
            m.chaseCell = CellOf(e.x, e.z);
            m.displaced = false;
            // 적은 맵 밖에서 들어오므로 메카는 가장자리까지만 마중 나간다
            float lim = HalfWorld - Config.cellSize * 0.5f;
            PathTo(m, Math.Max(-lim, Math.Min(lim, e.x)), Math.Max(-lim, Math.Min(lim, e.z)));
        }

        // 적을 붙잡는 메카는 쏘는 거리가 아니라 붙잡는 거리까지 다가간다
        float ChaseStop(Mech m)
        {
            var stats = Config.mechs[(int)m.type];
            return 0.9f * (stats.block > 0f ? stats.block : stats.range);
        }

        void StepMechChase()
        {
            foreach (var m in State.mechs)
            {
                if (m.attackId == 0) continue;
                var e = State.enemies.Find(x => x.id == m.attackId);
                if (e == null)
                {
                    m.attackId = 0;
                    m.path.Clear();
                    m.moving = false;
                    continue;
                }
                if (!m.Active) continue;
                float d = Dist(m.x, m.z, e.x, e.z);
                if (d <= ChaseStop(m))
                {
                    m.chaseCell = -1;
                    m.path.Clear();
                    m.moving = false;
                    continue;
                }
                // 멈춘 뒤에는 사거리를 벗어날 때만 다시 쫓아, 밀려났다 다가가기를 되풀이하지 않게 한다
                if (!m.moving && d <= Config.mechs[(int)m.type].range) continue;
                int cell = CellOf(e.x, e.z);
                if (cell != m.chaseCell || (!m.moving && cell == CellOf(m.x, m.z))) ChaseTo(m, e);
            }
        }

        int[] pathPrev, pathDepth;
        bool[] solid;
        readonly Stack<int> pathNear = new Stack<int>(), pathFar = new Stack<int>();

        void MarkSolid()
        {
            int n = GridSide, c = Config.cellsPerRegion;
            solid ??= new bool[n * n];
            Array.Clear(solid, 0, solid.Length);
            void Mark(int gx, int gy, int w, int h)
            {
                for (int y = gy; y < gy + h; y++)
                    for (int x = gx; x < gx + w; x++) solid[y * n + x] = true;
            }
            var start = State.regions[State.startRegion];
            if (!State.hqLost) Mark(start.x * c + (c - HqSize) / 2, start.y * c + (c - HqSize) / 2, HqSize, HqSize);
            foreach (var b in State.buildings) Mark(b.gx, b.gy, SizeOf(b.type).w, SizeOf(b.type).h);
            foreach (var m in State.miners) Mark(m.gx, m.gy, MinerSize, MinerSize);
        }

        // A*. 한 칸 옮길 때 (걸은 칸 + 남은 칸)은 그대로거나 2만 늘어서, 우선순위 큐 대신 두 묶음을 번갈아 쓴다
        void PathTo(Mech m, float x, float z)
        {
            int n = GridSide, from = CellOf(m.x, m.z), goal = CellOf(x, z);
            int Gap(int i) => Math.Abs(i % n - goal % n) + Math.Abs(i / n - goal / n);
            // 긴 능선 위를 찍으면 맵을 한 바퀴 돌 수 있어서 직선 거리의 몇 배까지만 찾는다
            int limit = Gap(from) * 3 + 16;
            MarkSolid();
            var prev = pathPrev ??= new int[n * n];
            var depth = pathDepth ??= new int[n * n];
            Array.Fill(prev, -1);
            prev[from] = from;
            depth[from] = 0;
            var (near, far) = (pathNear, pathFar);
            near.Clear();
            far.Clear();
            near.Push(from);
            int best = -1;
            while (near.Count > 0 || far.Count > 0)
            {
                if (near.Count == 0) (near, far) = (far, near);
                int i = near.Pop(), gap = Gap(i);
                if (!solid[i] && (best < 0 || gap < Gap(best) || (gap == Gap(best) && depth[i] < depth[best]))) best = i;
                if (best == goal) break;
                if (depth[i] >= limit) continue;
                for (int d = 0; d < 4; d++)
                {
                    int j = TerrainGen.Neighbor(i, d, n);
                    if (j < 0 || (prev[j] >= 0 && depth[j] <= depth[i] + 1) || !CanWalk(i, d, j)) continue;
                    prev[j] = i;
                    depth[j] = depth[i] + 1;
                    (Gap(j) < gap ? near : far).Push(j);
                }
            }
            if (best < 0) best = from;
            m.path.Clear();
            for (int i = best; i != from; i = prev[i]) m.path.Add(i);
            m.path.Reverse();
            (m.tx, m.tz) = best == goal ? KeepClear(m, goal, x, z) : CellCenter(best);
            m.moving = true;
        }

        // 시설 바로 옆 칸에서는 몸통이 시설에 박히지 않을 만큼 떨어져 선다
        (float x, float z) KeepClear(Mech m, int cell, float x, float z)
        {
            var c = CellCenter(cell);
            float room = Config.cellSize * 0.5f - Config.mechs[(int)m.type].radius;
            for (int d = 0; d < 4; d++)
            {
                int next = TerrainGen.Neighbor(cell, d, GridSide);
                if (next < 0 || !IsBlocked(next)) continue;
                float over = (x - c.x) * Dirs.X[d] + (z - c.z) * Dirs.Z[d] - room;
                if (over <= 0f) continue;
                x -= over * Dirs.X[d];
                z -= over * Dirs.Z[d];
            }
            return (x, z);
        }

        public Enemy TargetOf(Mech m)
        {
            if (!m.Active) return null;
            float range = Config.mechs[(int)m.type].range;
            if (m.attackId != 0)
            {
                var ordered = State.enemies.Find(e => e.id == m.attackId);
                if (ordered != null && ordered.hp > 0f && Dist(ordered.x, ordered.z, m.x, m.z) <= range) return ordered;
            }
            Enemy best = null;
            float bestD = 0f;
            foreach (var e in State.enemies)
            {
                if (e.hp <= 0f) continue;
                float d = Dist(e.x, e.z, m.x, m.z);
                if (d > range) continue;
                if (best == null || d < bestD - 1e-4f || (Math.Abs(d - bestD) <= 1e-4f && e.id < best.id))
                {
                    best = e;
                    bestD = d;
                }
            }
            return best;
        }

        void StepMechAttack(float dt)
        {
            foreach (var m in State.mechs)
            {
                var target = TargetOf(m);
                if (target == null) continue;
                var stats = Config.mechs[(int)m.type];
                float damage = stats.dps * BonusOf(Research.Mech) * dt;
                if (stats.splash <= 0f)
                {
                    target.hp -= damage;
                    continue;
                }
                foreach (var e in State.enemies)
                    if (Dist(e.x, e.z, target.x, target.z) <= stats.splash) e.hp -= damage;
            }
        }

        // 칸 중심을 하나씩 지나 마지막에 명령 지점으로 간다
        void StepMechMovement(float dt)
        {
            foreach (var m in State.mechs)
            {
                if (!m.Active) continue;
                // 걷는 사이 길목에, 또는 서 있는 자리에 시설이 들어서면 길을 다시 찾는다
                bool inside = IsBlocked(CellOf(m.x, m.z));
                if (m.moving && !inside && m.path.Count > 0 && IsBlocked(m.path[0])) PathTo(m, m.tx, m.tz);
                else if (!m.moving && inside) PathTo(m, m.x, m.z);
                if (!m.moving) continue;
                float step = Config.mechs[(int)m.type].speed * dt;
                while (step > 0f)
                {
                    if (GoesStraight(m)) m.path.RemoveAt(0);
                    bool waypoint = m.path.Count > 0;
                    var (tx, tz) = waypoint ? CellCenter(m.path[0]) : (m.tx, m.tz);
                    float remaining = Dist(m.x, m.z, tx, tz);
                    if (remaining > step)
                    {
                        m.x += (tx - m.x) / remaining * step;
                        m.z += (tz - m.z) / remaining * step;
                        break;
                    }
                    m.x = tx;
                    m.z = tz;
                    step -= remaining;
                    if (waypoint) m.path.RemoveAt(0);
                    else
                    {
                        m.moving = false;
                        m.displaced = false;
                        break;
                    }
                }
            }
        }

        // 곧은 길에서도 칸 가운데를 꼭 밟으면 비켜 선 메카들이 칸마다 다시 겹친다. 꺾는 칸은 모서리를 스치지 않게 가운데를 지난다
        bool GoesStraight(Mech m)
        {
            if (m.path.Count < 2 || CellOf(m.x, m.z) != m.path[0]) return false;
            var a = CellCenter(m.path[0]);
            var b = CellCenter(m.path[1]);
            float dx = b.x - a.x, dz = b.z - a.z;
            return (a.x - m.x) * dx + (a.z - m.z) * dz >= Math.Abs((a.x - m.x) * dz - (a.z - m.z) * dx);
        }

        // 걷는 메카는 걸음보다 느리게 옆으로만 비킨다. 앞을 막거나 더 세게 밀면 목적지에 영영 도착하지 못한다
        void Sidestep(Mech m, float dt)
        {
            var (ux, uz) = Heading(m);
            float side = 0f;
            foreach (var o in State.mechs)
            {
                if (o == m || o.hp <= 0f) continue;
                float dx = o.x - m.x, dz = o.z - m.z;
                float ahead = dx * ux + dz * uz, right = dx * uz - dz * ux;
                float gap = Config.mechs[(int)m.type].radius + Config.mechs[(int)o.type].radius;
                float overlap = gap - Math.Abs(right);
                var (vx, vz) = o.moving ? Heading(o) : (0f, 0f);
                bool together = ux * vx + uz * vz > 0.5f;
                // 마주 오거나 서 있는 메카는 닿기 전부터 비킨다
                if (overlap <= 0f || ahead <= -gap || ahead >= (together ? gap : gap + 1.5f)) continue;
                // 내가 멈출 자리 너머에 선 메카는 비킬 필요가 없다
                if (m.path.Count == 0 && ahead >= gap + Dist(m.x, m.z, m.tx, m.tz)) continue;
                float away = Math.Abs(right) > 0.05f ? -Math.Sign(right) : together && m.id > o.id ? -1f : 1f;
                side += away * Math.Min(1f, overlap * 2f);
                // 제자리로 돌아가는 메카까지 남을 밀면 서로 밀어내기가 끝나지 않는다
                if (o.moving || m.displaced) continue;
                // 공격 명령을 받은 메카의 자리는 StepMechChase가 정한다
                if (!o.displaced && o.Active && o.attackId == 0) (o.displaced, o.tx, o.tz) = (true, o.x, o.z);
                Push(o, -away * uz, away * ux, overlap, dt);
            }
            float step = Math.Max(-1f, Math.Min(1f, side)) * 0.6f * Config.mechs[(int)m.type].speed * dt;
            // 칸을 벗어나면 다음 칸까지 곧게 갈 때 시설이나 절벽을 스칠 수 있다
            if (step != 0f && CellOf(m.x + uz * step, m.z - ux * step) == CellOf(m.x, m.z))
                Push(m, Math.Sign(step) * uz, -Math.Sign(step) * ux, Math.Abs(step), dt);
        }

        (float x, float z) Heading(Mech m)
        {
            var (tx, tz) = m.path.Count > 0 ? CellCenter(m.path[0]) : (m.tx, m.tz);
            float d = Dist(m.x, m.z, tx, tz);
            return d > 1e-3f ? ((tx - m.x) / d, (tz - m.z) / d) : (0f, 0f);
        }

        void StepMechSeparation(float dt)
        {
            foreach (var m in State.mechs)
                if (m.moving && m.Active) Sidestep(m, dt);
            foreach (var m in State.mechs)
                if (m.displaced && !m.moving && !State.mechs.Exists(o => o.moving && !o.displaced && Dist(o.x, o.z, m.x, m.z) < 5f)) PathTo(m, m.tx, m.tz);
            for (int i = 0; i < State.mechs.Count; i++)
                for (int j = i + 1; j < State.mechs.Count; j++)
                {
                    Mech a = State.mechs[i], b = State.mechs[j];
                    if (a.moving || b.moving) continue;
                    float d = Dist(a.x, a.z, b.x, b.z);
                    float overlap = Config.mechs[(int)a.type].radius + Config.mechs[(int)b.type].radius - d;
                    if (overlap <= 1e-3f) continue;
                    float dx = d > 1e-3f ? (b.x - a.x) / d : 1f, dz = d > 1e-3f ? (b.z - a.z) / d : 0f;
                    Push(a, -dx, -dz, overlap * 0.5f, dt);
                    Push(b, dx, dz, overlap * 0.5f, dt);
                }
        }

        void Push(Mech m, float dx, float dz, float amount, float dt)
        {
            if (!m.Active) return;
            amount = Math.Min(amount, Config.mechs[(int)m.type].speed * dt);
            float x = m.x + dx * amount, z = m.z + dz * amount;
            float r = Config.mechs[(int)m.type].radius;
            if (!CanShift(m.x, m.z, x, z) || IsBlocked(CellOf(x + dx * r, z + dz * r))) return;
            m.x = x;
            m.z = z;
        }

        // 밀려서 절벽을 넘거나 시설 안으로 들어가지 않게 한다
        bool CanShift(float x, float z, float toX, float toZ)
        {
            if (Math.Abs(toX) >= HalfWorld || Math.Abs(toZ) >= HalfWorld) return false;
            int cell = CellOf(toX, toZ);
            if (cell != CellOf(x, z) && IsBlocked(cell)) return false;
            int from = EntryBlock(x, z), to = EntryBlock(toX, toZ);
            if (from == to) return true;
            for (int d = 0; d < 4; d++)
                if (TerrainGen.Neighbor(from, d, BlocksPerSide) == to) return TerrainGen.CanStep(Terrain, RampDirs, BlocksPerSide, from, d);
            return false;
        }

        /// <summary>적이 닿아 공격하는 메카. 붙잡는 메카(block)면 적은 그 자리에 멈춘다.</summary>
        public Mech ContactOf(Enemy e, out bool blocked)
        {
            blocked = false;
            Mech touch = null;
            foreach (var m in State.mechs)
            {
                if (m.hp <= 0f) continue;
                float d = Dist(e.x, e.z, m.x, m.z);
                float block = Config.mechs[(int)m.type].block;
                if (block > 0f && d <= block)
                {
                    blocked = true;
                    return m;
                }
                if (touch == null && d <= Config.monsterRange[(int)e.type]) touch = m;
            }
            return touch;
        }

        /// <summary>화면에 보이는 이름. 프리팹과 스펙 에셋은 MechType 이름을 그대로 쓴다.</summary>
        public static string NameOf(MechType type) => type switch
        {
            MechType.Bastion => "가디언",
            MechType.Cinder => "인페르노",
            _ => "레인저"
        };

        void StepMechLosses()
        {
            for (int i = State.mechs.Count - 1; i >= 0; i--)
            {
                var m = State.mechs[i];
                if (m.hp > 0f) continue;
                State.mechs.RemoveAt(i);
                Notices.Add($"{NameOf(m.type)} 파괴 — 작업 로봇 {Config.mechs[(int)m.type].crew}기 손실");
            }
        }
    }
}
