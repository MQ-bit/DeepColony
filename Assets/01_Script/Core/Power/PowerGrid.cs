using System;
using System.Collections.Generic;
using static DeepColony.Core.ColonyMap;

namespace DeepColony.Core
{
    // 전력의 생산과 사용, 전력 영역. 본부와 추가 본부(첫 본부를 잃으면 남은 태양광도)에서 시작하고, 원 안에 완전히 들어간 태양광·저장소·중계기가 다시 원을 펼친다
    public class PowerGrid
    {
        readonly GameConfig config;
        readonly GameState state;
        readonly ColonyMap map;
        readonly Crew crew;
        readonly DayCycle day;
        readonly ResearchLab lab;
        readonly Queue<Building> spreading = new Queue<Building>();
        int linkedLayout;

        internal PowerGrid(GameConfig config, GameState state, ColonyMap map, Crew crew, DayCycle day, ResearchLab lab)
        {
            this.config = config;
            this.state = state;
            this.map = map;
            this.crew = crew;
            this.day = day;
            this.lab = lab;
        }

        public int SolarOf(Building b) => b.type == BuildingType.Solar && b.Active ? SolarPower(b.level, day.IsNight) : 0;

        public int SolarPower(int level, bool night)
        {
            var sun = config.Of(BuildingType.Solar);
            return (int)Math.Round((night ? sun.solarNight : sun.solarDay) * level * lab.BonusOf(Research.Solar), MidpointRounding.AwayFromZero);
        }

        /// <summary>본부 여유 전력과 태양광. 저장소 방전은 뺀다.</summary>
        public int GeneratedPower
        {
            get
            {
                int s = (state.CountOf(BuildingType.Hq, true) + (state.hqLost ? 0 : 1)) * config.hq.power;
                foreach (var b in state.buildings) s += SolarOf(b);
                return s;
            }
        }

        public float BatteryCapacity => config.Of(BuildingType.Battery).batteryCapacity * state.CountOf(BuildingType.Battery, true);

        /// <summary>저장소에 전력이 남아 있으면 부족분을 이만큼까지 메운다.</summary>
        public int BatteryOutput => state.stored > 1e-3f ? config.Of(BuildingType.Battery).batteryOutput * state.CountOf(BuildingType.Battery, true) : 0;

        public int PowerSupply => GeneratedPower + BatteryOutput;

        // 저장소가 바닥났다가 조금 차자마자 다시 켜면 켜졌다 꺼졌다를 되풀이하므로 4분의 1은 찰 때까지 기다린다
        int RestartSupply => GeneratedPower + (state.stored >= 0.25f * BatteryCapacity ? BatteryOutput : 0);

        int CrewPowerOf(int running) => Math.Max(0, running - config.freeCrew) * config.crewPower;

        // 건설하는 로봇은 본부가 충전한다. 전력이 꽉 차도 태양광을 지을 수 있어야 한다
        public int PowerUsed => DevicePower + CrewPowerOf(crew.CrewUsed + crew.IdleCrew);

        /// <summary>돌 캐는 로봇을 모두 멈췄을 때의 사용량. 그 로봇들은 남는 전력만 쓰므로 무엇을 켤 수 있는지는 이 값으로 정한다.</summary>
        public int PowerCommitted(int moreCrew = 0) => DevicePower + CrewPowerOf(Math.Min(state.crew, crew.CrewUsed + moreCrew));

        int DevicePower
        {
            get
            {
                int u = 0;
                foreach (var m in state.miners) if (m.Active) u += PowerOf(m);
                foreach (var b in state.buildings) if (b.Active) u += PowerOf(b);
                foreach (var m in state.mechs) if (m.Active) u += PowerOf(m);
                return u;
            }
        }

        public int PowerOf(Miner m) =>
            config.miner.power + (m.level - 1) * config.miner.upgradePower;

        public int PowerOf(Building b) => PowerOf(b.type) + (b.level - 1) * config.Of(b.type).upgradePower;

        public int PowerOf(BuildingType t) => config.Of(t).power;

        public int PowerOf(Mech m) => config.mechs[(int)m.type].power;

        // 전력을 쓰지 않는 시설은 완공되면 항상 켜져 있고 끌 수 없다. 레이저포는 끄면 남는 전력이 저장소로 간다
        public bool IsPassive(BuildingType t) => PowerOf(t) == 0 && t != BuildingType.Laser;

        public float PowerRangeOf(BuildingType t) => config.Of(t).powerRange;

        // 강화하는 동안 원이 사라지면 그 너머가 모두 꺼지므로 한 번 지은 것은 계속 잇는다
        bool Spreads(Building b) => PowerRangeOf(b.type) > 0f && (b.Built || b.level > 1);

        // 이어진 곳이 없어도 스스로 전력을 내는 것
        bool IsPowerRoot(Building b) => Spreads(b) && IsPowerRoot(b.type);

        public bool IsPowerRoot(BuildingType t) => t == BuildingType.Hq || (state.hqLost && t == BuildingType.Solar);

        public bool SendsPower(Building b) => b.linked && Spreads(b);

        /// <summary>전력이 닿는 원들.</summary>
        public IEnumerable<(float x, float z, float range)> PowerAreas()
        {
            var hq = map.HqPos;
            if (!state.hqLost) yield return (hq.x, hq.z, config.hq.powerRange);
            foreach (var b in state.buildings)
            {
                if (!SendsPower(b)) continue;
                var c = map.BuildingCenter(b);
                yield return (c.x, c.z, PowerRangeOf(b.type));
            }
        }

        /// <summary>본부에서 뻗는 연결. from이 null이면 본부다. 이미 이어진 것 가운데 가장 가까운 것에 붙인다.</summary>
        public List<(Building from, Building to)> PowerLinks()
        {
            var links = new List<(Building from, Building to)>();
            var joined = new List<Building>();
            if (!state.hqLost) joined.Add(null);
            var rest = state.buildings.FindAll(SendsPower);
            // 남은 건물마다, 이어진 것 가운데 가장 가까운 것까지의 거리와 그것의 joined 순번
            var near = new float[rest.Count];
            var via = new int[rest.Count];
            Array.Fill(near, float.MaxValue);
            for (int k = 0; ; k++)
            {
                if (k == joined.Count)
                {
                    int root = rest.FindIndex(b => b != null && IsPowerRoot(b));
                    if (root < 0) return links;
                    joined.Add(rest[root]);
                    rest[root] = null;
                }
                var a = joined[k];
                var p = a == null ? map.HqPos : map.BuildingCenter(a);
                float range = a == null ? config.hq.powerRange : PowerRangeOf(a.type);
                int next = -1;
                for (int i = 0; i < rest.Count; i++)
                {
                    var b = rest[i];
                    if (b == null) continue;
                    var c = map.BuildingCenter(b);
                    var size = SizeOf(b.type);
                    float d = Math.Abs(c.x - p.x) + Math.Abs(c.z - p.z);
                    if (d < near[i] && map.Covers(p.x, p.z, range, b.gx, b.gy, size.w, size.h)) (near[i], via[i]) = (d, k);
                    if (near[i] < float.MaxValue && (next < 0 || near[i] < near[next] || near[i] == near[next] && via[i] < via[next])) next = i;
                }
                if (next < 0) continue;
                links.Add((joined[via[next]], rest[next]));
                joined.Add(rest[next]);
                rest[next] = null;
            }
        }

        public bool HasPowerAt(int gx, int gy, int w, int h)
        {
            foreach (var a in PowerAreas()) if (map.Covers(a.x, a.z, a.range, gx, gy, w, h)) return true;
            return false;
        }

        /// <summary>그 자리에 지으면 전력이 이어지는지. type이 null이면 채굴기다.</summary>
        public bool WouldLink(int gx, int gy, BuildingType? type)
        {
            if (type is BuildingType root && IsPowerRoot(root)) return true;
            var (w, h) = type is BuildingType t ? SizeOf(t) : (MinerSize, MinerSize);
            return HasPowerAt(gx, gy, w, h);
        }

        /// <summary>그 자리에 지은 뒤 남는 전력. 음수면 그만큼 모자라 멈춘 채로 완공된다. type이 null이면 채굴기다.</summary>
        public int LeftAfterBuilding(int gx, int gy, BuildingType? type)
        {
            if (!(type is BuildingType t)) return PowerSupply - PowerCommitted(1) - config.miner.power;
            int gain = !WouldLink(gx, gy, t) ? 0 : t == BuildingType.Solar ? SolarPower(1, day.IsNight) : t == BuildingType.Hq ? config.hq.power : 0;
            return PowerSupply + gain - PowerCommitted() - PowerOf(t);
        }

        /// <summary>꺼져 있는 이것까지 켜면 남는 전력. 음수면 그만큼 모자란다. 채굴기에는 엔지니어 한 기의 몫도 든다.</summary>
        public int LeftWith(Miner m) => PowerSupply - PowerCommitted(1) - PowerOf(m);
        public int LeftWith(Building b) => PowerSupply - PowerCommitted() - PowerOf(b);

        // 매 틱 부르지만 원과 시설을 모두 견주는 일이라, 배치나 전력을 퍼뜨리는 시설과 거리가 달라졌을 때만 다시 잇는다
        internal void LinkPower()
        {
            int layout = (map.LayoutVersion * 31 + (state.hqLost ? 1 : 0)) * 31 + config.hq.powerRange.GetHashCode();
            foreach (var b in state.buildings)
                if (Spreads(b)) layout = (layout * 31 + b.id) * 31 + PowerRangeOf(b.type).GetHashCode();
            if (layout == linkedLayout) return;
            linkedLayout = layout;
            foreach (var b in state.buildings)
            {
                b.linked = IsPowerRoot(b);
                if (b.linked) spreading.Enqueue(b);
            }
            foreach (var m in state.miners) m.linked = false;
            var hq = map.HqPos;
            if (!state.hqLost) LinkAround(hq.x, hq.z, config.hq.powerRange);
            while (spreading.Count > 0)
            {
                var b = spreading.Dequeue();
                var c = map.BuildingCenter(b);
                LinkAround(c.x, c.z, PowerRangeOf(b.type));
            }
        }

        void LinkAround(float x, float z, float range)
        {
            foreach (var b in state.buildings)
            {
                if (b.linked) continue;
                var size = SizeOf(b.type);
                if (!map.Covers(x, z, range, b.gx, b.gy, size.w, size.h)) continue;
                b.linked = true;
                if (Spreads(b)) spreading.Enqueue(b);
            }
            foreach (var m in state.miners)
                if (!m.linked) m.linked = map.Covers(x, z, range, m.gx, m.gy, MinerSize, MinerSize);
        }

        // 남는 발전량은 레이저포를 먼저 채운 뒤 저장소에 모으고, 모자라는 만큼 저장소에서 꺼내 쓴다
        internal void StepBattery(float dt)
        {
            float flow = (GeneratedPower - PowerUsed) * dt;
            if (flow > 0f) flow = ChargeLasers(flow);
            state.stored = Math.Max(0f, Math.Min(BatteryCapacity, state.stored + flow));
        }

        // 덜 찬 레이저포에 고르게 나누고 남은 전력을 돌려준다
        float ChargeLasers(float flow)
        {
            float full = config.Of(BuildingType.Laser).chargeCapacity;
            var waiting = state.buildings.FindAll(b => b.type == BuildingType.Laser && b.Active && b.charge < full);
            while (flow > 1e-5f && waiting.Count > 0)
            {
                float share = flow / waiting.Count;
                foreach (var b in waiting)
                {
                    float add = Math.Min(share, full - b.charge);
                    b.charge += add;
                    flow -= add;
                }
                waiting.RemoveAll(b => b.charge >= full - 1e-4f);
            }
            return Math.Max(0f, flow);
        }

        // 모자라면 끄고, 여유가 생기면 부족해서 꺼졌던 것을 시설·채굴기 순서로 다시 켠다
        internal void EnforcePower()
        {
            // 전력이 새로 닿은 채굴기는 로봇 수를 묻지 않고 켜지므로, 건설하러 간 로봇까지 세어 넘치면 끈다
            while (crew.Spare < 0 && crew.CrewUsed > 0)
            {
                Miner last = null;
                foreach (var m in state.miners) if (m.Active) last = m;
                last.enabled = false;
                last.starved = true;
            }
            while (PowerCommitted() > PowerSupply)
            {
                var m = LowestTierActiveMiner();
                if (m != null) { m.enabled = false; m.starved = true; continue; }
                Mech lastMech = null;
                foreach (var x in state.mechs) if (x.Active && PowerOf(x) > 0) lastMech = x;
                if (lastMech != null) { lastMech.enabled = false; lastMech.starved = true; continue; }
                Building last = null;
                foreach (var b in state.buildings) if (b.Active && PowerOf(b) > 0) last = b;
                if (last == null) break;
                last.enabled = false;
                last.starved = true;
            }
            int supply = RestartSupply;
            foreach (var b in state.buildings)
                if (b.starved && b.Built && !b.enabled && PowerCommitted() + PowerOf(b) <= supply)
                {
                    b.enabled = true;
                    b.starved = false;
                }
            foreach (var x in state.mechs)
                if (x.starved && !x.enabled && x.hp > 0f && PowerCommitted() + PowerOf(x) <= supply)
                {
                    x.enabled = true;
                    x.starved = false;
                }
            foreach (var m in state.miners)
                if (m.starved && m.Built && !m.enabled && PowerCommitted(1) + PowerOf(m) <= supply && crew.Spare > 0)
                {
                    m.enabled = true;
                    m.starved = false;
                }
            SettleWorkers();
        }

        // 놀고 있는 로봇은 다른 곳에 쓰고 남은 전력만큼만 움직인다.
        // 움직이던 로봇은 저장소가 바닥날 때까지, 멈춘 로봇은 저장소가 4분의 1 찬 뒤에 움직인다
        internal void SettleWorkers()
        {
            int busy = crew.CrewUsed, idle = Math.Max(0, state.crew - busy - crew.Builders - state.repairs.Count), power = DevicePower;
            int Running(int supply)
            {
                int n = Math.Min(idle, Math.Max(0, config.freeCrew - busy));
                while (n < idle && power + CrewPowerOf(busy + n + 1) <= supply) n++;
                return n;
            }
            state.crewOff = idle - Math.Max(Math.Min(idle - state.crewOff, Running(PowerSupply)), Running(RestartSupply));
        }

        Miner LowestTierActiveMiner()
        {
            Miner best = null;
            foreach (var m in state.miners)
                if (m.Active && (best == null || map.TierOf(m) < map.TierOf(best))) best = m;
            return best;
        }
    }
}
