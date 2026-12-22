using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    public partial class WorldView
    {
        // 화면 효과만 그린다. 피해는 GameSession이 초당 피해로 계산하므로 탄이 빗나가도 결과는 같다.
        // 새 셰이더 없이 기본 도형 재질에 색만 입혀야 Web 빌드에서 빠지지 않는다.
        static readonly Color TracerColor = new Color(1f, 0.88f, 0.4f);
        static readonly Color ShellColor = new Color(1f, 0.55f, 0.2f);
        static readonly Color FlashColor = new Color(1f, 0.97f, 0.75f);
        // 팔레트 텍스처에 곱해지므로 1보다 커야 번쩍인다
        static readonly Color HitColor = new Color(2.6f, 2.6f, 2.6f);

        const float GunInterval = 0.14f, GunUpInterval = 0.09f, HqInterval = 0.75f;
        const float TracerSpeed = 70f, ShellSpeed = 26f;

        enum FxKind { Tracer, Shell, Flash, Spark, Ore, Puddle }

        sealed class Fx
        {
            public FxKind kind;
            public Transform t;
            public Renderer r;
            public Color color;
            public Vector3 from, to, velocity;
            public float age, life, size;
            public Enemy target;
            public Mech mech;
        }

        readonly List<Fx> fxLive = new List<Fx>();
        readonly List<Fx> fxFree = new List<Fx>();
        readonly Dictionary<Building, float> gunCooldown = new Dictionary<Building, float>();
        readonly Dictionary<Enemy, float> enemyFlash = new Dictionary<Enemy, float>();
        Vector3 hqTop;
        GameObject hqView;
        float hqCooldown;

        Vector3 EnemyPos(Enemy e) => MonsterFoot(e) + Vector3.up * MonsterAim[(int)e.type];

        void AimGun(Building b, Transform head, Enemy target)
        {
            float interval = b.level > 1 ? GunUpInterval : GunInterval;
            gunCooldown.TryGetValue(b, out float cd);
            cd = Mathf.Max(0f, cd - Time.deltaTime);
            if (target != null)
            {
                var to = EnemyPos(target);
                var flat = to - head.position;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.01f) head.rotation = Quaternion.LookRotation(flat);
                if (cd <= 0f && Application.isPlaying)
                {
                    cd = interval;
                    var muzzle = head.position + head.forward * 1.3f + Vector3.up * 0.3f;
                    Shoot(FxKind.Tracer, muzzle, to, TracerSpeed, target, TracerColor, 1f);
                    Spawn(FxKind.Flash, muzzle, 0.05f, 0.45f, FlashColor);
                }
            }
            gunCooldown[b] = cd;
            // 쏜 직후 포신이 뒤로 밀렸다가 다음 발까지 돌아온다
            if (head.childCount > 1)
            {
                float kick = cd / interval;
                head.GetChild(1).localPosition = new Vector3(0f, 0.3f, 0.6f - 0.22f * kick * kick);
            }
        }

        void FireHqCannon()
        {
            hqCooldown = Mathf.Max(0f, hqCooldown - Time.deltaTime);
            var target = s.Battle.HqTarget();
            if (target == null || hqCooldown > 0f || !Application.isPlaying) return;
            hqCooldown = HqInterval;
            var to = EnemyPos(target);
            var dir = to - hqTop;
            dir.y = 0f;
            var muzzle = hqTop + dir.normalized * 1.2f + Vector3.up * 0.3f;
            Shoot(FxKind.Shell, muzzle, to, ShellSpeed, target, ShellColor, 0.42f);
            Spawn(FxKind.Flash, muzzle, 0.12f, 1.3f, FlashColor);
        }

        public void Explosion(Vector3 point)
        {
            if (!Application.isPlaying) return;
            point.y = TopAt(point) + 0.3f;
            // 불덩이는 불투명 구라 크게 오래 두면 풍선처럼 보인다. 작게 터뜨리고 파편으로 범위를 보여 준다
            Spawn(FxKind.Flash, point, 0.28f, s.Config.emergencyRadius * 0.7f, ShellColor);
            Spawn(FxKind.Flash, point, 0.14f, s.Config.emergencyRadius * 0.4f, FlashColor);
            Sparks(point, 24, 12f, ShellColor);
            DustRing(point, 7f, 1.8f, 12);
        }

        Fx Shoot(FxKind kind, Vector3 from, Vector3 to, float speed, Enemy target, Color color, float size)
        {
            var f = Spawn(kind, from, Mathf.Max(0.04f, Vector3.Distance(from, to) / speed), size, color);
            f.from = from;
            f.to = to;
            f.target = target;
            if (kind == FxKind.Tracer)
            {
                f.t.rotation = Quaternion.LookRotation(to - from);
                f.t.localScale = new Vector3(0.09f, 0.09f, 1.1f) * size;
            }
            return f;
        }

        void Sparks(Vector3 at, int count, float speed, Color color, Vector3 push = default)
        {
            if (fxLive.Count > BusyFx) count = Mathf.Min(count, 1);
            for (int i = 0; i < count; i++)
            {
                var f = Spawn(FxKind.Spark, at, Random.Range(0.35f, 0.6f), Random.Range(0.12f, 0.24f), color);
                f.velocity = (Random.onUnitSphere + Vector3.up * 1.2f).normalized * speed * Random.Range(0.5f, 1f) + push;
                f.t.rotation = Random.rotation;
            }
        }

        Fx Spawn(FxKind kind, Vector3 at, float life, float size, Color color)
        {
            Fx f = null;
            for (int i = fxFree.Count - 1; i >= 0; i--)
                if (fxFree[i].kind == kind)
                {
                    f = fxFree[i];
                    fxFree.RemoveAt(i);
                    break;
                }
            if (f == null)
            {
                var shape = kind == FxKind.Tracer || kind == FxKind.Spark || kind == FxKind.Ore ? PrimitiveType.Cube : kind == FxKind.Puddle ? PrimitiveType.Cylinder : PrimitiveType.Sphere;
                var go = Prim(shape, SurfaceRoot, at, Vector3.one, color);
                go.name = kind.ToString();
                Kill(go.GetComponent<Collider>());
                var r = go.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                f = new Fx { kind = kind, t = go.transform, r = r };
            }
            f.t.gameObject.SetActive(true);
            SetColor(f.r, color);
            f.color = color;
            f.t.position = f.from = f.to = at;
            f.t.localScale = Vector3.one * size;
            f.velocity = Vector3.zero;
            f.target = null;
            f.mech = null;
            f.age = 0f;
            f.life = life;
            f.size = size;
            fxLive.Add(f);
            return f;
        }

        void UpdateFx()
        {
            float dt = Time.deltaTime;
            for (int i = fxLive.Count - 1; i >= 0; i--)
            {
                var f = fxLive[i];
                f.age += dt;
                float u = f.age / f.life;
                if (u >= 1f)
                {
                    Land(f);
                    f.t.gameObject.SetActive(false);
                    fxLive.RemoveAt(i);
                    fxFree.Add(f);
                    continue;
                }
                switch (f.kind)
                {
                    case FxKind.Tracer:
                        f.t.position = Vector3.Lerp(f.from, f.to, u);
                        break;
                    case FxKind.Shell:
                    case FxKind.Ore:
                        // 포탄은 거리에 비례한 낮은 포물선을 그린다
                        f.t.position = Vector3.Lerp(f.from, f.to, u) + Vector3.up * (Vector3.Distance(f.from, f.to) * 0.32f * u * (1f - u));
                        break;
                    case FxKind.Flash:
                        f.t.localScale = Vector3.one * (f.size * (u < 0.25f ? u / 0.25f : 1f - (u - 0.25f) / 0.75f));
                        break;
                    case FxKind.Puddle:
                        // 확 퍼졌다가 끝에 말라 사라진다
                        float wide = f.size * Mathf.Min(1f - Mathf.Pow(1f - Mathf.Clamp01(f.age * 6f), 3f), (1f - u) * 3f);
                        f.t.localScale = new Vector3(wide, 0.02f, wide);
                        break;
                    case FxKind.Spark:
                        f.velocity += Vector3.down * 16f * dt;
                        f.t.position += f.velocity * dt;
                        f.t.localScale = Vector3.one * (f.size * (1f - u));
                        break;
                }
            }
        }

        // 탄이 닿은 자리의 불꽃. 적이 살아 있으면 잠깐 하얗게 번쩍인다
        void Land(Fx f)
        {
            if (f.kind == FxKind.Tracer)
            {
                Spawn(FxKind.Flash, f.to, 0.07f, 0.5f, FlashColor);
                Sparks(f.to, 2, 5f, f.target != null ? GooColor : TracerColor);
            }
            else if (f.kind == FxKind.Shell)
            {
                Spawn(FxKind.Flash, f.to, 0.18f, 1.5f, f.color);
                Sparks(f.to, 6, 7f, f.color);
            }
            else
            {
                if (f.kind == FxKind.Ore) Sparks(f.to, 2, 2.5f, f.color);
                return;
            }
            float power = f.kind == FxKind.Shell ? 1f : 0.3f * f.size;
            if (f.target != null) HitMonster(f.target, f.from, power);
            if (f.mech != null) HitMech(f.mech, f.from, 0.6f);
        }
    }
}
