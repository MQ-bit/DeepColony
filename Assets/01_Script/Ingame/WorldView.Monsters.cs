using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    public partial class WorldView
    {
        // 위치·피해는 GameSession이 정하고, 여기서는 MonsterRig 동작과 타격 효과만 맞춘다
        static readonly Color AcidColor = new Color(0.71f, 0.95f, 0.24f);
        static readonly Color BladeColor = new Color(0.96f, 0.93f, 0.8f);
        static readonly Color GooColor = new Color(0.6f, 0.3f, 0.75f);
        static readonly Color DustColor = new Color(0.8f, 0.5f, 0.32f);
        static readonly Color HurtTint = new Color(1f, 0.42f, 0.34f);

        // 인덱스 = MonsterType. 탄이 겨누는 높이
        static readonly float[] MonsterAim = { 0.5f, 0.9f, 1.3f, 2.1f };

        // 인덱스 = MonsterType. 화면에서 서로 겹치지 않게 두는 몸통 반지름
        static readonly float[] MonsterGirth = { 0.6f, 1f, 1.5f, 1.2f };
        const float MonsterDriftMax = 1.8f, RangedDriftMax = 3f;
        readonly System.Collections.Generic.Dictionary<Enemy, Vector3> monsterDrift = new System.Collections.Generic.Dictionary<Enemy, Vector3>();

        // 규칙에서는 모두 블록 가운데 길로 걸어서, 겹쳐 보이지 않게 화면에서만 옆으로 흩어 놓는다
        Vector3 DriftOf(Enemy e)
        {
            if (monsterDrift.TryGetValue(e, out var drift)) return drift;
            float angle = e.id * 2.4f, spread = 0.5f + 0.7f * (e.id % 3) / 2f;
            return V(Mathf.Cos(angle) * spread, Mathf.Sin(angle) * spread);
        }

        Vector3 MonsterFoot(Enemy e)
        {
            var at = V(e.x, e.z) + DriftOf(e);
            at.y = TopAt(at);
            return at;
        }

        // 규칙 위치를 밀면 옆 시설에 걸려 멈추고 범위 피해도 약해져서 화면 위치만 벌린다
        void SpreadMonsters()
        {
            var enemies = s.State.enemies;
            float step = 2.5f * Time.deltaTime;
            for (int i = 0; i < enemies.Count; i++)
            {
                var a = enemies[i];
                float girth = MonsterGirth[(int)a.type];
                Vector3 before = DriftOf(a), drift = before;
                for (int j = 0; j < enemies.Count; j++)
                    if (j != i && Flies(enemies[j]) == Flies(a)) drift += Apart(a, drift, V(enemies[j].x, enemies[j].z) + DriftOf(enemies[j]), girth + MonsterGirth[(int)enemies[j].type], step);
                foreach (var m in s.State.mechs)
                    if (m.hp > 0f && !Flies(a)) drift += Apart(a, drift, V(m.x, m.z), girth + s.Config.mechs[(int)m.type].radius, step);
                // 근접은 사방으로 벌어져 표적을 에워싸고, 원거리는 옆으로만 벌어져 한 줄로 선다
                if (GameSession.IsRanged(a.type) && s.TargetOf(a) is GameSession.MonsterTarget t)
                    drift = before + Vector3.ProjectOnPlane(drift - before, V(t.x - a.x, t.z - a.z).normalized);
                monsterDrift[a] = Vector3.ClampMagnitude(drift, GameSession.IsRanged(a.type) ? RangedDriftMax : MonsterDriftMax);
            }
        }

        // 나는 몬스터는 지상 유닛 위로 지나가므로 서로 비키지 않는다
        static bool Flies(Enemy e) => e.type == MonsterType.Flapper;

        static Vector3 Apart(Enemy e, Vector3 drift, Vector3 other, float gap, float step)
        {
            var away = V(e.x, e.z) + drift - other;
            float overlap = gap - away.magnitude;
            return overlap > 0f ? away.normalized * Mathf.Min(overlap * 0.5f, step) : Vector3.zero;
        }

        GameObject CreateMonster(Enemy e)
        {
            var at = MonsterFoot(e);
            var prefab = (int)e.type < art.monsters.Length ? art.monsters[(int)e.type] : null;
            GameObject go;
            if (prefab != null) go = Object.Instantiate(prefab, at, Quaternion.LookRotation(Hq - V(e.x, e.z)), SurfaceRoot);
            else
            {
                float size = 0.7f + 0.6f * (int)e.type;
                go = Prim(PrimitiveType.Capsule, SurfaceRoot, at, Vector3.one * size, GooColor);
                Kill(go.GetComponent<Collider>());
            }
            go.name = $"{e.type}#{e.id}";
            return go;
        }

        void SyncMonster(Enemy e, GameObject go)
        {
            float dt = Time.deltaTime;
            var t = go.transform;
            // 시뮬레이션은 초당 10번만 움직여서 그대로 옮기면 뚝뚝 끊긴다
            var at = Vector3.Lerp(t.position, MonsterFoot(e), 1f - Mathf.Exp(-12f * dt));
            var step = at - t.position;
            step.y = 0f;
            t.position = at;

            var target = s.TargetOf(e);
            var face = target.HasValue ? V(target.Value.x - e.x, target.Value.z - e.z) : step;
            if (face.sqrMagnitude > 1e-5f)
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(face), 420f * dt);

            var rig = go.GetComponent<MonsterRig>();
            if (rig == null) return;
            FlashOnHit(e, go, rig);
            rig.walking = step.magnitude > 0.2f * dt;
            rig.odometer += step.magnitude;
            bool biting = target.HasValue || (e.type == MonsterType.Nibbler && s.ContactOf(e, out _) != null);
            if (biting && rig.Current == MonsterRig.Motion.Idle) rig.Play(MonsterRig.Motion.Attack);
            if (rig.TakeStrike()) Strike(e, rig, target);
        }

        void Strike(Enemy e, MonsterRig rig, GameSession.MonsterTarget? target)
        {
            var mouth = rig.mouth.position;
            if (e.type == MonsterType.Nibbler) Sparks(mouth, 3, 4f, TracerColor);
            else if (e.type == MonsterType.Stomper)
            {
                var at = rig.transform.position + rig.transform.forward * 2f;
                Spawn(FxKind.Flash, at + Vector3.up * 0.2f, 0.16f, 1.6f, DustColor);
                Sparks(at + Vector3.up * 0.2f, 12, 7f, DustColor);
            }
            else if (target.HasValue)
            {
                var to = V(target.Value.x, target.Value.z);
                bool hq = target.Value.mech == null && target.Value.building == null && target.Value.miner == null;
                to.y = TopAt(to) + (hq ? 2.2f : 0.9f);
                bool blade = e.type == MonsterType.Flapper;
                Shoot(FxKind.Shell, mouth, to, blade ? 18f : 13f, null, blade ? BladeColor : AcidColor, blade ? 0.26f : 0.34f);
                Sparks(mouth, 3, 3f, blade ? BladeColor : AcidColor);
            }
        }

        // 죽은 몬스터는 목록에서 떼어 뒤집히는 동작을 끝까지 보여 준 뒤 치운다
        void RetireDeadMonsters()
        {
            foreach (var kv in new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<Enemy, GameObject>>(enemyObjs))
            {
                if (s.State.enemies.Contains(kv.Key)) continue;
                enemyFlash.Remove(kv.Key);
                monsterDrift.Remove(kv.Key);
                var rig = kv.Value.GetComponent<MonsterRig>();
                if (!Application.isPlaying || rig == null) continue;
                enemyObjs.Remove(kv.Key);
                ClearTint(kv.Value);
                rig.Play(MonsterRig.Motion.Death);
                wrecks.Add((kv.Value, Time.time + MonsterRig.DeathTime));
                var p = kv.Value.transform.position + Vector3.up * MonsterAim[(int)kv.Key.type];
                bool big = kv.Key.type == MonsterType.Stomper;
                Spawn(FxKind.Flash, p, 0.16f, big ? 3f : 1.3f, FlashColor);
                Sparks(p, big ? 20 : 7, big ? 9f : 6f, kv.Key.type == MonsterType.Spitter ? AcidColor : GooColor);
                Sparks(p, 6 * s.Config.monsterCrystals[(int)kv.Key.type], 5f, CrystalColor);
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
            enemyFlash.Remove(e);
            ClearTint(go);
        }

        static void ClearTint(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.SetPropertyBlock(null);
        }

        // 철거와 구분되게, 몬스터가 부순 시설만 터뜨린다
        void BurstLostStructures()
        {
            if (!Application.isPlaying) return;
            foreach (var kv in buildingObjs)
                if (kv.Key.harm >= s.MaxHpOf(kv.Key) && !s.State.buildings.Contains(kv.Key)) Collapse(kv.Value.transform.position);
            foreach (var kv in minerObjs)
                if (kv.Key.harm >= s.MaxHpOf(kv.Key) && !s.State.miners.Contains(kv.Key)) Collapse(kv.Value.transform.position);
        }

        // 본부가 부서져도 게임은 이어지므로 잔해를 남긴다
        void RuinHq()
        {
            if (hqRoof != null) Kill(hqRoof);
            hqBody.transform.localScale = Vector3.Scale(hqBody.transform.localScale, new Vector3(1f, 0.35f, 1f));
            Tint(hqBody, OffColor);
            hqTop.y = WorldBounds(hqBody).max.y;
            hqBody = null;
            float side = GameSession.HqSize * s.Config.cellSize * 0.35f;
            for (int i = 0; i < 5; i++) Collapse(Hq + (i == 4 ? Vector3.up * 2f : Quaternion.Euler(0f, i * 90f + 45f, 0f) * Vector3.forward * side));
        }

        void Collapse(Vector3 at)
        {
            Spawn(FxKind.Flash, at + Vector3.up, 0.25f, 3.2f, ShellColor);
            Sparks(at + Vector3.up, 18, 9f, ShellColor);
            Sparks(at + Vector3.up, 10, 6f, DustColor);
        }

        static Color Worn(Color c, float harm, float maxHp) => c * Color.Lerp(Color.white, HurtTint, harm / maxHp);
    }
}
