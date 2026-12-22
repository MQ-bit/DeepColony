using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    public partial class WorldView
    {
        // 메카의 위치·피해는 GameSession이 정하고, 여기서는 MechRig 동작과 사격 효과만 맞춘다
        sealed class MechView
        {
            public GameObject go;
            public MechRig rig;
            public Transform ring;
            public Vector3 last;
            public float fireCooldown, flash, pop;
            public int side;
            /// <summary>메카 공장 안에서 제자리까지 걸어 나오는 중.</summary>
            public bool emerging;
        }

        static readonly float[] MechFootprint = { 1.7f, 2.4f, 2.0f };
        static readonly Color FlameColor = new Color(1f, 0.6f, 0.2f);
        static readonly Color AttackColor = new Color(1f, 0.25f, 0.2f);

        /// <summary>선택한 메카. GameBootstrap이 바꾸고 여기서는 표시만 한다.</summary>
        public readonly HashSet<Mech> MechSelection = new HashSet<Mech>();
        readonly Dictionary<Mech, MechView> mechViews = new Dictionary<Mech, MechView>();
        readonly List<(GameObject go, float until)> wrecks = new List<(GameObject, float)>();

        public Vector3 MechPos(Mech m) => new Vector3(m.x, TopAt(V(m.x, m.z)), m.z);

        public Mech MechById(int id)
        {
            foreach (var m in s.State.mechs) if (m.id == id) return m;
            return null;
        }

        public void MoveMarker(Vector3 point)
        {
            if (!Application.isPlaying) return;
            Spawn(FxKind.Flash, point + Vector3.up * 0.15f, 0.3f, 1.3f, Selected);
            Acknowledge();
        }

        /// <summary>화면 좌표에서 radius 픽셀 안의 가장 가까운 적. 적은 작고 빨라서 콜라이더 대신 화면 거리로 고른다.</summary>
        public Enemy EnemyAt(Camera cam, Vector2 screen, float radius)
        {
            Enemy best = null;
            foreach (var e in s.State.enemies)
            {
                var p = cam.WorldToScreenPoint(EnemyPos(e));
                float d = Vector2.Distance(p, screen);
                if (p.z <= 0f || d > radius) continue;
                best = e;
                radius = d;
            }
            return best;
        }

        /// <summary>화면 상자 안에 있는 메카를 선택에 더한다.</summary>
        public void SelectMechsIn(Camera cam, Rect screen)
        {
            foreach (var m in s.State.mechs)
            {
                var p = cam.WorldToScreenPoint(MechPos(m) + Vector3.up);
                if (p.z > 0f && screen.Contains(p)) MechSelection.Add(m);
            }
        }

        public void AttackMarker(Enemy e)
        {
            if (!Application.isPlaying) return;
            Spawn(FxKind.Flash, EnemyPos(e), 0.3f, 1.6f, AttackColor);
            Acknowledge();
        }

        MechView CreateMech(Mech m)
        {
            var v = new MechView { last = MechPos(m) };
            var prefab = (int)m.type < art.mechs.Length ? art.mechs[(int)m.type] : null;
            if (prefab != null)
            {
                v.go = Object.Instantiate(prefab, SurfaceRoot);
                v.go.transform.SetPositionAndRotation(v.last, Quaternion.Euler(0f, 180f, 0f));
                var size = WorldBounds(v.go).size;
                v.go.transform.localScale *= MechFootprint[(int)m.type] / Mathf.Max(0.1f, Mathf.Max(size.x, size.z));
                v.rig = v.go.GetComponent<MechRig>();
            }
            else v.go = Prim(PrimitiveType.Capsule, SurfaceRoot, v.last + Vector3.up, new Vector3(1.2f, 1f, 1.2f), GunColor);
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
            var ring = Prim(PrimitiveType.Cylinder, SurfaceRoot, v.last, new Vector3(MechFootprint[(int)m.type] * 1.1f, 0.02f, MechFootprint[(int)m.type] * 1.1f), Selected);
            ring.name = "MechRing";
            Kill(ring.GetComponent<Collider>());
            ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            v.ring = ring.transform;
            return v;
        }

        void SyncMechs()
        {
            var st = s.State;
            foreach (var kv in new List<KeyValuePair<Mech, MechView>>(mechViews))
            {
                if (st.mechs.Contains(kv.Key)) continue;
                mechViews.Remove(kv.Key);
                MechSelection.Remove(kv.Key);
                Kill(kv.Value.ring.gameObject);
                foreach (var c in kv.Value.go.GetComponentsInChildren<Collider>()) Kill(c);
                if (kv.Value.rig != null && Application.isPlaying)
                {
                    kv.Value.rig.walking = false;
                    kv.Value.rig.Play(MechRig.Motion.Death);
                    ClearTint(kv.Value.go);
                    KillMech(kv.Value.go.transform.position);
                    wrecks.Add((kv.Value.go, Time.time + 3f));
                }
                else Kill(kv.Value.go);
            }
            for (int i = wrecks.Count - 1; i >= 0; i--)
                if (Time.time >= wrecks[i].until)
                {
                    Kill(wrecks[i].go);
                    wrecks.RemoveAt(i);
                }

            float dt = Time.deltaTime;
            foreach (var m in st.mechs)
            {
                if (!mechViews.TryGetValue(m, out var v))
                {
                    mechViews[m] = v = CreateMech(m);
                    Launch(m, v);
                }
                // 시뮬레이션은 초당 10번만 움직여서 걷는 속도로 따라가며 이어 그린다. 많이 밀렸거나 멈출 때는 남은 거리에 맞춘다
                Vector3 from = V(v.last.x, v.last.z), to = V(m.x, m.z);
                bool ordered = m.Active && m.moving;
                float speed = s.Config.mechs[(int)m.type].speed, gap = Vector3.Distance(from, to);
                // 나오자마자 명령을 받아도 따라잡도록 조금 빨리 걷는다
                if (gap < 0.1f) v.emerging = false;
                float pace = v.emerging ? speed * 1.4f : Mathf.Max(ordered ? speed : 0f, gap * 6f);
                var pos = Vector3.MoveTowards(from, to, pace * dt);
                var step = pos - from;
                bool walking = ordered || step.magnitude > 0.2f * dt;
                pos.y = TopAt(pos);
                v.last = pos;
                var t = v.go.transform;
                t.position = pos;
                var target = s.Squad.TargetOf(m);
                var face = ordered || v.emerging ? step : target != null ? V(target.x - m.x, target.z - m.z) : Vector3.zero;
                if (face.sqrMagnitude > 1e-8f)
                    t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(face), 360f * dt);
                v.ring.position = pos + Vector3.up * 0.06f;
                bool selected = MechSelection.Contains(m);
                if (selected && !v.ring.gameObject.activeSelf) v.pop = 1f;
                v.ring.gameObject.SetActive(selected);
                v.pop = Mathf.MoveTowards(v.pop, 0f, dt * 5f);
                float ring = MechFootprint[(int)m.type] * (1.1f + 0.45f * v.pop * v.pop);
                v.ring.localScale = new Vector3(ring, 0.02f, ring);
                FlashMech(v);
                v.fireCooldown -= dt;
                if (v.rig != null)
                {
                    v.rig.walking = walking;
                    v.rig.odometer += step.magnitude;
                    if (target != null && v.rig.Current == MechRig.Motion.Idle) v.rig.Play(MechRig.Motion.Attack);
                    if (v.rig.TakeStep()) DustRing(pos, 0.9f, 0.6f, 3);
                }
                if (target != null && v.fireCooldown <= 0f && Application.isPlaying) FireMech(m, v, target);
            }
        }

        void FireMech(Mech m, MechView v, Enemy target)
        {
            var to = EnemyPos(target);
            var t = v.go.transform;
            switch (m.type)
            {
                case MechType.Kestrel:
                    // 양팔 기관포를 번갈아 쏜다
                    v.fireCooldown = 0.18f;
                    int side = v.side++ % 2;
                    var arm = v.rig != null ? (side == 0 ? v.rig.port : v.rig.starboard) : t;
                    if (v.rig != null) v.rig.Recoil(side);
                    var muzzle = arm.position + t.forward * 0.7f;
                    Shoot(FxKind.Tracer, muzzle, to, TracerSpeed, target, TracerColor, 1f);
                    Spawn(FxKind.Flash, muzzle, 0.05f, 0.4f, FlashColor);
                    if (fxLive.Count < BusyFx)
                        Spawn(FxKind.Spark, arm.position, 0.45f, 0.13f, CasingColor).velocity = t.right * (side == 0 ? -2.5f : 2.5f) + Vector3.up * 4.5f - t.forward;
                    break;
                case MechType.Bastion:
                    v.fireCooldown = 0.4f;
                    var gun = (v.rig != null ? v.rig.turret.position : t.position + Vector3.up) + t.forward * 0.9f;
                    // 느리게 쏘는 대신 한 발이 굵고 세다
                    Shoot(FxKind.Tracer, gun, to, TracerSpeed, target, ShellColor, 2.2f);
                    Spawn(FxKind.Flash, gun, 0.08f, 0.9f, FlashColor);
                    Blow(smoke, gun, t.forward * 1.5f + Vector3.up, 0.6f, 0.5f, SteamColor);
                    if (v.rig != null) v.rig.Recoil(0);
                    break;
                default:
                    // 화염은 MechRig가 그리고, 맞는 자리에 불티만 뿌린다
                    v.fireCooldown = 0.12f;
                    Sparks(to, 2, 4f, FlameColor);
                    HitMonster(target, t.position, 0.22f);
                    break;
            }
        }
    }
}
