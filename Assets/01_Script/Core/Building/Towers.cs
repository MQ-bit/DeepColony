using System;
using static DeepColony.Core.ColonyMap;

namespace DeepColony.Core
{
    // 포탑과 본부포의 표적 고르기와 사격, 날아가는 박격포탄
    public class Towers
    {
        /// <summary>박격포탄이 날아가는 초.</summary>
        public const float ShellTime = 1.5f;

        const float LaserRestart = 0.2f;

        readonly GameConfig config;
        readonly GameState state;
        readonly ColonyMap map;
        readonly ResearchLab lab;
        readonly Swarm swarm;

        internal Towers(GameConfig config, GameState state, ColonyMap map, ResearchLab lab, Swarm swarm)
        {
            this.config = config;
            this.state = state;
            this.map = map;
            this.lab = lab;
            this.swarm = swarm;
        }

        internal void Step(float dt)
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
            if (!b.IsTower) return null;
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
            float speed = Dist(target.vx, target.vz, 0f, 0f), run = Math.Max(map.DistToHq(target) - MonsterBattle.RunRadius, target.speed * ShellTime);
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
    }
}
