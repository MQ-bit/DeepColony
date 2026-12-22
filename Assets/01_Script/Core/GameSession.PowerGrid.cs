using System.Collections.Generic;

namespace DeepColony.Core
{
    // 전력 영역. 본부와 추가 본부(첫 본부를 잃으면 남은 태양광도)에서 시작하고, 원 안에 완전히 들어간 태양광·저장소·중계기가 다시 원을 펼친다
    public partial class GameSession
    {
        public float PowerRangeOf(BuildingType t) => Config.Of(t).powerRange;

        // 강화하는 동안 원이 사라지면 그 너머가 모두 꺼지므로 한 번 지은 것은 계속 잇는다
        bool Spreads(Building b) => PowerRangeOf(b.type) > 0f && (b.Built || b.level > 1);

        // 이어진 곳이 없어도 스스로 전력을 내는 것
        bool IsPowerRoot(Building b) => Spreads(b) && (b.type == BuildingType.Hq || (State.hqLost && b.type == BuildingType.Solar));

        public bool SendsPower(Building b) => b.linked && Spreads(b);

        /// <summary>전력이 닿는 원들.</summary>
        public IEnumerable<(float x, float z, float range)> PowerAreas()
        {
            var hq = HqPos;
            if (!State.hqLost) yield return (hq.x, hq.z, Config.hq.powerRange);
            foreach (var b in State.buildings)
            {
                if (!SendsPower(b)) continue;
                var c = BuildingCenter(b);
                yield return (c.x, c.z, PowerRangeOf(b.type));
            }
        }

        /// <summary>본부에서 뻗는 연결. from이 null이면 본부다. 이미 이어진 것 가운데 가장 가까운 것에 붙인다.</summary>
        public List<(Building from, Building to)> PowerLinks()
        {
            var links = new List<(Building from, Building to)>();
            var joined = new List<Building>();
            if (!State.hqLost) joined.Add(null);
            var rest = State.buildings.FindAll(SendsPower);
            while (rest.Count > 0)
            {
                Building from = null, to = null;
                float best = float.MaxValue;
                foreach (var a in joined)
                {
                    var p = a == null ? HqPos : BuildingCenter(a);
                    float range = a == null ? Config.hq.powerRange : PowerRangeOf(a.type);
                    foreach (var b in rest)
                    {
                        var c = BuildingCenter(b);
                        var size = SizeOf(b.type);
                        float d = System.Math.Abs(c.x - p.x) + System.Math.Abs(c.z - p.z);
                        if (d >= best || !Covers(p.x, p.z, range, b.gx, b.gy, size.w, size.h)) continue;
                        best = d;
                        from = a;
                        to = b;
                    }
                }
                if (to == null)
                {
                    int root = rest.FindIndex(IsPowerRoot);
                    if (root < 0) break;
                    joined.Add(rest[root]);
                    rest.RemoveAt(root);
                    continue;
                }
                links.Add((from, to));
                joined.Add(to);
                rest.Remove(to);
            }
            return links;
        }

        public bool HasPowerAt(int gx, int gy, int w, int h)
        {
            foreach (var a in PowerAreas()) if (Covers(a.x, a.z, a.range, gx, gy, w, h)) return true;
            return false;
        }

        void LinkPower()
        {
            foreach (var b in State.buildings) b.linked = IsPowerRoot(b);
            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (var b in State.buildings)
                {
                    var size = SizeOf(b.type);
                    if (b.linked || !HasPowerAt(b.gx, b.gy, size.w, size.h)) continue;
                    b.linked = true;
                    grew |= Spreads(b);
                }
            }
            foreach (var m in State.miners) m.linked = HasPowerAt(m.gx, m.gy, MinerSize, MinerSize);
        }

        // 걸치기만 한 것은 치지 않는다. 가장 먼 모서리까지 들어와야 한다
        bool Covers(float x, float z, float range, int gx, int gy, int w, int h)
        {
            float half = Config.cellSize * 0.5f;
            var lo = CellCenter(gx, gy);
            var hi = CellCenter(gx + w - 1, gy + h - 1);
            float dx = System.Math.Max(x - lo.x + half, hi.x + half - x);
            float dz = System.Math.Max(z - lo.z + half, hi.z + half - z);
            return Dist(dx, dz, 0f, 0f) <= range + 1e-3f;
        }
    }
}
