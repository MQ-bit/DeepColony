using System;
using System.Collections.Generic;
using static DeepColony.Core.ColonyMap;

namespace DeepColony.Core
{
    // 메카의 길찾기와 걷기, 서로 비켜 가기.
    public class MechMovement
    {
        readonly GameConfig config;
        readonly GameState state;
        readonly ColonyMap map;

        internal MechMovement(GameConfig config, GameState state, ColonyMap map)
        {
            this.config = config;
            this.state = state;
            this.map = map;
        }

        int[] pathPrev, pathDepth;
        bool[] solid, wall;
        readonly Stack<int> pathNear = new Stack<int>(), pathFar = new Stack<int>();

        void MarkSolid()
        {
            int n = map.GridSide, c = config.cellsPerRegion;
            solid ??= new bool[n * n];
            wall ??= new bool[n * n];
            Array.Clear(solid, 0, solid.Length);
            Array.Clear(wall, 0, wall.Length);
            void Mark(int gx, int gy, int w, int h, bool hq = false)
            {
                for (int y = gy; y < gy + h; y++)
                    for (int x = gx; x < gx + w; x++) (solid[y * n + x], wall[y * n + x]) = (true, hq);
            }
            var start = state.regions[state.startRegion];
            if (!state.hqLost) Mark(start.x * c + (c - HqSize) / 2, start.y * c + (c - HqSize) / 2, HqSize, HqSize, true);
            foreach (var b in state.buildings) Mark(b.gx, b.gy, SizeOf(b.type).w, SizeOf(b.type).h, b.type == BuildingType.Hq);
            foreach (var m in state.miners) Mark(m.gx, m.gy, MinerSize, MinerSize);
        }

        // 시설은 지나가고 본부만 돌아간다. 시설에 둘러싸인 메카가 갇히지 않게 하려는 것이다.
        // 본부가 덮은 자리에 서 있던 메카는 빠져나올 수 있게 본부 칸끼리는 지나게 둔다
        bool CanWalk(int from, int dir, int to)
        {
            if (wall[to] && !wall[from]) return false;
            int n = map.BlocksPerSide;
            int Block(int cell) => cell / map.GridSide / 2 * n + cell % map.GridSide / 2;
            return Block(from) == Block(to) || TerrainGen.CanStep(map.Terrain, map.RampDirs, n, Block(from), dir);
        }

        // A*. 한 칸 옮길 때 (걸은 칸 + 남은 칸)은 그대로거나 2만 늘어서, 우선순위 큐 대신 두 묶음을 번갈아 쓴다
        internal void PathTo(Mech m, float x, float z)
        {
            int n = map.GridSide, from = map.CellOf(m.x, m.z), goal = map.CellOf(x, z);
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
            (m.tx, m.tz) = best == goal ? KeepClear(m, goal, x, z) : map.CellCenter(best);
            m.moving = true;
        }

        // 시설 바로 옆 칸에서는 몸통이 시설에 박히지 않을 만큼 떨어져 선다
        (float x, float z) KeepClear(Mech m, int cell, float x, float z)
        {
            var c = map.CellCenter(cell);
            float room = config.cellSize * 0.5f - config.mechs[(int)m.type].radius;
            for (int d = 0; d < 4; d++)
            {
                int next = TerrainGen.Neighbor(cell, d, map.GridSide);
                if (next < 0 || !map.IsBlocked(next)) continue;
                float over = (x - c.x) * Dirs.X[d] + (z - c.z) * Dirs.Z[d] - room;
                if (over <= 0f) continue;
                x -= over * Dirs.X[d];
                z -= over * Dirs.Z[d];
            }
            return (x, z);
        }

        // 칸 중심을 하나씩 지나 마지막에 명령 지점으로 간다
        internal void StepMechMovement(float dt)
        {
            foreach (var m in state.mechs)
            {
                if (!m.Active) continue;
                // 걷는 사이 멈출 자리에 시설이, 길목에 본부가 들어서면 길을 다시 찾는다. 시설 안에서 멈추면 밖으로 나간다
                int here = map.CellOf(m.x, m.z);
                if (!m.moving ? map.IsBlocked(here) : map.IsBlocked(map.CellOf(m.tx, m.tz)) || (m.path.Count > 0 && map.IsWall(m.path[0]) && !map.IsWall(here)))
                    PathTo(m, m.moving ? m.tx : m.x, m.moving ? m.tz : m.z);
                if (!m.moving) continue;
                float step = config.mechs[(int)m.type].speed * dt;
                while (step > 0f)
                {
                    if (GoesStraight(m)) m.path.RemoveAt(0);
                    bool waypoint = m.path.Count > 0;
                    var (tx, tz) = waypoint ? map.CellCenter(m.path[0]) : (m.tx, m.tz);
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
            if (m.path.Count < 2 || map.CellOf(m.x, m.z) != m.path[0]) return false;
            var a = map.CellCenter(m.path[0]);
            var b = map.CellCenter(m.path[1]);
            float dx = b.x - a.x, dz = b.z - a.z;
            return (a.x - m.x) * dx + (a.z - m.z) * dz >= Math.Abs((a.x - m.x) * dz - (a.z - m.z) * dx);
        }

        // 걷는 메카는 걸음보다 느리게 옆으로만 비킨다. 앞을 막거나 더 세게 밀면 목적지에 영영 도착하지 못한다
        void Sidestep(Mech m, float dt)
        {
            var (ux, uz) = Heading(m);
            float side = 0f;
            foreach (var o in state.mechs)
            {
                if (o == m || o.hp <= 0f) continue;
                float dx = o.x - m.x, dz = o.z - m.z;
                float ahead = dx * ux + dz * uz, right = dx * uz - dz * ux;
                float gap = config.mechs[(int)m.type].radius + config.mechs[(int)o.type].radius;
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
            float step = Math.Max(-1f, Math.Min(1f, side)) * 0.6f * config.mechs[(int)m.type].speed * dt;
            // 칸을 벗어나면 다음 칸까지 곧게 갈 때 시설이나 절벽을 스칠 수 있다
            if (step != 0f && map.CellOf(m.x + uz * step, m.z - ux * step) == map.CellOf(m.x, m.z))
                Push(m, Math.Sign(step) * uz, -Math.Sign(step) * ux, Math.Abs(step), dt);
        }

        (float x, float z) Heading(Mech m)
        {
            var (tx, tz) = m.path.Count > 0 ? map.CellCenter(m.path[0]) : (m.tx, m.tz);
            float d = Dist(m.x, m.z, tx, tz);
            return d > 1e-3f ? ((tx - m.x) / d, (tz - m.z) / d) : (0f, 0f);
        }

        internal void StepMechSeparation(float dt)
        {
            foreach (var m in state.mechs)
                if (m.moving && m.Active) Sidestep(m, dt);
            foreach (var m in state.mechs)
                if (m.displaced && !m.moving && !state.mechs.Exists(o => o.moving && !o.displaced && Dist(o.x, o.z, m.x, m.z) < 5f)) PathTo(m, m.tx, m.tz);
            for (int i = 0; i < state.mechs.Count; i++)
                for (int j = i + 1; j < state.mechs.Count; j++)
                {
                    Mech a = state.mechs[i], b = state.mechs[j];
                    if (a.moving || b.moving) continue;
                    float d = Dist(a.x, a.z, b.x, b.z);
                    float overlap = config.mechs[(int)a.type].radius + config.mechs[(int)b.type].radius - d;
                    if (overlap <= 1e-3f) continue;
                    float dx = d > 1e-3f ? (b.x - a.x) / d : 1f, dz = d > 1e-3f ? (b.z - a.z) / d : 0f;
                    // 한 줄로 선 메카들은 줄 방향으로만 밀려 가운데가 풀리지 않는다. 짝마다 조금 비스듬히 밀어 줄을 흩는다
                    float tilt = (a.id + b.id) % 2 == 0 ? 0.3f : -0.3f;
                    (dx, dz) = (dx - tilt * dz, dz + tilt * dx);
                    // 둘 다 시설에 막히는 좁은 통로에서는 통로를 따라 비킨다
                    if (Push(a, -dx, -dz, overlap * 0.5f, dt) | Push(b, dx, dz, overlap * 0.5f, dt)) continue;
                    Push(a, dz, -dx, overlap * 0.5f, dt);
                    Push(b, -dz, dx, overlap * 0.5f, dt);
                }
        }

        bool Push(Mech m, float dx, float dz, float amount, float dt)
        {
            if (!m.Active) return false;
            amount = Math.Min(amount, config.mechs[(int)m.type].speed * dt);
            float x = m.x + dx * amount, z = m.z + dz * amount;
            float r = config.mechs[(int)m.type].radius;
            if (!CanShift(m.x, m.z, x, z) || map.IsBlocked(map.CellOf(x + dx * r, z + dz * r))) return false;
            m.x = x;
            m.z = z;
            return true;
        }

        // 밀려서 절벽을 넘거나 시설 안으로 들어가지 않게 한다
        bool CanShift(float x, float z, float toX, float toZ)
        {
            if (Math.Abs(toX) >= map.HalfWorld || Math.Abs(toZ) >= map.HalfWorld) return false;
            int cell = map.CellOf(toX, toZ);
            if (cell != map.CellOf(x, z) && map.IsBlocked(cell)) return false;
            int from = map.EntryBlock(x, z), to = map.EntryBlock(toX, toZ);
            if (from == to) return true;
            for (int d = 0; d < 4; d++)
                if (TerrainGen.Neighbor(from, d, map.BlocksPerSide) == to) return TerrainGen.CanStep(map.Terrain, map.RampDirs, map.BlocksPerSide, from, d);
            return false;
        }
    }
}
