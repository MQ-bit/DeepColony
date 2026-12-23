using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 몬스터의 표시. 위치·피해는 GameSession이 정하고, 여기서는 MonsterRig 동작과 타격 효과만 맞춘다
    public class MonsterView
    {
        static readonly Color PuddleColor = new Color(0.3f, 0.13f, 0.27f);
        static readonly Color AcidPuddle = new Color(0.38f, 0.42f, 0.13f);
        static readonly Color AcidColor = new Color(0.71f, 0.95f, 0.24f);
        static readonly Color BladeColor = new Color(0.96f, 0.93f, 0.8f);

        readonly GameSession s;
        readonly ArtSet art;
        readonly ViewStage stage;
        readonly FxPool fx;
        readonly Bursts bursts;
        readonly Wrecks wrecks;

        // 인덱스 = MonsterType. 탄이 겨누는 높이
        static readonly float[] Aim = { 0.5f, 0.9f, 1.3f, 2.1f };

        // 인덱스 = MonsterType. 화면에서 서로 겹치지 않게 두는 몸통 반지름
        static readonly float[] Girth = { 0.6f, 1f, 1.5f, 1.2f };
        const float MonsterDriftMax = 1.8f, RangedDriftMax = 3f;

        readonly Dictionary<Enemy, GameObject> enemyObjs = new Dictionary<Enemy, GameObject>();
        readonly Dictionary<Enemy, Vector3> monsterDrift = new Dictionary<Enemy, Vector3>();
        readonly List<Vector3> feet = new List<Vector3>();
        readonly Dictionary<Enemy, MonsterTarget?> targets = new Dictionary<Enemy, MonsterTarget?>();
        float targetsAt = -1f;
        // 규칙 위치에 닿기까지 남은 초. 화면은 한 틱 늦게 두 틱 사이를 이어 그린다
        float behind, seenTime;
        readonly Dictionary<Enemy, Vector3> lastHitFrom = new Dictionary<Enemy, Vector3>();
        readonly Dictionary<Enemy, float> enemyFlash = new Dictionary<Enemy, float>();
        // 폭발 불빛이 걷힐 때까지 켜 두어야 맞은 것이 보인다
        const float BlastFlash = 0.2f;
        // 박격포 여러 문이 같은 틱에 터지면 밀림이 쌓여 튀므로, 가장 센 것만 모았다가 Sync에서 한 번 적용한다
        readonly Dictionary<Enemy, Vector3> blown = new Dictionary<Enemy, Vector3>();

        // 본부 벽으로 몸을 던지는 중인 몬스터. 규칙에서는 이미 사라졌다
        const float RamTime = 0.22f;
        readonly List<(GameObject go, Vector3 from, Vector3 wall, float born)> rams = new List<(GameObject, Vector3, Vector3, float)>();

        public MonsterView(ViewStage stage, FxPool fx, Bursts bursts, Wrecks wrecks)
        {
            this.stage = stage;
            s = stage.Session;
            art = stage.Art;
            this.fx = fx;
            this.bursts = bursts;
            this.wrecks = wrecks;
            fx.HitMonster = Hit;
        }

        public void Sync()
        {
            RetireDead();
            FlyRams();
            foreach (var (e, push) in blown)
            {
                enemyFlash[e] = BlastFlash;
                Hit(e, enemyObjs[e].transform.position - push, push.magnitude);
            }
            blown.Clear();
            behind = Mathf.Clamp(behind + s.State.time - seenTime - Time.deltaTime, 0f, s.Config.tick);
            seenTime = s.State.time;
            SpreadOut();
            SyncSet(enemyObjs, s.State.enemies, Create, SyncOne);
        }

        // 규칙에서는 모두 블록 가운데 길로 걸어서, 겹쳐 보이지 않게 화면에서만 옆으로 흩어 놓는다
        Vector3 DriftOf(Enemy e)
        {
            if (monsterDrift.TryGetValue(e, out var drift)) return drift;
            float angle = e.id * 2.4f, spread = 0.5f + 0.7f * (e.id % 3) / 2f;
            return V(Mathf.Cos(angle) * spread, Mathf.Sin(angle) * spread);
        }

        public Vector3 FootOf(Enemy e)
        {
            var at = V(e.x, e.z) + DriftOf(e);
            at.y = stage.TopAt(at);
            return at;
        }

        public Vector3 AimPoint(Enemy e) => FootOf(e) + Vector3.up * Aim[(int)e.type];

        /// <summary>화면 좌표에서 radius 픽셀 안의 가장 가까운 적. 적은 작고 빨라서 콜라이더 대신 화면 거리로 고른다.</summary>
        public Enemy At(Camera cam, Vector2 screen, float radius)
        {
            Enemy best = null;
            foreach (var e in s.State.enemies)
            {
                var p = cam.WorldToScreenPoint(AimPoint(e));
                float d = Vector2.Distance(p, screen);
                if (p.z <= 0f || d > radius) continue;
                best = e;
                radius = d;
            }
            return best;
        }

        // 규칙 위치를 밀면 옆 시설에 걸려 멈추고 범위 피해도 약해져서 화면 위치만 벌린다
        void SpreadOut()
        {
            var enemies = s.State.enemies;
            float step = 2.5f * Time.deltaTime;
            feet.Clear();
            foreach (var e in enemies) feet.Add(V(e.x, e.z) + DriftOf(e));
            for (int i = 0; i < enemies.Count; i++)
            {
                var a = enemies[i];
                float girth = GirthOf(a);
                Vector3 before = DriftOf(a), drift = before;
                for (int j = 0; j < enemies.Count; j++)
                    if (j != i && Flies(enemies[j]) == Flies(a)) drift += Apart(a, drift, feet[j], girth + GirthOf(enemies[j]), step);
                foreach (var m in s.State.mechs)
                    if (m.hp > 0f && !Flies(a)) drift += Apart(a, drift, V(m.x, m.z), girth + s.Config.mechs[(int)m.type].radius, step);
                // 근접은 사방으로 벌어져 표적을 에워싸고, 원거리는 옆으로만 벌어져 한 줄로 선다
                if (MonsterBattle.IsRanged(a.type) && TargetOf(a) is MonsterTarget t)
                    drift = before + Vector3.ProjectOnPlane(drift - before, V(t.x - a.x, t.z - a.z).normalized);
                monsterDrift[a] = drift = Vector3.ClampMagnitude(drift, MonsterBattle.IsRanged(a.type) ? RangedDriftMax : MonsterDriftMax);
                feet[i] = V(a.x, a.z) + drift;
            }
        }

        // 표적을 찾으려면 모든 시설을 훑는데 답은 시뮬레이션이 움직일 때만 달라진다
        MonsterTarget? TargetOf(Enemy e)
        {
            if (targetsAt != s.State.time)
            {
                targetsAt = s.State.time;
                targets.Clear();
            }
            if (!targets.TryGetValue(e, out var target)) targets[e] = target = s.Battle.TargetOf(e);
            return target;
        }

        public static float GirthOf(Enemy e) => Girth[(int)e.type] * (e.elite ? Evolution.EliteSize : 1f);

        // 무리 단계마다의 외곽선 색. 땅이 붉어서 등급 색 순서(초록, 파랑, 자홍, 금, 빨강)를 밝게 쓴다
        static readonly Color[] StageColors =
        {
            Color.clear, new Color(0.45f, 1f, 0.35f), new Color(0.25f, 0.75f, 1f), new Color(1f, 0.35f, 0.9f), new Color(1f, 0.85f, 0.15f), new Color(1f, 0.1f, 0.15f)
        };
        const float OutlineWidth = 2.5f, EliteOutlineWidth = 5f;

        // 나는 몬스터는 지상 유닛 위로 지나가므로 서로 비키지 않는다
        public static bool Flies(Enemy e) => e.type == MonsterType.Flapper;

        static Vector3 Apart(Enemy e, Vector3 drift, Vector3 other, float gap, float step)
        {
            var away = V(e.x, e.z) + drift - other;
            if (away.x > gap || away.x < -gap || away.z > gap || away.z < -gap) return Vector3.zero;
            float overlap = gap - away.magnitude;
            // 겹친 만큼만 밀어야 다 벌어질 자리가 없는 무리도 서로 되밀지 않고 멎는다
            return overlap > 0f ? away.normalized * (Mathf.Min(overlap, 1f) * step) : Vector3.zero;
        }

        GameObject Create(Enemy e)
        {
            var at = FootOf(e);
            var prefab = (int)e.type < art.monsters.Length ? art.monsters[(int)e.type] : null;
            GameObject go;
            if (prefab != null) go = Object.Instantiate(prefab, at, Quaternion.LookRotation(stage.Hq - V(e.x, e.z)), stage.Surface);
            else
            {
                float size = 0.7f + 0.6f * (int)e.type;
                go = Prim(PrimitiveType.Capsule, stage.Surface, at, Vector3.one * size, GooColor);
                Kill(go.GetComponent<Collider>());
            }
            if (e.stage > 0) Outline(go, StageColors[Mathf.Min(e.stage, StageColors.Length - 1)], e.elite ? EliteOutlineWidth : OutlineWidth);
            if (e.elite) go.transform.localScale *= Evolution.EliteSize;
            go.name = $"{e.type}#{e.id}";
            return go;
        }

        void SyncOne(Enemy e, GameObject go)
        {
            float dt = Time.deltaTime;
            var t = go.transform;
            var velocity = V(e.vx, e.vz);
            var goal = V(e.x, e.z) + DriftOf(e) - velocity * behind;
            goal.y = stage.TopAt(goal);
            // 규칙이 표적이나 길을 바꿔 꺾이는 곳을 둥글린다
            var at = Vector3.Lerp(t.position, goal, 1f - Mathf.Exp(-12f * dt));
            var step = at - t.position;
            step.y = 0f;
            t.position = at;

            var target = TargetOf(e);
            var face = target.HasValue ? V(target.Value.x - e.x, target.Value.z - e.z) : velocity;
            if (face.sqrMagnitude > 1e-5f)
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(face), 420f * dt);

            var rig = go.GetComponent<MonsterRig>();
            if (rig == null) return;
            FlashOnHit(e, go, rig);
            rig.walking = step.magnitude > 0.2f * dt;
            rig.odometer += step.magnitude;
            bool biting = target.HasValue || (e.type == MonsterType.Nibbler && s.Battle.ContactOf(e, out _) != null);
            if (biting && rig.Current == MonsterRig.Motion.Idle) rig.Play(MonsterRig.Motion.Attack);
            if (e.type == MonsterType.Stomper && rig.TakeStep()) bursts.DustRing(at, 2.2f, 1.5f, 6);
            if (rig.TakeStrike()) Strike(e, rig, target);
        }

        void Strike(Enemy e, MonsterRig rig, MonsterTarget? target)
        {
            var mouth = rig.mouth.position;
            var prey = target?.mech;
            bool hq = target is MonsterTarget aim && aim.mech == null && aim.building == null && aim.miner == null;
            if (e.type == MonsterType.Nibbler)
            {
                fx.Sparks(mouth, 3, 4f, TracerColor);
                SoundManager.Play(Sfx.NibblerAttack);
                prey ??= s.Battle.ContactOf(e, out _);
                if (prey != null) fx.HitMech(prey, rig.transform.position, 0.35f);
            }
            else if (e.type == MonsterType.Stomper)
            {
                var at = rig.transform.position + rig.transform.forward * 2f;
                fx.Spawn(FxKind.Flash, at + Vector3.up * 0.2f, 0.16f, 1.6f, DustColor);
                fx.Sparks(at + Vector3.up * 0.2f, 12, 7f, DustColor);
                bursts.DustRing(at, 5f, 1.8f, 10);
                rig.Hold(0.1f);
                SoundManager.Play(Sfx.StomperAttack);
                if (prey != null) fx.HitMech(prey, rig.transform.position, 1.3f);
                if (hq) fx.HitHq(rig.transform.position, 1f);
            }
            else if (target.HasValue)
            {
                var to = V(target.Value.x, target.Value.z);
                to.y = stage.TopAt(to) + 0.9f;
                if (hq) to = WallAt(mouth);
                bool blade = e.type == MonsterType.Flapper;
                var shot = fx.Shoot(FxKind.Shell, mouth, to, blade ? 18f : 13f, null, blade ? BladeColor : AcidColor, blade ? 0.26f : 0.34f);
                shot.mech = prey;
                shot.hq = hq;
                fx.Sparks(mouth, 3, 3f, blade ? BladeColor : AcidColor);
                SoundManager.Play(blade ? Sfx.FlapperAttack : Sfx.SpitterAttack);
            }
        }

        void Hit(Enemy e, Vector3 from, float power)
        {
            if (!enemyObjs.TryGetValue(e, out var go)) return;
            bool rigged = go.TryGetComponent<MonsterRig>(out var rig);
            // 연사에 맞는 동안 하얗게 켜져 있기만 하면 맞는 박자가 보이지 않는다
            if (!enemyFlash.ContainsKey(e))
            {
                // 불길에 스친 무리가 한꺼번에 하얘지면 화면이 번쩍이는 것처럼 보여서 움찔하기만 한다
                bool grazed = power < 0.15f;
                enemyFlash[e] = grazed ? 0f : FlashTime;
                if (grazed && rigged) rig.Flinch();
            }
            lastHitFrom[e] = from;
            if (rigged) rig.Knock(go.transform.InverseTransformDirection(Away(go.transform.position, from)) * power);
        }

        /// <summary>폭발에 휘말린 적을 바깥으로 날린다. 다음 Sync 전에 불러야 방금 죽은 적도 날아간다. shell은 지상만 맞히는 박격포탄이다.</summary>
        public void Blast(Vector3 at, float radius, bool shell)
        {
            foreach (var (e, go) in enemyObjs)
            {
                if (shell && Flies(e)) continue;
                // 포탄은 틱 안에서 터지고 살아남은 적은 그 틱에 한 걸음 더 걷는다
                float since = shell && e.hp > 0f ? s.Config.tick : 0f;
                if (ColonyMap.Dist(e.x - e.vx * since, e.z - e.vz * since, at.x, at.z) > radius) continue;
                var foot = go.transform.position;
                var push = Away(foot, at) * (2f + 0.25f * Mathf.Max(0f, radius - ColonyMap.Dist(foot.x, foot.z, at.x, at.z)));
                if (!blown.TryGetValue(e, out var other) || push.sqrMagnitude > other.sqrMagnitude) blown[e] = push;
            }
        }

        void FlashOnHit(Enemy e, GameObject go, MonsterRig rig)
        {
            if (!enemyFlash.TryGetValue(e, out float t)) return;
            t -= Time.deltaTime;
            if (t > 0f)
            {
                enemyFlash[e] = t;
                rig.Flinch();
                Tint(go, HitColor);
                return;
            }
            if (t + Time.deltaTime > 0f) ClearTint(go);
            if (t > -FlashGap) enemyFlash[e] = t;
            else enemyFlash.Remove(e);
        }

        // 죽은 몬스터는 목록에서 떼어 뒤집히는 동작을 끝까지 보여 준 뒤 치운다
        void RetireDead()
        {
            foreach (var kv in new List<KeyValuePair<Enemy, GameObject>>(enemyObjs))
            {
                if (s.State.enemies.Contains(kv.Key)) continue;
                enemyFlash.Remove(kv.Key);
                monsterDrift.Remove(kv.Key);
                var rig = kv.Value.GetComponent<MonsterRig>();
                if (!Application.isPlaying || rig == null) continue;
                enemyObjs.Remove(kv.Key);
                // 체력이 남은 채 사라진 적은 죽은 것이 아니라 본부에 부딪힌 것이다
                if (kv.Key.hp > 0f)
                {
                    Ram(kv.Key, kv.Value);
                    continue;
                }
                ClearTint(kv.Value);
                wrecks.Add(kv.Value, MonsterRig.DeathTime);
                Die(kv.Key, kv.Value, rig);
            }
        }

        // 본부 모델은 팔각이라 어느 쪽이든 벽까지의 거리가 비슷하다
        Vector3 WallAt(Vector3 from) => stage.Hq + Away(from, stage.Hq) * (s.Config.hqRadius * 0.9f) + Vector3.up * 2.4f;

        void Ram(Enemy e, GameObject go)
        {
            lastHitFrom.Remove(e);
            blown.Remove(e);
            SoundManager.Play(Sfx.SmallDeath);
            var from = go.transform.position;
            go.transform.rotation = Quaternion.LookRotation(Away(stage.Hq, from) + Vector3.up);
            Tint(go, HurtColor);
            rams.Add((go, from, WallAt(from), Time.time));
        }

        void FlyRams()
        {
            for (int i = rams.Count - 1; i >= 0; i--)
            {
                var (go, from, wall, born) = rams[i];
                float u = (Time.time - born) / RamTime;
                if (u < 1f)
                {
                    go.transform.position = Vector3.Lerp(from, wall, u * u);
                    continue;
                }
                rams.RemoveAt(i);
                Kill(go);
                bursts.Breach(wall, Away(wall, stage.Hq));
                fx.HitHq(from, 1f);
            }
        }

        void Die(Enemy e, GameObject go, MonsterRig rig)
        {
            var at = go.transform.position;
            bool big = e.type == MonsterType.Stomper, acid = e.type == MonsterType.Spitter;
            bool blasted = blown.Remove(e, out var push);
            if (!blasted && lastHitFrom.TryGetValue(e, out var from)) push = Away(at, from);
            lastHitFrom.Remove(e);
            rig.Play(MonsterRig.Motion.Death);
            SoundManager.Play(big ? Sfx.StomperDeath : Sfx.SmallDeath);
            var fly = push * MonsterRig.FlingReach[(int)e.type];
            // 멀리 날면 언덕 속에 묻히거나 허공에 멈춘다
            if (blasted) fly.y = stage.TopAt(at + fly) - at.y;
            // Direction으로 바꾸면 정예는 커진 배율만큼 더 멀리 날아간다
            rig.Fling(go.transform.InverseTransformVector(fly), blasted);
            var p = at + Vector3.up * Aim[(int)e.type];
            fx.Spawn(FxKind.Flash, p, 0.16f, big ? 3f : 1.3f, FlashColor);
            fx.Sparks(p, big ? 24 : 8, big ? 9f : 6f, acid ? AcidColor : GooColor, push * (big ? 2f : 4f));
            fx.Sparks(p, 6 * s.Config.monsterCrystals[(int)e.type], 5f, CrystalColor);
            if (!Flies(e)) bursts.Splat(at + push.normalized * 0.5f, big ? 5f : 3f, big ? 2.6f : 1.1f, acid ? AcidPuddle : PuddleColor);
            if (big) bursts.DustRing(at, 5f, 1.8f, 12);
        }
    }
}
