using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 메카의 표시. 위치·피해는 GameSession이 정하고, 여기서는 MechRig 동작과 사격 효과만 맞춘다
    public class MechView
    {
        static readonly Color CasingColor = new Color(1f, 0.78f, 0.3f);
        static readonly Color FlameColor = new Color(1f, 0.6f, 0.2f);
        static readonly Color FlameCore = new Color(1f, 0.92f, 0.5f);
        static readonly Color FlameEdge = new Color(1f, 0.36f, 0.06f, 0.9f);
        static readonly Color AttackColor = new Color(1f, 0.25f, 0.2f);

        readonly GameSession s;
        readonly ArtSet art;
        readonly ViewStage stage;
        readonly FxPool fx;
        readonly AirFx air;
        readonly Bursts bursts;
        readonly Wrecks wrecks;
        readonly MonsterView monsters;

        sealed class Unit
        {
            public GameObject go;
            public MechRig rig;
            public Transform ring;
            public Vector3 last;
            public float fireCooldown, flash, pop, changed;
            public int side;
            /// <summary>메카 공장 안에서 제자리까지 걸어 나오는 중.</summary>
            public bool emerging;
            public bool marching;
        }

        // 반 바퀴를 돌아도 AimWait 안에 AimedWithin까지 들어온다
        const float AimSpeed = 540f, AimEase = 12f, AimedWithin = 20f, AimWait = 0.35f;
        const float FlameBeat = 0.04f, FlameSpeed = 16f, SpreadTime = 0.5f;
        const int FlameLimit = 600;

        static readonly float[] MechFootprint = { 1.7f, 2.4f, 2.0f };
        // 체력바가 붉어지는 기준(CombatOverlay.LowHp)과 같게 둔다
        const float LowHp = 0.35f;
        const float MarkTime = 0.45f;

        Transform mark;
        Enemy marked;
        float markAge, markSize;

        /// <summary>고른 메카. GameBootstrap이 바꾸고 여기서는 표시만 한다.</summary>
        public readonly HashSet<Mech> Picked = new HashSet<Mech>();
        readonly Dictionary<Mech, Unit> units = new Dictionary<Mech, Unit>();
        /// <summary>방금 완성돼 아직 메카 공장 안에 있는 메카와 그 메카 공장.</summary>
        readonly Dictionary<Mech, Building> launching = new Dictionary<Mech, Building>();

        public MechView(ViewStage stage, FxPool fx, AirFx air, Bursts bursts, Wrecks wrecks, MonsterView monsters)
        {
            this.stage = stage;
            s = stage.Session;
            art = stage.Art;
            this.fx = fx;
            this.air = air;
            this.bursts = bursts;
            this.wrecks = wrecks;
            this.monsters = monsters;
            fx.HitMech = Hit;
        }

        public void Sync()
        {
            RetireGone();
            wrecks.Update();
            ShowMark();
            foreach (var m in s.State.mechs)
            {
                if (!units.TryGetValue(m, out var v))
                {
                    units[m] = v = Create(m);
                    Launch(m, v);
                }
                var target = s.Squad.TargetOf(m);
                var step = Walk(m, v, target);
                bool aimed = Aim(v, target);
                ShowRing(m, v);
                FlashMech(v);
                Animate(m, v, step, target);
                Overheat(m, v);
                v.fireCooldown = Mathf.Max(v.fireCooldown - Time.deltaTime * (1f + 0.25f * stage.Heat), target != null ? -AimWait : 0f);
                // 가까운 표적이 계속 바뀌면 상체가 끝내 못 맞출 수 있어 AimWait까지만 기다린다
                if (target != null && v.fireCooldown <= (aimed ? 0f : -AimWait) && Application.isPlaying) FireMech(m, v, target);
                if (m.hp < LowHp * m.maxHp && Application.isPlaying) bursts.Smolder(v.last + Vector3.up * 1.4f, m.id * 0.13f);
            }
        }

        /// <summary>해체돼서 이번 Sync에 화면에서 사라질 메카.</summary>
        public IEnumerable<Mech> Dismantled
        {
            get
            {
                foreach (var m in units.Keys) if (m.hp > 0f && !s.State.mechs.Contains(m)) yield return m;
            }
        }

        // 부서진 메카는 목록에서 떼고 쓰러지는 동작을 끝까지 보여 준다. 해체한 메카는 불꽃 속에서 바로 사라진다
        void RetireGone()
        {
            foreach (var kv in new List<KeyValuePair<Mech, Unit>>(units))
            {
                if (s.State.mechs.Contains(kv.Key)) continue;
                units.Remove(kv.Key);
                Picked.Remove(kv.Key);
                Kill(kv.Value.ring.gameObject);
                foreach (var c in kv.Value.go.GetComponentsInChildren<Collider>()) Kill(c);
                if (kv.Key.hp > 0f)
                {
                    WeldBurst(kv.Value.go.transform.position + Vector3.up * 1.2f);
                    Kill(kv.Value.go);
                }
                else if (kv.Value.rig != null && Application.isPlaying)
                {
                    kv.Value.rig.walking = false;
                    kv.Value.rig.Play(MechRig.Motion.Death);
                    ClearTint(kv.Value.go);
                    bursts.KillMech(kv.Value.go.transform.position);
                    SoundManager.Play(Sfx.MechDown);
                    wrecks.Add(kv.Value.go, 3f);
                }
                else Kill(kv.Value.go);
            }
        }

        // 시뮬레이션은 초당 10번만 움직여서 걷는 속도로 따라가며 이어 그린다. 많이 밀렸거나 멈출 때는 남은 거리에 맞춘다
        Vector3 Walk(Mech m, Unit v, Enemy target)
        {
            float dt = Time.deltaTime;
            Vector3 from = V(v.last.x, v.last.z), to = V(m.x, m.z);
            bool ordered = m.Active && m.moving;
            float speed = s.Config.mechs[(int)m.type].speed, gap = Vector3.Distance(from, to);
            // 나오자마자 명령을 받아도 따라잡도록 조금 빨리 걷는다
            if (gap < 0.1f) v.emerging = false;
            float pace = v.emerging ? speed * 1.4f : Mathf.Max(ordered ? speed : 0f, gap * 6f);
            var pos = Vector3.MoveTowards(from, to, pace * dt);
            var step = pos - from;
            pos.y = stage.TopAt(pos);
            v.last = pos;
            var t = v.go.transform;
            t.position = pos;
            var face = ordered || v.emerging ? step : target != null ? V(target.x - m.x, target.z - m.z) : Vector3.zero;
            if (face.sqrMagnitude > 1e-8f)
            {
                float before = t.eulerAngles.y;
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(face), 360f * dt);
                // 다리가 돌아도 상체는 겨누던 쪽을 놓치지 않는다
                if (target != null && v.rig != null) v.rig.aim -= Mathf.DeltaAngle(before, t.eulerAngles.y);
            }
            return step;
        }

        // 상체를 표적 쪽으로, 표적이 없으면 정면으로 돌린다. 쏴도 될 만큼 맞았으면 true
        bool Aim(Unit v, Enemy target)
        {
            if (v.rig == null) return true;
            float want = 0f;
            if (target != null)
            {
                var to = monsters.AimPoint(target) - v.last;
                want = Mathf.DeltaAngle(v.go.transform.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            }
            float off = Mathf.Abs(Mathf.DeltaAngle(v.rig.aim, want));
            v.rig.aim = Mathf.MoveTowardsAngle(v.rig.aim, want, Mathf.Min(off * AimEase, AimSpeed) * Time.deltaTime);
            return off < AimedWithin;
        }

        void ShowRing(Mech m, Unit v)
        {
            v.ring.position = v.last + Vector3.up * 0.06f;
            bool selected = Picked.Contains(m);
            if (selected && !v.ring.gameObject.activeSelf)
            {
                v.pop = 1f;
                SoundManager.Play(Sfx.Select);
            }
            v.ring.gameObject.SetActive(selected);
            v.pop = Mathf.MoveTowards(v.pop, 0f, Time.deltaTime * 5f);
            float ring = MechFootprint[(int)m.type] * (1.1f + 0.45f * v.pop * v.pop);
            v.ring.localScale = new Vector3(ring, 0.02f, ring);
        }

        void Animate(Mech m, Unit v, Vector3 step, Enemy target)
        {
            if (v.rig == null) return;
            bool marching = m.Active && m.moving, stepping = step.magnitude > 0.2f * Time.deltaTime;
            v.rig.walking = marching || stepping;
            if (marching != v.marching && (stepping || !marching)) Lean(v, marching, step);
            v.rig.odometer += step.magnitude;
            if (target != null && v.rig.Current == MechRig.Motion.Idle) v.rig.Play(MechRig.Motion.Attack);
            if (!v.rig.TakeStep()) return;
            if (m.type == MechType.Bastion) bursts.DustRing(v.last, 1.6f, 1.1f, 3);
            else bursts.DustRing(v.last, 1.2f, 0.8f, 2);
        }

        // 출발하면 뒤로, 멈추면 앞으로 쏠린다. 싸우며 잘게 멈췄다 가는 동안에는 떨려 보여서 기울이지 않는다
        static void Lean(Unit v, bool marching, Vector3 step)
        {
            if (Time.time - v.changed > 0.3f) v.rig.Jolt(v.go.transform.InverseTransformDirection(marching ? -step : step).normalized * 0.9f);
            v.marching = marching;
            v.changed = Time.time;
        }

        // 몸 색을 바꾸면 피격 번쩍임이 끝날 때 함께 지워지므로 불빛만 두른다
        void Overheat(Mech m, Unit v)
        {
            if (v.rig != null) v.rig.heat = stage.Heat;
            if (!m.Active) return;
            fx.Overheat(v.last + Vector3.up, MechFootprint[(int)m.type] * 2.4f, m.id * 0.37f);
            if (!stage.Ignited) return;
            if (v.rig != null) v.rig.Jolt(Vector3.down);
            bursts.DustRing(v.last, 3f, 0.9f, 6);
        }

        Unit Create(Mech m)
        {
            var v = new Unit { last = MechPos(m) };
            var prefab = (int)m.type < art.mechs.Length ? art.mechs[(int)m.type] : null;
            if (prefab != null)
            {
                v.go = Object.Instantiate(prefab, stage.Surface);
                v.go.transform.SetPositionAndRotation(v.last, Quaternion.Euler(0f, 180f, 0f));
                var size = WorldBounds(v.go).size;
                v.go.transform.localScale *= MechFootprint[(int)m.type] / Mathf.Max(0.1f, Mathf.Max(size.x, size.z));
                v.rig = v.go.GetComponent<MechRig>();
            }
            else v.go = Prim(PrimitiveType.Capsule, stage.Surface, v.last + Vector3.up, new Vector3(1.2f, 1f, 1.2f), GunColor);
            v.go.name = $"{m.type}#{m.id}";
            foreach (var c in v.go.GetComponentsInChildren<Collider>()) Kill(c);
            var bounds = WorldBounds(v.go);
            var box = v.go.AddComponent<BoxCollider>();
            box.center = v.go.transform.InverseTransformPoint(bounds.center);
            var extent = v.go.transform.InverseTransformVector(bounds.size);
            box.size = new Vector3(Mathf.Abs(extent.x), extent.y, Mathf.Abs(extent.z));
            var click = v.go.AddComponent<Clickable>();
            click.kind = ClickKind.Mech;
            click.id = m.id;
            var ring = Prim(PrimitiveType.Cylinder, stage.Surface, v.last, new Vector3(MechFootprint[(int)m.type] * 1.1f, 0.02f, MechFootprint[(int)m.type] * 1.1f), Selected);
            ring.name = "MechRing";
            Kill(ring.GetComponent<Collider>());
            ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            v.ring = ring.transform;
            return v;
        }

        void FireMech(Mech m, Unit v, Enemy target)
        {
            var to = monsters.AimPoint(target);
            var t = v.go.transform;
            var body = v.rig != null ? v.rig.turret : t;
            switch (m.type)
            {
                case MechType.Kestrel:
                    // 양팔 기관포를 번갈아 쏜다
                    v.fireCooldown = 0.18f;
                    int side = v.side++ % 2;
                    var arm = v.rig != null ? (side == 0 ? v.rig.port : v.rig.starboard) : t;
                    if (v.rig != null) v.rig.Recoil(side);
                    var muzzle = arm.position + body.forward * 0.7f;
                    fx.Shoot(FxKind.Tracer, muzzle, to, FxPool.TracerSpeed, target, TracerColor, 1f);
                    fx.Spawn(FxKind.Flash, muzzle, 0.07f, 0.55f, FlashColor);
                    SoundManager.Play(Sfx.Kestrel);
                    if (fx.Live < FxPool.BusyFx)
                        fx.Spawn(FxKind.Spark, arm.position, 0.45f, 0.2f, CasingColor).velocity = body.right * (side == 0 ? -2.5f : 2.5f) + Vector3.up * 4.5f - body.forward;
                    break;
                case MechType.Bastion:
                    v.fireCooldown = 0.4f;
                    var gun = (v.rig != null ? body.position : t.position + Vector3.up) + body.forward * 0.9f;
                    // 느리게 쏘는 대신 한 발이 굵고 세다
                    fx.Shoot(FxKind.Tracer, gun, to, FxPool.TracerSpeed, target, ShellColor, 2.2f);
                    fx.Spawn(FxKind.Flash, gun, 0.1f, 1.2f, FlashColor);
                    air.Smoke(gun, body.forward * 1.5f + Vector3.up, 1.1f, 0.6f, SteamColor);
                    if (v.rig != null) v.rig.Recoil(0);
                    SoundManager.Play(Sfx.Bastion);
                    break;
                default:
                    v.fireCooldown = FlameBeat;
                    float splash = s.Lab.SplashOf(m.type);
                    Flame(v, to, splash);
                    SoundManager.Flame();
                    // 불길은 끊기지 않게 자주 뿜고, 맞는 반응은 세 번에 한 번만 낸다
                    if (v.side++ % 3 != 0) break;
                    fx.Sparks(to, 2, 4f * splash / s.Config.mechs[(int)m.type].splash, FlameColor);
                    // MechSquad.StepMechAttack의 범위 피해와 같은 조건이라 나는 적도 맞는다
                    foreach (var e in s.State.enemies)
                        if (ColonyMap.Dist(e.x, e.z, target.x, target.z) <= splash) fx.HitMonster(e, t.position, e == target ? 0.22f : 0.1f);
                    break;
            }
            // 드물게 쏘는 무거운 포일수록 몸이 크게 밀린다
            if (v.rig != null) v.rig.Jolt(Quaternion.Euler(0f, v.rig.aim, 0f) * Vector3.back * (1.3f * v.fireCooldown * stage.Heat));
        }

        // 뾰족한 불길 메시를 표적까지 늘리면 창처럼 보여서, 메시는 노즐 앞만 맡고 표적까지는 부푸는 불꽃이 잇는다
        void Flame(Unit v, Vector3 to, float splash)
        {
            bool busy = fx.Live > FxPool.BusyFx || air.FlameCount > FlameLimit;
            float thick = 1f + 0.2f * stage.Heat;
            for (int i = 0; v.rig != null && i < v.rig.effects.Length; i++)
            {
                var nozzle = v.rig.effects[i];
                var path = to - nozzle.position;
                nozzle.rotation = Quaternion.FromToRotation(Vector3.forward, path);
                // 공격 동작은 표적이 죽어도 끝까지 돌아서, 뿜는 동안에만 메시가 켜지게 한다
                v.rig.Recoil(i);
                float reach = Mathf.Max(path.magnitude, 1f);
                // 불꽃은 끝에서 옅어지므로 수명의 65%에 표적을 지나야 닿아 보인다
                float life = reach / FlameSpeed / 0.65f;
                for (int n = 0; n < (busy ? 1 : 2); n++)
                {
                    var velocity = (path + Random.insideUnitSphere * (reach * 0.16f)).normalized * FlameSpeed + Vector3.up;
                    air.Flame(nozzle.position + velocity * Random.Range(0f, FlameBeat), velocity, thick * Random.Range(1f, 1.6f), life, Color.Lerp(FlameCore, FlameEdge, Random.value));
                }
            }
            // 진하면 불 속의 작은 적이 보이지 않는다
            var thin = new Color(1f, 1f, 1f, 0.6f);
            for (int n = 0; n < (busy ? 1 : 2); n++)
            {
                var outward = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * (splash * Random.Range(0.6f, 1.1f) / SpreadTime);
                air.Flame(to, outward + Vector3.up, thick * splash * Random.Range(0.3f, 0.5f), SpreadTime, thin * Color.Lerp(FlameCore, FlameEdge, Random.value));
            }
        }

        void Hit(Mech m, Vector3 from, float power)
        {
            if (!units.TryGetValue(m, out var v)) return;
            var t = v.go.transform;
            var away = Away(t.position, from);
            fx.Sparks(t.position + Vector3.up * 1.1f - away * 0.7f, power > 0.8f ? 8 : 3, 5f, TracerColor);
            if (v.rig != null) v.rig.Jolt(t.InverseTransformDirection(away) * power);
            if (v.flash <= -FlashGap) v.flash = FlashTime;
        }

        void FlashMech(Unit v)
        {
            bool was = v.flash > 0f;
            v.flash = Mathf.Max(v.flash - Time.deltaTime, -1f);
            if (v.flash > 0f) Tint(v.go, HitColor);
            else if (was) ClearTint(v.go);
        }

        /// <summary>이미 화면에 있거나 공장에서 나올 차례인 메카인지.</summary>
        public bool Knows(Mech m) => units.ContainsKey(m) || launching.ContainsKey(m);

        /// <summary>새 메카가 이 공장 안에서 걸어 나오게 한다.</summary>
        public void LaunchFrom(Mech m, Building bay) => launching[m] = bay;

        // 메카는 이미 메카 공장 옆에 서 있다. 화면에서만 안쪽에서 출발시켜 걸어 나오게 한다
        void Launch(Mech m, Unit v)
        {
            if (!launching.TryGetValue(m, out var bay)) return;
            launching.Remove(m);
            v.last = stage.CenterOf(bay);
            v.emerging = true;
            SoundManager.Play(Sfx.MechOut);
            WeldBurst(Vector3.Lerp(v.last, V(m.x, m.z), 0.6f) + Vector3.up * 1.2f);
        }

        void WeldBurst(Vector3 at)
        {
            air.Glow(at, Vector3.zero, 7f, 0.5f, WeldColor);
            air.Glow(at, Vector3.zero, 4f, 0.7f, FlashColor);
            fx.Sparks(at, 16, 7f, FlashColor);
            for (int i = 0; i < 6; i++) air.Smoke(at + Vector3.down, Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 2f, 1.6f, 1.1f, SteamColor);
        }

        Vector3 MechPos(Mech m) => new Vector3(m.x, stage.TopAt(V(m.x, m.z)), m.z);

        public Mech ById(int id)
        {
            foreach (var m in s.State.mechs) if (m.id == id) return m;
            return null;
        }

        /// <summary>화면 상자 안에 있는 메카를 선택에 더한다.</summary>
        public void PickIn(Camera cam, Rect screen)
        {
            foreach (var m in s.State.mechs)
            {
                var p = cam.WorldToScreenPoint(MechPos(m) + Vector3.up);
                if (p.z > 0f && screen.Contains(p)) Picked.Add(m);
            }
        }

        public void MoveMarker(Vector3 point)
        {
            if (!Application.isPlaying) return;
            Mark(point + Vector3.up * 0.15f, null, Selected);
            SoundManager.Play(Sfx.Move);
            Acknowledge();
        }

        public void AttackMarker(Enemy e)
        {
            if (!Application.isPlaying) return;
            Mark(monsters.AimPoint(e), e, AttackColor);
            Acknowledge();
        }

        void Mark(Vector3 at, Enemy foe, Color color)
        {
            if (mark == null) mark = CreateMark();
            foreach (var r in mark.GetComponentsInChildren<MeshRenderer>(true)) SetColor(r, color, true);
            mark.position = at;
            mark.gameObject.SetActive(true);
            marked = foe;
            markAge = 0f;
            markSize = foe != null ? Mathf.Max(1f, MonsterView.GirthOf(foe)) : 1f;
        }

        // 화살표 묶음을 통째로 줄여 찍은 곳으로 모이게 한다
        void ShowMark()
        {
            if (mark == null || !mark.gameObject.activeSelf) return;
            markAge += Time.deltaTime;
            float u = markAge / MarkTime;
            if (marked != null && marked.hp > 0f) mark.position = Vector3.Lerp(mark.position, monsters.AimPoint(marked), 1f - Mathf.Exp(-12f * Time.deltaTime));
            mark.localScale = Vector3.one * (markSize * Mathf.Lerp(1f, 0.45f, u * (2f - u)));
            mark.gameObject.SetActive(u < 1f);
        }

        // 안쪽을 가리키는 납작한 화살표 넷. 밤에도 읽히게 빛을 받지 않는 재질을 쓴다
        Transform CreateMark()
        {
            var root = new GameObject("OrderMark").transform;
            root.SetParent(stage.Surface, false);
            for (int i = 0; i < 8; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                var turn = Quaternion.Euler(0f, 45f + 90f * (i / 2), 0f);
                var arm = Prim(PrimitiveType.Cube, root, Vector3.zero, new Vector3(0.65f, 0.03f, 0.22f), Color.white);
                arm.transform.SetLocalPositionAndRotation(turn * new Vector3(side * 0.24f, 0f, 1.6f), turn * Quaternion.Euler(0f, -side * 35f, 0f));
                Kill(arm.GetComponent<Collider>());
                var r = arm.GetComponent<Renderer>();
                r.sharedMaterial = GlowMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return root;
        }

        // 명령을 받은 메카는 바로 몸을 낮춰 대답한다. 걷기 시작할 때까지 기다리면 눌렸는지 알 수 없다
        void Acknowledge()
        {
            foreach (var m in Picked)
                if (units.TryGetValue(m, out var v))
                {
                    v.pop = 1f;
                    if (v.rig != null) v.rig.Jolt(Vector3.down);
                }
        }
    }
}
