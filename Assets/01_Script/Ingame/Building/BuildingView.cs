using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 건물의 표시와 포탑의 사격
    public class BuildingView
    {
        static readonly Color MissileColor = new Color(0.92f, 0.94f, 1f);
        const int Salvo = 4;

        readonly GameSession s;
        readonly ViewStage stage;
        readonly FxPool fx;
        readonly Bursts bursts;
        readonly MonsterView monsters;
        readonly ScaffoldView scaffold;
        readonly BuildingModels models;

        const float GunInterval = 0.14f, GunUpInterval = 0.09f, MortarKick = 0.45f, BeamPulse = 0.18f;
        static readonly Color BeamColor = new Color(0.4f, 1.6f, 2.6f), BeamCore = new Color(2.2f, 2.6f, 2.6f);

        public readonly Dictionary<Building, GameObject> Objects = new Dictionary<Building, GameObject>();
        readonly Dictionary<Building, Transform> gunHeads = new Dictionary<Building, Transform>();
        readonly Dictionary<Building, float> gunCooldown = new Dictionary<Building, float>();
        readonly Dictionary<Building, Enemy> targets = new Dictionary<Building, Enemy>();
        readonly Dictionary<Building, Transform> beams = new Dictionary<Building, Transform>();
        readonly List<(Shell shell, Fx[] missiles)> flying = new List<(Shell, Fx[])>();
        float targetsAt = -1f;
        /// <summary>총력전을 켠 순간 포탑 머리가 함께 부풀었다 가라앉는 값. 모두 같이 움직여서 하나만 둔다.</summary>
        Spring surge;

        public BuildingView(ViewStage stage, FxPool fx, Bursts bursts, MonsterView monsters, ScaffoldView scaffold, BuildingModels models)
        {
            this.stage = stage;
            s = stage.Session;
            this.fx = fx;
            this.bursts = bursts;
            this.monsters = monsters;
            this.scaffold = scaffold;
            this.models = models;
        }

        public void RemoveUpgraded()
        {
            // 강화하면 모델이 바뀌므로 단계가 달라진 시설은 다시 만든다
            foreach (var b in s.State.buildings)
                if (Objects.TryGetValue(b, out var old) && old.GetComponent<StructureLook>().level != b.level)
                {
                    Kill(old);
                    Objects.Remove(b);
                    gunHeads.Remove(b);
                }
        }

        // 철거와 구분되게, 몬스터가 부순 시설만 터뜨린다
        public void BurstLost()
        {
            if (!Application.isPlaying) return;
            foreach (var kv in Objects)
                if (kv.Key.harm >= s.Lab.MaxHpOf(kv.Key) && !s.State.buildings.Contains(kv.Key))
                {
                    bursts.Collapse(kv.Value.transform.position);
                    SoundManager.Play(Sfx.Collapse);
                }
        }

        /// <summary>rearranged는 시설이 늘거나 줄었는지.</summary>
        public void Sync(bool rearranged)
        {
            if (stage.Ignited) surge.Kick(Vector3.up * 0.15f);
            surge.Step(Time.deltaTime);
            SyncSet(Objects, s.State.buildings, Create, (b, go) =>
            {
                var size = ColonyMap.SizeOf(b.type);
                go.transform.localScale = scaffold.Raise(b, go, size.w, size.h, b.Built ? 0f : b.build / s.Config.Of(b.type).buildTime, b.builder && b.walk <= 0f, b.level > 1);
                bool lit = b.Active || !b.Built;
                bool repainted = Repaint(go.GetComponent<StructureLook>(), Worn(lit ? Color.white : OffColor, b.harm, s.Lab.MaxHpOf(b)));
                if (!gunHeads.TryGetValue(b, out var head)) return;
                if (repainted)
                    foreach (var r in head.GetComponentsInChildren<MeshRenderer>())
                        Paint(r, BuildingModels.ColorOf(r.name, lit, b.level));
                head.localScale = Vector3.one * (b.Active ? 1f + 0.12f * stage.Heat + surge.value.y : 1f);
                if (b.type == BuildingType.Mortar) AimMortar(b, head, TargetOf(b));
                else if (b.type == BuildingType.Laser) AimLaser(b, head, TargetOf(b));
                else AimGun(b, head, TargetOf(b));
            });
            SyncShells();
            if (!rearranged) return;
            foreach (var b in new List<Building>(gunHeads.Keys))
                if (!Objects.ContainsKey(b)) { gunHeads.Remove(b); gunCooldown.Remove(b); }
            foreach (var b in new List<Building>(beams.Keys))
                if (!Objects.ContainsKey(b)) { Kill(beams[b].gameObject); beams.Remove(b); }
        }

        /// <summary>포탑이 겨누는 적. 찾으려면 모든 적을 훑는데 답은 시뮬레이션이 움직일 때만 달라져서, 그 사이에는 기억해 둔 것을 준다.</summary>
        public Enemy TargetOf(Building b)
        {
            if (targetsAt != s.State.time)
            {
                targetsAt = s.State.time;
                targets.Clear();
            }
            if (!targets.TryGetValue(b, out var target)) targets[b] = target = s.Battle.TargetOf(b);
            return target;
        }

        GameObject Create(Building b)
        {
            var go = models.Create(b, out var head);
            if (head != null) gunHeads[b] = head;
            return go;
        }

        /// <summary>포탑의 돌아가는 머리. 포탑이 아니면 null.</summary>
        public Transform HeadOf(Building b) => gunHeads.TryGetValue(b, out var head) ? head : null;

        static void Face(Transform head, Vector3 to)
        {
            var flat = to - head.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f) head.rotation = Quaternion.LookRotation(flat);
        }

        void AimMortar(Building b, Transform head, Enemy target)
        {
            if (target != null) Face(head, monsters.AimPoint(target));
            if (!gunCooldown.TryGetValue(b, out float left)) return;
            gunCooldown[b] = left = Mathf.Max(0f, left - Time.deltaTime);
            float kick = left / MortarKick;
            var pod = head.GetChild(0);
            pod.localPosition = BuildingModels.PodPivot - pod.localRotation * Vector3.up * ((0.5f + 0.3f * stage.Heat) * kick * kick);
        }

        void AimLaser(Building b, Transform head, Enemy target)
        {
            if (target != null) Face(head, monsters.AimPoint(target));
            if (!Application.isPlaying) return;
            bool firing = target != null && MonsterBattle.CanBeam(b);
            if (!beams.TryGetValue(b, out var beam))
            {
                if (!firing) return;
                beams[b] = beam = CreateBeam();
            }
            beam.gameObject.SetActive(firing);
            if (!firing) return;
            if (Time.deltaTime > 0f) SoundManager.Laser();
            var muzzle = head.TransformPoint(BuildingModels.LaserMuzzle);
            var to = monsters.AimPoint(target);
            float width = (b.level > 1 ? 0.55f : 0.4f) * (1f + 0.15f * Mathf.Sin(Time.time * 40f)) * (1f + 0.7f * stage.Heat);
            beam.GetComponent<Renderer>().sharedMaterial = Recolored(PlainMaterial(), stage.Heat > 0f ? HotShot : BeamColor);
            beam.SetPositionAndRotation((muzzle + to) / 2f, Quaternion.FromToRotation(Vector3.up, to - muzzle));
            // 기본 원기둥은 높이가 2다
            beam.localScale = new Vector3(width, Vector3.Distance(muzzle, to) / 2f, width);
            gunCooldown.TryGetValue(b, out float cd);
            cd -= Time.deltaTime;
            if (cd <= 0f)
            {
                cd = BeamPulse;
                fx.Spawn(FxKind.Flash, to, 0.16f, 0.9f, BeamCore);
                fx.Sparks(to, 3, 6f, BeamColor);
                fx.HitMonster(target, muzzle, 0.15f);
                fx.Flare(muzzle, 3.5f, 0.25f);
                fx.Flare(to, 3.5f, 0.25f);
            }
            gunCooldown[b] = cd;
        }

        Transform CreateBeam()
        {
            var beam = Prim(PrimitiveType.Cylinder, stage.Surface, Vector3.zero, Vector3.one, BeamColor);
            beam.name = "Beam";
            Kill(beam.GetComponent<Collider>());
            var r = beam.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return beam.transform;
        }

        void SyncShells()
        {
            if (!Application.isPlaying) return;
            float splash = s.Config.Of(BuildingType.Mortar).splash;
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var (shell, missiles) = flying[i];
                var at = V(shell.x, shell.z);
                if (s.State.shells.Contains(shell))
                {
                    foreach (var m in missiles) bursts.Trail(m.t.position, m.t.up);
                    bursts.Marker(at, splash);
                    continue;
                }
                flying.RemoveAt(i);
                bursts.MissileBlast(at, splash);
                monsters.Blast(at, splash, true);
                // 긴급 사격이 게임에서 가장 큰 폭발로 남게 줄인다
                SoundManager.Play(Sfx.Emergency, 0.45f);
            }
            foreach (var shell in s.State.shells)
                if (!flying.Exists(f => f.shell == shell)) Launch(shell, splash);
        }

        // 규칙으로는 한 발이지만, 넓게 터지는 것이 보이게 미사일 여러 발로 나눠 그린다
        void Launch(Shell shell, float splash)
        {
            var missiles = new Fx[Salvo];
            var head = HeadOf(shell.from);
            var to = V(shell.x, shell.z);
            var from = head != null ? head.position : to;
            var along = Vector3.up;
            if (head != null)
            {
                Face(head, to);
                var pod = head.GetChild(0);
                from = pod.TransformPoint(Vector3.up * BuildingModels.PodLength);
                along = pod.up;
            }
            var side = Vector3.Cross(Vector3.up, to - from).normalized;
            for (int i = 0; i < Salvo; i++)
            {
                float spread = i - (Salvo - 1) / 2f;
                var end = to + Quaternion.Euler(0f, 360f * i / Salvo, 0f) * side * (splash * 0.45f);
                end.y = stage.TopAt(end);
                var m = missiles[i] = fx.Shoot(FxKind.Missile, from + side * (spread * 0.55f), end, 1f, null, MissileColor, 1f);
                m.life = Mathf.Max(0.04f, shell.left);
                m.velocity = side * (spread * 7f);
            }
            flying.Add((shell, missiles));
            bursts.Muzzle(from, along);
            gunCooldown[shell.from] = MortarKick;
            SoundManager.Play(Sfx.HqGun);
        }

        void AimGun(Building b, Transform head, Enemy target)
        {
            float interval = b.level > 1 ? GunUpInterval : GunInterval;
            gunCooldown.TryGetValue(b, out float cd);
            cd = Mathf.Max(0f, cd - Time.deltaTime * (1f + 0.25f * stage.Heat));
            if (target != null)
            {
                var to = monsters.AimPoint(target);
                Face(head, to);
                if (cd <= 0f && Application.isPlaying)
                {
                    cd = interval;
                    var muzzle = head.position + head.forward * 1.3f + Vector3.up * 0.3f;
                    fx.Shoot(FxKind.Tracer, muzzle, to, FxPool.TracerSpeed, target, TracerColor, 1f);
                    fx.Spawn(FxKind.Flash, muzzle, 0.05f, 0.45f, FlashColor);
                    SoundManager.Play(Sfx.Gun);
                }
            }
            gunCooldown[b] = cd;
            // 쏜 직후 포신이 뒤로 밀렸다가 다음 발까지 돌아온다
            if (head.childCount > 1)
            {
                float kick = cd / interval;
                head.GetChild(1).localPosition = new Vector3(0f, 0.3f, 0.6f - (0.22f + 0.18f * stage.Heat) * kick * kick);
            }
        }
    }
}
