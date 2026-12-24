using System;
using System.Collections.Generic;
using static DeepColony.Core.ColonyMap;

namespace DeepColony.Core
{
    // 몬스터의 이동·공격과 이를 막는 포탑·본부포, 시설 파괴. Nibbler는 메카를 지나치며 물고, 나머지는 표적 앞에 멈춰 선다.
    public class MonsterBattle
    {
        /// <summary>박격포탄이 날아가는 초.</summary>
        public const float ShellTime = 1.5f;

        const float LaserRestart = 0.2f;

        // 본부에서 이보다 멀면 접근 속도로 달리고, 가까우면 제 속도로 걷는다
        const float RunRadius = 14f;

        readonly GameConfig config;
        readonly GameState state;
        readonly List<Notice> notices;
        readonly ColonyMap map;
        readonly ResearchLab lab;
        readonly Construction construction;
        readonly Swarm swarm;

        internal MonsterBattle(GameConfig config, GameState state, List<Notice> notices, ColonyMap map, ResearchLab lab, Construction construction, Swarm swarm)
        {
            this.config = config;
            this.state = state;
            this.notices = notices;
            this.map = map;
            this.lab = lab;
            this.construction = construction;
            this.swarm = swarm;
        }

        internal void StepGuns(float dt)
        {
            var s = state;
            foreach (var b in s.buildings)
            {
                b.cooldown = Math.Max(0f, b.cooldown - dt);
                if (b.type == BuildingType.Laser && b.charge >= LaserRestart * config.Of(BuildingType.Laser).chargeCapacity) b.drained = false;
                var target = TargetOf(b);
                if (target == null) continue;
                if (b.type == BuildingType.Mortar) Lob(b, target);
                else if (b.type == BuildingType.Laser) Beam(b, target, dt);
                else target.hp -= lab.GunDps(b.level) * dt;
            }
            StepShells(dt);
            var hqTarget = HqTarget();
            if (hqTarget != null) hqTarget.hp -= lab.HqCannonDps * dt;
        }

        public Enemy TargetOf(Building b)
        {
            if (!b.Active) return null;
            if (b.type == BuildingType.Mortar) return MortarTarget(b);
            if (!(b.type is BuildingType.Gun or BuildingType.Laser)) return null;
            var c = map.BuildingCenter(b);
            return PickTarget(c.x, c.z, config.Of(b.type).range);
        }

        /// <summary>표적만 있으면 지금 광선을 쏘는 레이저포인지.</summary>
        public static bool CanBeam(Building b) => !b.drained && b.charge > 0f;

        void Beam(Building b, Enemy target, float dt)
        {
            if (!CanBeam(b)) return;
            float use = config.Of(BuildingType.Laser).chargeUse * dt, spent = Math.Min(b.charge, use);
            target.hp -= lab.LaserDps(b.level) * dt * spent / use;
            b.charge -= spent;
            // 조금 찰 때마다 쏘면 광선이 깜빡이므로 LaserRestart만큼 찰 때까지 쉰다
            b.drained = b.charge <= 1e-3f;
        }

        void Lob(Building b, Enemy target)
        {
            if (b.cooldown > 0f) return;
            b.cooldown = config.Of(BuildingType.Mortar).reload;
            // 달려오던 적도 본부 가까이에서는 느려지므로 거기까지만 앞질러 쏜다
            float speed = Dist(target.vx, target.vz, 0f, 0f), run = Math.Max(map.DistToHq(target) - RunRadius, target.speed * ShellTime);
            float lead = speed > 0f ? Math.Min(ShellTime, run / speed) : 0f;
            state.shells.Add(new Shell { from = b, x = target.x + target.vx * lead, z = target.z + target.vz * lead, left = ShellTime });
        }

        void StepShells(float dt)
        {
            foreach (var shell in state.shells)
            {
                shell.left -= dt;
                if (shell.left > 1e-3f) continue;
                foreach (var e in state.enemies)
                {
                    if (e.type == MonsterType.Flapper || Dist(e.x, e.z, shell.x, shell.z) > config.Of(BuildingType.Mortar).splash) continue;
                    e.hp -= lab.ShellDamage(shell.from.level) * (e.elite && e.type == MonsterType.Stomper ? Evolution.EliteShell : 1f);
                    swarm.HitByBlast(e);
                }
            }
            state.shells.RemoveAll(shell => shell.left <= 1e-3f);
        }

        // 가장 많이 휘말리는 적, 같으면 본부에 가까운 적. 포탄이 느려 나는 적은 맞히지 못한다
        Enemy MortarTarget(Building b)
        {
            var c = map.BuildingCenter(b);
            var stats = config.Of(BuildingType.Mortar);
            Enemy best = null;
            int bestCaught = 0;
            float bestD = 0f;
            foreach (var e in state.enemies)
            {
                float away = Dist(e.x, e.z, c.x, c.z);
                if (e.hp <= 0f || e.type == MonsterType.Flapper || away > stats.range || away < stats.minRange) continue;
                int caught = 0;
                foreach (var o in state.enemies)
                    if (o.hp > 0f && o.type != MonsterType.Flapper && Dist(o.x, o.z, e.x, e.z) <= stats.splash) caught++;
                float d = map.DistToHq(e);
                if (caught < bestCaught || (caught == bestCaught && d >= bestD)) continue;
                best = e;
                bestCaught = caught;
                bestD = d;
            }
            return best;
        }

        public Enemy HqTarget() => state.hqLost ? null : PickTarget(map.HqPos.x, map.HqPos.z, config.hq.range);

        // 본부에 가장 가까운 적, 같으면 먼저 등장한 적
        Enemy PickTarget(float x, float z, float range)
        {
            Enemy best = null;
            float bestD = 0f;
            foreach (var e in state.enemies)
            {
                if (e.hp <= 0f || Dist(e.x, e.z, x, z) > range) continue;
                float d = map.DistToHq(e);
                if (best == null || d < bestD - 1e-4f || (Math.Abs(d - bestD) <= 1e-4f && e.id < best.id))
                {
                    best = e;
                    bestD = d;
                }
            }
            return best;
        }

        /// <summary>궤도 폭격은 켜진 포탑과 메카가 이만큼 쏜 것과 같은 피해를 준다. 고정값이면 적이 단단해진 뒤 쓸모가 없다.</summary>
        public const float StrikeSeconds = 5f;
        public const float AllOutTime = 15f, AllOutCooldown = 60f;

        public float StrikeDamage
        {
            get
            {
                float dps = state.hqLost ? 0f : lab.HqCannonDps;
                foreach (var b in state.buildings)
                    if (b.Active) dps += b.type == BuildingType.Gun ? lab.GunDps(b.level) : b.type == BuildingType.Laser ? lab.LaserDps(b.level) : b.type == BuildingType.Mortar ? lab.MortarDps(b.level) : 0f;
                foreach (var m in state.mechs) if (m.Active) dps += lab.DpsOf(m.type);
                return Math.Max(config.emergencyDamage, dps * StrikeSeconds) * lab.BonusOf(Research.Barrage);
            }
        }

        /// <summary>잠시 채굴기를 멈추고 포탑과 메카의 피해를 키운다.</summary>
        public string AllOut()
        {
            if (state.Over) return "게임이 끝났습니다";
            if (state.allOutCooldown > 0f) return $"재사용까지 {Math.Ceiling(state.allOutCooldown)}초";
            if (state.phase != Phase.Combat) return "침공이 시작되면 쓸 수 있습니다";
            state.allOut = AllOutTime;
            state.allOutCooldown = AllOutCooldown;
            notices.Add(new Notice(NoticeKind.AllOut, "총력전!", $"피해 ×{ResearchLab.AllOutPower:0}", $"지속 {AllOutTime:0}초", "채굴 멈춤"));
            return null;
        }

        public string EmergencyFire(float x, float z)
        {
            if (state.Over) return "게임이 끝났습니다";
            if (state.emergencyCooldown > 0f) return $"재사용까지 {Math.Ceiling(state.emergencyCooldown)}초";
            float damage = StrikeDamage;
            foreach (var e in state.enemies)
                if (Dist(e.x, e.z, x, z) <= config.emergencyRadius) e.hp -= damage;
            RemoveDead();
            state.emergencyCooldown = config.emergencyCooldown;
            return null;
        }

        internal void RemoveDead()
        {
            foreach (var e in state.enemies)
            {
                int drop = config.monsterCrystals[(int)e.type];
                if (e.hp > 0f || drop == 0) continue;
                state.crystals += drop;
                notices.Add(new Notice(NoticeKind.Crystal, $"{Names.Of(e.type)} 처치", $"결정 +{drop}").At((e.x, e.z)));
            }
            state.enemies.RemoveAll(e => e.hp <= 0f);
        }

        internal void StepMovement(float dt)
        {
            var s = state;
            swarm.Step(dt);
            foreach (var e in s.enemies) (e.vx, e.vz) = (e.x, e.z);
            MoveOrAttack(dt);
            foreach (var e in s.enemies) (e.vx, e.vz) = ((e.x - e.vx) / dt, (e.z - e.vz) / dt);
        }

        void MoveOrAttack(float dt)
        {
            var s = state;
            for (int i = s.enemies.Count - 1; i >= 0; i--)
            {
                var e = s.enemies[i];
                if (StepMonsterAttack(e, dt) || swarm.Holds(e)) continue;
                var goal = GoalOf(e);
                float d = Dist(e.x, e.z, goal.x, goal.z), stop = s.hqLost || e.prey != null ? 0f : config.hqRadius;
                var lane = swarm.LaneOf(e);
                if (d > stop)
                {
                    // 블록 중심에 도착하고 남은 거리는 같은 틱의 다음 구간으로 넘긴다.
                    float step = (d > RunRadius ? config.approachSpeed * config.monsterSpeed[(int)e.type] / config.monsterSpeed[0] * e.pace : e.speed) * PaceOf(e) * dt;
                    while (step > 0 && Dist(e.x, e.z, goal.x, goal.z) > stop)
                    {
                        float tx = goal.x, tz = goal.z;
                        int target = e.targetBlock;
                        if (target >= 0 && swarm.NextBlock(e, target) != target)
                        {
                            tx = (target % map.BlocksPerSide * 2 + 1) * config.cellSize - map.HalfWorld + lane.x;
                            tz = (target / map.BlocksPerSide * 2 + 1) * config.cellSize - map.HalfWorld + lane.z;
                        }
                        float remaining = Dist(e.x, e.z, tx, tz);
                        if (remaining <= step)
                        {
                            e.x = tx;
                            e.z = tz;
                            step -= remaining;
                            if (target >= 0) e.targetBlock = swarm.NextBlock(e, target);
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
                if (s.hqLost || e.prey != null) continue;
                s.hp -= e.damage * DamageOf(e);
                s.lastDamageCause = CauseOf(e);
                s.enemies.RemoveAt(i);
            }
        }

        static string CauseOf(Enemy e) => $"{Dirs.Names[e.dir]}쪽에서 들어온 {Names.Of(e.type)}";

        /// <summary>사거리 안에서 가장 가까운 표적. 붙잡는 메카(Bastion)가 있으면 먼저 노린다. Nibbler는 길을 막은 시설만 노린다.
        /// 전력을 끊으러 가는 글라이더와 포탑을 찾아가는 몬스터는 다른 시설을 지나친다.</summary>
        public MonsterTarget? TargetOf(Enemy e)
        {
            float range = config.monsterRange[(int)e.type] * (e.elite && e.type == MonsterType.Spitter ? Evolution.EliteReach : 1f), best = float.PositiveInfinity;
            MonsterTarget? found = null;
            void Consider(float d, float limit, MonsterTarget t, float lure = 0f)
            {
                if (d > limit || d - lure >= best) return;
                best = d - lure;
                found = t;
            }
            if (e.type != MonsterType.Nibbler)
            {
                foreach (var m in state.mechs)
                    if (m.hp > 0f && config.mechs[(int)m.type].block > 0f)
                        Consider(Dist(e.x, e.z, m.x, m.z), range, new MonsterTarget { mech = m, x = m.x, z = m.z });
                if (found != null) return found;
            }
            bool sieges = swarm.Sieges(e);
            // 멀리 있는 시설은 칸 좌표만 보고 건너뛴다. 몬스터 수백 마리가 모든 시설까지 거리를 재면 그것만으로 프레임이 밀린다
            float u = (e.x + map.HalfWorld) / config.cellSize, v = (e.z + map.HalfWorld) / config.cellSize, reach = range / config.cellSize + 0.01f;
            bool Near(int gx, int gy, int w, int h) => gx - u <= reach && u - gx - w <= reach && gy - v <= reach && v - gy - h <= reach;
            foreach (var b in state.buildings)
            {
                var size = SizeOf(b.type);
                if (!Near(b.gx, b.gy, size.w, size.h)) continue;
                float lure = swarm.LureOf(e, b);
                if (e.prey != null ? b != e.prey : sieges && lure <= 0f) continue;
                var c = map.BuildingCenter(b);
                Consider(map.DistToArea(e.x, e.z, b.gx, b.gy, size.w, size.h), range, new MonsterTarget { building = b, x = c.x, z = c.z }, lure);
            }
            if (e.prey != null) return found;
            foreach (var m in state.miners)
            {
                if (sieges || !Near(m.gx, m.gy, MinerSize, MinerSize)) continue;
                var c = map.CellCenter(m.gx, m.gy);
                float shift = (MinerSize - 1) * config.cellSize * 0.5f;
                Consider(map.DistToArea(e.x, e.z, m.gx, m.gy, MinerSize, MinerSize), range, new MonsterTarget { miner = m, x = c.x + shift, z = c.z + shift });
            }
            if (e.type == MonsterType.Nibbler) return found;
            foreach (var m in state.mechs)
                if (m.hp > 0f) Consider(Dist(e.x, e.z, m.x, m.z), range, new MonsterTarget { mech = m, x = m.x, z = m.z });
            if (state.hqLost) return found;
            var hq = map.HqPos;
            Consider(map.DistToHq(e) - config.hqRadius, Math.Min(range, config.monsterHqRange), new MonsterTarget { x = hq.x, z = hq.z });
            return found;
        }

        /// <summary>적이 향하는 곳. 본부를 잃으면 가장 가까운 시설이다.</summary>
        (float x, float z) GoalOf(Enemy e)
        {
            if (e.prey != null) return map.BuildingCenter(e.prey);
            var goal = map.HqPos;
            if (!state.hqLost) return goal;
            float best = float.PositiveInfinity;
            foreach (var b in state.buildings)
            {
                var size = SizeOf(b.type);
                float d = map.DistToArea(e.x, e.z, b.gx, b.gy, size.w, size.h);
                if (d < best) (best, goal) = (d, map.BuildingCenter(b));
            }
            foreach (var m in state.miners)
            {
                float d = map.DistToArea(e.x, e.z, m.gx, m.gy, MinerSize, MinerSize);
                var c = map.CellCenter(m.gx, m.gy);
                float shift = (MinerSize - 1) * config.cellSize * 0.5f;
                if (d < best) (best, goal) = (d, (c.x + shift, c.z + shift));
            }
            return goal;
        }

        public static bool IsRanged(MonsterType type) => type == MonsterType.Spitter || type == MonsterType.Flapper;

        // 원거리는 같은 방향의 근접을 앞세운다. 아주 멈추면 근접이 막혔을 때 침공이 끝나지 않아 늦추기만 한다
        float PaceOf(Enemy e)
        {
            if (!IsRanged(e.type) || state.hqLost) return 1f;
            float pace = 1f, d = map.DistToHq(e);
            foreach (var o in state.enemies)
            {
                if (IsRanged(o.type) || o.dir != e.dir || o.hp <= 0f) continue;
                if (map.DistToHq(o) < d - MechSquad.FormationGap) return 1f;
                pace = 0.3f;
            }
            return pace;
        }

        /// <summary>오래 버틸수록 커지는 몬스터 피해 배수.</summary>
        public float DamageGrowth => (float)Math.Pow(config.monsterDamageGrowth, state.survived / 60f);

        float DamageOf(Enemy e) => DamageGrowth * (e.elite ? Evolution.EliteDamage : 1f);

        // 멈춰 서서 공격 중이면 true
        bool StepMonsterAttack(Enemy e, float dt)
        {
            float damage = config.monsterDps[(int)e.type] * DamageOf(e) * dt;
            if (e.type == MonsterType.Nibbler)
            {
                var contact = ContactOf(e, out bool blocked);
                if (contact != null) contact.hp -= damage * lab.HurtOf(contact);
                if (blocked) return true;
            }
            if (!(TargetOf(e) is MonsterTarget t)) return false;
            if (t.mech != null) t.mech.hp -= damage * lab.HurtOf(t.mech);
            else if (t.building != null) t.building.harm += damage;
            else if (t.miner != null) t.miner.harm += damage;
            else state.hp -= damage;
            if (t.mech == null) state.lastDamageCause = CauseOf(e);
            return true;
        }

        /// <summary>본부·시설·채굴기·메카의 시야에 들어왔거나 켜진 레이더에 잡힌 적인지.</summary>
        public bool IsSpotted(Enemy e)
        {
            if (!state.hqLost && Dist(e.x, e.z, 0f, 0f) <= config.hqRadius + config.sightRange) return true;
            foreach (var b in state.buildings)
            {
                if (!b.Built) continue;
                var c = map.BuildingCenter(b);
                if (Dist(e.x, e.z, c.x, c.z) <= (b.type == BuildingType.Radar && b.Active ? config.Of(BuildingType.Radar).range : config.sightRange)) return true;
            }
            foreach (var m in state.miners)
            {
                var c = map.CellCenter(m.gx, m.gy);
                if (m.Built && Dist(e.x, e.z, c.x, c.z) <= config.sightRange) return true;
            }
            foreach (var m in state.mechs)
                if (Dist(e.x, e.z, m.x, m.z) <= config.sightRange) return true;
            return false;
        }

        /// <summary>적이 닿아 공격하는 메카. 붙잡는 메카(block)면 적은 그 자리에 멈춘다.</summary>
        public Mech ContactOf(Enemy e, out bool blocked)
        {
            blocked = false;
            Mech touch = null;
            foreach (var m in state.mechs)
            {
                if (m.hp <= 0f) continue;
                float d = Dist(e.x, e.z, m.x, m.z);
                float block = config.mechs[(int)m.type].block;
                if (block > 0f && d <= block)
                {
                    blocked = true;
                    return m;
                }
                if (touch == null && d <= config.monsterRange[(int)e.type]) touch = m;
            }
            return touch;
        }

        // 파괴되면 환급은 없지만 안에 있던 작업 로봇과 생산 대기열 비용은 돌아온다
        internal void StepStructures()
        {
            for (int i = state.buildings.Count - 1; i >= 0; i--)
            {
                var b = state.buildings[i];
                if (b.harm < lab.MaxHpOf(b)) continue;
                construction.RemoveBuilding(b);
                notices.Add(new Notice(NoticeKind.Loss, $"{Names.Of(b.type)} 파괴").At(map.BuildingCenter(b)));
            }
            for (int i = state.miners.Count - 1; i >= 0; i--)
            {
                var m = state.miners[i];
                if (m.harm < lab.MaxHpOf(m)) continue;
                construction.RemoveMiner(m);
                notices.Add(new Notice(NoticeKind.Loss, "채굴기 파괴").At(map.MinerCenter(m)));
            }
        }
    }
}
