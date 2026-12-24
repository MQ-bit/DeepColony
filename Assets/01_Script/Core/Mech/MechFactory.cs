using System;
using System.Collections.Generic;
using static DeepColony.Core.ColonyMap;

namespace DeepColony.Core
{
    // 메카 생산, 수리, 해체. 인원은 생산을 걸 때 메카로 넘어가며, 파괴되면 돌아오지 않는다.
    public class MechFactory
    {
        readonly GameConfig config;
        readonly GameState state;
        readonly List<Notice> notices;
        readonly ColonyMap map;
        readonly Crew crew;
        readonly PowerGrid power;
        readonly ResearchLab lab;

        internal MechFactory(GameConfig config, GameState state, List<Notice> notices, ColonyMap map, Crew crew, PowerGrid power, ResearchLab lab)
        {
            this.config = config;
            this.state = state;
            this.notices = notices;
            this.map = map;
            this.crew = crew;
            this.power = power;
            this.lab = lab;
        }

        public static BuildingType ProducerOf(MechType t) => BuildingType.RepairBay;

        // 남·북·서·동 순으로 비어 있고 같은 높이인 바로 옆 칸에서 나온다. 빈 칸이 없으면 시설이 선 칸에서 나와 걸어 나간다.
        // 여러 기가 겹치지 않게 id로 벽을 따라 벌려 세운다
        (float x, float z) RallyOf(Building b, int id)
        {
            var size = SizeOf(b.type);
            int n = map.BlocksPerSide, level = map.Terrain[b.gy / 2 * n + b.gx / 2];
            int mx = b.gx + size.w / 2, my = b.gy + size.h / 2;
            var sides = new[] { (mx, b.gy - 1), (mx, b.gy + size.h), (b.gx - 1, my), (b.gx + size.w, my) };
            int Side(bool free) => Array.FindIndex(sides, c => map.InGrid(c.Item1, c.Item2) && map.Terrain[c.Item2 / 2 * n + c.Item1 / 2] == level
                && !(free ? map.IsBlocked(c.Item2 * map.GridSide + c.Item1) : map.IsWall(c.Item2 * map.GridSide + c.Item1)));
            int side = Side(true);
            if (side < 0) side = Math.Max(0, Side(false));
            var c = map.CellCenter(sides[side].Item1, sides[side].Item2);
            float offset = (id % 3 - 1) * config.cellSize * 0.9f;
            return side < 2 ? (c.x + offset, c.z) : (c.x, c.z + offset);
        }

        public string QueueMech(Building b, MechType t)
        {
            if (state.Over) return "게임이 끝났습니다";
            if (b.type != ProducerOf(t)) return "이 시설에서는 만들 수 없습니다";
            if (!b.Built) return "건설 중입니다";
            if (b.queue.Count >= config.mechQueueMax) return $"대기열은 {config.mechQueueMax}기까지입니다";
            int i = (int)t;
            if (state.ore < config.mechs[i].ore) return $"광물 {Math.Ceiling(config.mechs[i].ore - state.ore)} 부족";
            if (state.crystals < config.mechs[i].crystal) return $"결정 {config.mechs[i].crystal - state.crystals}개 부족";
            // 전력이 모자라 멈춘 로봇도 메카에는 탈 수 있다
            int free = crew.Spare;
            if (free < config.mechs[i].crew) return $"엔지니어 {config.mechs[i].crew - free}기 부족";
            if (crew.CrewTotal > crew.CrewCap) return $"인구 상한 초과 {crew.CrewTotal}/{crew.CrewCap} — 격납고를 지으세요";
            state.ore -= config.mechs[i].ore;
            state.crystals -= config.mechs[i].crystal;
            state.crew -= config.mechs[i].crew;
            power.SettleWorkers();
            b.queue.Add(t);
            return null;
        }

        public void CancelMech(Building b, int index)
        {
            if (index < 0 || index >= b.queue.Count) return;
            int i = (int)b.queue[index];
            state.ore += config.mechs[i].ore;
            state.crystals += config.mechs[i].crystal;
            state.crew += config.mechs[i].crew;
            b.queue.RemoveAt(index);
            if (index == 0) b.produce = 0f;
        }

        /// <summary>가장 가까운 켜진 메카 공장. 없으면 null.</summary>
        public Building NearestBay(Mech m)
        {
            Building best = null;
            float bestD = float.MaxValue;
            foreach (var b in state.buildings)
            {
                if (b.type != BuildingType.RepairBay || !b.Active) continue;
                float d = DistTo(b, m);
                if (d >= bestD) continue;
                bestD = d;
                best = b;
            }
            return best;
        }

        /// <summary>메카가 그 범위 안에 들어와 있는 켜진 메카 공장. 없으면 null.</summary>
        public Building BayFor(Mech m) => NearestBay(m) is Building b && DistTo(b, m) <= config.Of(BuildingType.RepairBay).range ? b : null;

        float DistTo(Building b, Mech m)
        {
            var c = map.BuildingCenter(b);
            return Dist(m.x, m.z, c.x, c.z);
        }

        public float OreRefundOf(Mech m) => (float)Math.Floor(config.mechs[(int)m.type].ore / 2f);

        public int CrystalRefundOf(Mech m) => config.mechs[(int)m.type].crystal / 2;

        internal void Dismantle(Mech m)
        {
            state.mechs.Remove(m);
            state.ore += OreRefundOf(m);
            state.crystals += CrystalRefundOf(m);
            state.crew += config.mechs[(int)m.type].crew;
            power.SettleWorkers();
        }

        internal void StepMechProduction(float dt)
        {
            foreach (var b in state.buildings)
            {
                if (b.queue.Count == 0 || !b.Active) continue;
                b.produce += dt;
                var t = b.queue[0];
                if (b.produce < config.mechs[(int)t].buildTime - 1e-3f) continue;
                b.produce = 0f;
                b.queue.RemoveAt(0);
                int id = state.nextId++;
                var at = RallyOf(b, id);
                float hp = lab.MaxHpOf(t);
                var m = new Mech { id = id, type = t, x = at.x, z = at.z, hp = hp, maxHp = hp };
                state.mechs.Add(m);
                m.enabled = power.PowerCommitted() <= power.PowerSupply;
                m.starved = !m.enabled;
                notices.Add((m.enabled ? new Notice(NoticeKind.Mech, $"{Names.Of(t)} 출격") : new Notice(NoticeKind.Mech, $"{Names.Of(t)} 출격", "전력 부족으로 대기")).At((m.x, m.z)));
            }
            foreach (var m in state.mechs)
            {
                if (m.hp < m.maxHp && BayFor(m) != null) m.hp = Math.Min(m.maxHp, m.hp + config.Of(BuildingType.RepairBay).repairHps * dt);
            }
        }
    }
}
