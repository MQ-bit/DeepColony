using System;

namespace DeepColony.Core
{
    // 몬스터의 표적·공격과 시설 파괴. Nibbler는 메카를 지나치며 물고, 나머지는 표적 앞에 멈춰 선다.
    public partial class GameSession
    {
        /// <summary>몬스터가 멈춰 서서 공격하는 대상과 그 중심. 셋 다 null이면 본부다.</summary>
        public struct MonsterTarget
        {
            public Mech mech;
            public Building building;
            public Miner miner;
            public float x, z;
        }

        public static string NameOf(MonsterType type) => type switch
        {
            MonsterType.Spitter => "스피터",
            MonsterType.Stomper => "브루트",
            MonsterType.Flapper => "글라이더",
            _ => "러너"
        };

        void RemoveDead()
        {
            foreach (var e in State.enemies)
            {
                int drop = Config.monsterCrystals[(int)e.type];
                if (e.hp > 0f || drop == 0) continue;
                State.crystals += drop;
                Notices.Add($"{NameOf(e.type)} 처치 — 결정 +{drop}");
            }
            State.enemies.RemoveAll(e => e.hp <= 0f);
        }

        // 느린 놈이 떼보다 먼저 나와 길에서 추월당하지 않게 뒤에서부터 채운다
        static MonsterType TypeAt(int i, int total, int spitters, int stompers, int flappers) =>
            i >= total - stompers ? MonsterType.Stomper :
            i >= total - stompers - spitters ? MonsterType.Spitter :
            i >= total - stompers - spitters - flappers ? MonsterType.Flapper : MonsterType.Nibbler;

        // 나는 놈은 길 블록을 따르지 않고 본부로 곧장 온다
        int FirstBlock(MonsterType type, float x, float z) => type == MonsterType.Flapper ? -1 : EntryBlock(x, z);

        void QueueSpawn(MonsterType type, int dir, float hp, float at) => State.spawnQueue.Add(new PendingSpawn
            { type = type, dir = dir, offset = RandomOffset(), hp = hp * Config.monsterHpMul[(int)type], at = at });

        int CountInWave(MonsterType type) => State.waveNumber < Config.waveShareFrom[(int)type] ? 0
            : (int)(State.waveSize * Config.waveShare[(int)type] + 0.5f);

        string WaveMix()
        {
            int spitters = CountInWave(MonsterType.Spitter), stompers = CountInWave(MonsterType.Stomper), flappers = CountInWave(MonsterType.Flapper);
            return (flappers > 0 ? $" · {NameOf(MonsterType.Flapper)} {flappers}" : "") +
                (spitters > 0 ? $" · {NameOf(MonsterType.Spitter)} {spitters}" : "") +
                (stompers > 0 ? $" · {NameOf(MonsterType.Stomper)} {stompers}" : "");
        }

        static string CauseOf(Enemy e) => $"{Dirs.Names[e.dir]}쪽에서 들어온 {NameOf(e.type)}";

        // 큰 시설도 옆에 붙으면 닿도록 중심이 아니라 가장 가까운 변까지 잰다
        float DistToArea(float x, float z, int gx, int gy, int w, int h)
        {
            float half = Config.cellSize * 0.5f;
            var lo = CellCenter(gx, gy);
            var hi = CellCenter(gx + w - 1, gy + h - 1);
            float dx = Math.Max(0f, Math.Max(lo.x - half - x, x - hi.x - half));
            float dz = Math.Max(0f, Math.Max(lo.z - half - z, z - hi.z - half));
            return Dist(dx, dz, 0f, 0f);
        }

        /// <summary>사거리 안에서 가장 가까운 표적. 붙잡는 메카(Bastion)가 있으면 먼저 노린다. Nibbler는 길을 막은 시설만 노린다.</summary>
        public MonsterTarget? TargetOf(Enemy e)
        {
            float range = Config.monsterRange[(int)e.type], best = float.PositiveInfinity;
            MonsterTarget? found = null;
            void Consider(float d, float limit, MonsterTarget t)
            {
                if (d > limit || d >= best) return;
                best = d;
                found = t;
            }
            if (e.type != MonsterType.Nibbler)
            {
                foreach (var m in State.mechs)
                    if (m.hp > 0f && Config.mechs[(int)m.type].block > 0f)
                        Consider(Dist(e.x, e.z, m.x, m.z), range, new MonsterTarget { mech = m, x = m.x, z = m.z });
                if (found != null) return found;
            }
            foreach (var b in State.buildings)
            {
                var size = SizeOf(b.type);
                var c = BuildingCenter(b);
                Consider(DistToArea(e.x, e.z, b.gx, b.gy, size.w, size.h), range, new MonsterTarget { building = b, x = c.x, z = c.z });
            }
            foreach (var m in State.miners)
            {
                var c = CellCenter(m.gx, m.gy);
                float shift = (MinerSize - 1) * Config.cellSize * 0.5f;
                Consider(DistToArea(e.x, e.z, m.gx, m.gy, MinerSize, MinerSize), range, new MonsterTarget { miner = m, x = c.x + shift, z = c.z + shift });
            }
            if (e.type == MonsterType.Nibbler) return found;
            foreach (var m in State.mechs)
                if (m.hp > 0f) Consider(Dist(e.x, e.z, m.x, m.z), range, new MonsterTarget { mech = m, x = m.x, z = m.z });
            if (State.hqLost) return found;
            var hq = HqPos;
            Consider(DistToHq(e) - Config.hqRadius, Math.Min(range, Config.monsterHqRange), new MonsterTarget { x = hq.x, z = hq.z });
            return found;
        }

        /// <summary>적이 향하는 곳. 본부를 잃으면 가장 가까운 시설이다.</summary>
        (float x, float z) GoalOf(Enemy e)
        {
            var goal = HqPos;
            if (!State.hqLost) return goal;
            float best = float.PositiveInfinity;
            foreach (var b in State.buildings)
            {
                var size = SizeOf(b.type);
                float d = DistToArea(e.x, e.z, b.gx, b.gy, size.w, size.h);
                if (d < best) (best, goal) = (d, BuildingCenter(b));
            }
            foreach (var m in State.miners)
            {
                float d = DistToArea(e.x, e.z, m.gx, m.gy, MinerSize, MinerSize);
                var c = CellCenter(m.gx, m.gy);
                float shift = (MinerSize - 1) * Config.cellSize * 0.5f;
                if (d < best) (best, goal) = (d, (c.x + shift, c.z + shift));
            }
            return goal;
        }

        public static bool IsRanged(MonsterType type) => type == MonsterType.Spitter || type == MonsterType.Flapper;

        // 원거리는 같은 방향의 근접을 앞세운다. 아주 멈추면 근접이 막혔을 때 침공이 끝나지 않아 늦추기만 한다
        float PaceOf(Enemy e)
        {
            if (!IsRanged(e.type) || State.hqLost) return 1f;
            float pace = 1f, d = DistToHq(e);
            foreach (var o in State.enemies)
            {
                if (IsRanged(o.type) || o.dir != e.dir || o.hp <= 0f) continue;
                if (DistToHq(o) < d - FormationGap) return 1f;
                pace = 0.3f;
            }
            return pace;
        }

        // 멈춰 서서 공격 중이면 true
        bool StepMonsterAttack(Enemy e, float dt)
        {
            float damage = Config.monsterDps[(int)e.type] * dt;
            if (e.type == MonsterType.Nibbler)
            {
                var contact = ContactOf(e, out bool blocked);
                if (contact != null) contact.hp -= damage;
                if (blocked) return true;
            }
            if (!(TargetOf(e) is MonsterTarget t)) return false;
            if (t.mech != null) t.mech.hp -= damage;
            else if (t.building != null) t.building.harm += damage;
            else if (t.miner != null) t.miner.harm += damage;
            else State.hp -= damage;
            if (t.mech == null) State.lastDamageCause = CauseOf(e);
            return true;
        }

        /// <summary>본부·시설·채굴기·메카의 시야에 들어왔거나 켜진 레이더에 잡힌 적인지.</summary>
        public bool IsSpotted(Enemy e)
        {
            if (!State.hqLost && Dist(e.x, e.z, 0f, 0f) <= Config.hqRadius + Config.sightRange) return true;
            foreach (var b in State.buildings)
            {
                if (!b.Built) continue;
                var c = BuildingCenter(b);
                if (Dist(e.x, e.z, c.x, c.z) <= (b.type == BuildingType.Radar && b.Active ? Config.Of(BuildingType.Radar).range : Config.sightRange)) return true;
            }
            foreach (var m in State.miners)
            {
                var c = CellCenter(m.gx, m.gy);
                if (m.Built && Dist(e.x, e.z, c.x, c.z) <= Config.sightRange) return true;
            }
            foreach (var m in State.mechs)
                if (Dist(e.x, e.z, m.x, m.z) <= Config.sightRange) return true;
            return false;
        }

        // 파괴되면 환급은 없지만 안에 있던 작업 로봇과 생산 대기열 비용은 돌아온다
        void StepStructures(float dt)
        {
            bool fighting = State.phase == Phase.Combat || State.enemies.Count > 0;
            float heal = fighting ? 0f : Config.structureRepairHps * dt;
            for (int i = State.buildings.Count - 1; i >= 0; i--)
            {
                var b = State.buildings[i];
                if (b.harm < MaxHpOf(b))
                {
                    b.harm = Math.Max(0f, b.harm - heal);
                    continue;
                }
                RemoveBuilding(b);
                Notices.Add($"{NameOf(b.type)} 파괴");
            }
            for (int i = State.miners.Count - 1; i >= 0; i--)
            {
                var m = State.miners[i];
                if (m.harm < MaxHpOf(m))
                {
                    m.harm = Math.Max(0f, m.harm - heal);
                    continue;
                }
                RemoveMiner(m);
                Notices.Add("채굴기 파괴");
            }
        }
    }
}
