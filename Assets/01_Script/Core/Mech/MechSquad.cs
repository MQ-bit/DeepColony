using System;
using System.Collections.Generic;
using static DeepColony.Core.ColonyMap;

namespace DeepColony.Core
{
    // 메카에게 내리는 이동·공격·해체 명령과 사격.
    public class MechSquad
    {
        readonly GameConfig config;
        readonly GameState state;
        readonly List<Notice> notices;
        readonly ColonyMap map;
        readonly ResearchLab lab;
        readonly MechMovement movement;
        readonly MechFactory factory;
        readonly Swarm swarm;

        internal MechSquad(GameConfig config, GameState state, List<Notice> notices, ColonyMap map, ResearchLab lab, MechMovement movement, MechFactory factory, Swarm swarm)
        {
            this.config = config;
            this.state = state;
            this.notices = notices;
            this.map = map;
            this.lab = lab;
            this.movement = movement;
            this.factory = factory;
            this.swarm = swarm;
        }

        /// <summary>그 지점으로 보낸다. 시설은 돌아가고 언덕은 경사로로만 오르며, 닿을 수 없거나 크게 돌아가야 하면 가장 가까이 닿는 칸까지만 간다.</summary>
        public void OrderMove(Mech m, float x, float z)
        {
            m.attackId = 0;
            m.guard = 0f;
            m.dismantling = false;
            m.displaced = false;
            movement.PathTo(m, x, z);
        }

        // 가장 큰 메카 둘이 나란히 서는 간격
        internal const float FormationGap = 2.6f;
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
            foreach (var e in state.enemies)
            {
                float d = Dist(e.x, e.z, x, z);
                if (e.hp <= 0f || d >= nearest) continue;
                nearest = d;
                (fx, fz) = (e.x - x, e.z - z);
            }
            float length = Dist(fx, fz, 0f, 0f);
            (fx, fz) = length > 1e-3f ? (fx / length, fz / length) : (0f, 1f);

            // 줄 안에서는 지금 서 있는 좌우 순서를 지켜 서로 엇갈리지 않게 한다
            float Reach(Mech m) => config.mechs[(int)m.type].block > 0f ? 0f : config.mechs[(int)m.type].range;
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
                if (Math.Abs(sx) < map.HalfWorld && Math.Abs(sz) < map.HalfWorld && !map.IsBlocked(map.CellOf(sx, sz))
                    && map.Terrain[map.EntryBlock(sx, sz)] == map.Terrain[map.EntryBlock(x, z)]) return (sx, sz);
            }
            return (x, z);
        }

        /// <summary>그 적을 쫓아가 먼저 쏜다. 쫓는 동안에는 사거리 안의 다른 적을 쏜다.</summary>
        public void OrderAttack(Mech m, Enemy e)
        {
            m.attackId = e.id;
            m.guard = 0f;
            m.dismantling = false;
            ChaseTo(m, e);
        }

        /// <summary>가장 가까운 켜진 메카 공장으로 보내, 범위에 들어서면 해체한다. 다른 명령을 내리면 취소된다.</summary>
        // 어디서나 바로 되면 부서지기 직전에 해체해 인원을 살릴 수 있다
        public string OrderDismantle(Mech m)
        {
            if (state.Over) return "게임이 끝났습니다";
            var bay = factory.NearestBay(m);
            if (bay == null) return "켜진 메카 공장이 없습니다";
            var c = map.BuildingCenter(bay);
            OrderMove(m, c.x, c.z);
            m.dismantling = true;
            return null;
        }

        internal void StepDismantle()
        {
            for (int i = state.mechs.Count - 1; i >= 0; i--)
            {
                var m = state.mechs[i];
                if (!m.dismantling) continue;
                if (factory.BayFor(m) != null) { factory.Dismantle(m); continue; }
                bool open = factory.NearestBay(m) != null;
                if (open && m.moving) continue;
                // 가던 공장이 사라졌으면 다른 공장으로 돌린다. 더 다가갈 길이 없으면 path가 빈다
                if (open && OrderDismantle(m) == null && m.path.Count > 0) continue;
                m.dismantling = m.moving = false;
                m.path.Clear();
                notices.Add(new Notice(NoticeKind.Blocked, $"{Names.Of(m.type)} 해체 취소", open ? "메카 공장까지 길이 없습니다" : "켜진 메카 공장이 없습니다"));
            }
        }

        void ChaseTo(Mech m, Enemy e)
        {
            m.chaseCell = map.CellOf(e.x, e.z);
            m.displaced = false;
            // 적은 맵 밖에서 들어오므로 메카는 가장자리까지만 마중 나간다
            float lim = map.HalfWorld - config.cellSize * 0.5f;
            movement.PathTo(m, Math.Max(-lim, Math.Min(lim, e.x)), Math.Max(-lim, Math.Min(lim, e.z)));
        }

        // 적을 붙잡는 메카는 쏘는 거리가 아니라 붙잡는 거리까지 다가간다
        float ChaseStop(Mech m)
        {
            var stats = config.mechs[(int)m.type];
            return 0.9f * (stats.block > 0f ? stats.block : lab.RangeOf(m.type));
        }

        // 다 모이기 전에는 코앞의 적만 막고, 모이면 기지 둘레까지 나간다
        const float HoldRange = 12f, SortieRange = 24f;
        public const int MinSortie = 1, MaxSortie = 12;

        /// <summary>메카 몇 기가 모이면 함께 출격할지 정한다.</summary>
        public void SetSortieSize(int size) => state.sortieSize = Math.Max(MinSortie, Math.Min(MaxSortie, size));

        /// <summary>출격을 기다리는 메카 수. 직접 명령을 받은 메카와 이미 나간 메카는 세지 않는다.</summary>
        public int Waiting => state.mechs.FindAll(Waits).Count;

        static bool Waits(Mech m) => m.Active && !m.dismantling && (m.guard > 0f ? m.guard < SortieRange : m.attackId == 0 && (!m.moving || m.displaced));

        /// <summary>명령이 없는 메카는 자리 둘레에 들어온 적에게 스스로 나가 싸우고, 끝나면 자리로 돌아온다.</summary>
        internal void StepMechGuard()
        {
            bool sortie = Waiting >= state.sortieSize;
            foreach (var m in state.mechs)
            {
                bool waits = Waits(m);
                if (!waits && (m.guard <= 0f || !m.Active)) continue;
                if (m.guard <= 0f) (m.postX, m.postZ) = m.displaced ? (m.tx, m.tz) : (m.x, m.z);
                float range = waits && !sortie ? HoldRange : SortieRange;
                bool Near(Enemy e) => e.hp > 0f && Dist(e.x, e.z, m.postX, m.postZ) <= range;
                if (m.guard > 0f && m.attackId != 0 && state.enemies.Exists(e => e.id == m.attackId && Near(e))) continue;
                Enemy best = null;
                foreach (var e in state.enemies)
                    if (Near(e) && (best == null || Dist(e.x, e.z, m.x, m.z) < Dist(best.x, best.z, m.x, m.z))) best = e;
                if (best != null)
                {
                    m.guard = range;
                    m.attackId = best.id;
                    ChaseTo(m, best);
                }
                else if (m.guard > 0f && (m.attackId != 0 || !m.moving))
                {
                    m.attackId = 0;
                    m.displaced = false;
                    if (Dist(m.x, m.z, m.postX, m.postZ) <= FormationGap) m.guard = 0f;
                    else movement.PathTo(m, m.postX, m.postZ);
                }
            }
        }

        internal void StepMechChase()
        {
            foreach (var m in state.mechs)
            {
                if (m.attackId == 0) continue;
                var e = state.enemies.Find(x => x.id == m.attackId);
                if (e == null)
                {
                    m.attackId = 0;
                    m.path.Clear();
                    m.moving = false;
                    continue;
                }
                if (!m.Active) continue;
                float d = Dist(m.x, m.z, e.x, e.z);
                // 시설 안에서는 멈추지 않고 적 쪽으로 빠져나온 뒤에 선다
                if (d <= ChaseStop(m) && !(m.moving && map.IsBlocked(map.CellOf(m.x, m.z))))
                {
                    m.chaseCell = -1;
                    m.path.Clear();
                    m.moving = false;
                    continue;
                }
                // 멈춘 뒤에는 사거리를 벗어날 때만 다시 쫓아, 밀려났다 다가가기를 되풀이하지 않게 한다
                if (!m.moving && d <= lab.RangeOf(m.type)) continue;
                int cell = map.CellOf(e.x, e.z);
                if (cell != m.chaseCell || (!m.moving && cell == map.CellOf(m.x, m.z))) ChaseTo(m, e);
            }
        }

        public Enemy TargetOf(Mech m)
        {
            if (!m.Active) return null;
            float range = lab.RangeOf(m.type);
            if (m.attackId != 0)
            {
                var ordered = state.enemies.Find(e => e.id == m.attackId);
                if (ordered != null && ordered.hp > 0f && Dist(ordered.x, ordered.z, m.x, m.z) <= range) return ordered;
            }
            Enemy best = null;
            float bestD = 0f;
            foreach (var e in state.enemies)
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

        internal void StepMechAttack(float dt)
        {
            foreach (var m in state.mechs)
            {
                var target = TargetOf(m);
                if (target == null) continue;
                float damage = lab.DpsOf(m.type) * dt, splash = lab.SplashOf(m.type);
                if (splash <= 0f)
                {
                    target.hp -= damage;
                    continue;
                }
                foreach (var e in state.enemies)
                {
                    if (Dist(e.x, e.z, target.x, target.z) > splash) continue;
                    e.hp -= damage;
                    swarm.HitByBlast(e);
                }
            }
        }

        internal void StepMechLosses()
        {
            for (int i = state.mechs.Count - 1; i >= 0; i--)
            {
                var m = state.mechs[i];
                if (m.hp > 0f) continue;
                state.mechs.RemoveAt(i);
                notices.Add(new Notice(NoticeKind.Loss, $"{Names.Of(m.type)} 파괴", $"잃은 엔지니어 {config.mechs[(int)m.type].crew}기").At((m.x, m.z)));
            }
        }
    }
}
