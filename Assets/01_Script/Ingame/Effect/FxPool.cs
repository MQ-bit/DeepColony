using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 탄, 불꽃, 파편. 화면 효과만 그린다. 피해는 GameSession이 초당 피해로 계산하므로 탄이 빗나가도 결과는 같다.
    // 새 셰이더 없이 기본 도형 재질에 색만 입혀야 Web 빌드에서 빠지지 않는다.
    public class FxPool
    {
        readonly ViewStage stage;
        readonly AirFx air;

        // 유닛이 모이면 불빛이 겹쳐 땅과 몬스터를 덮으므로 반만 비치게 한다
        static readonly Color HeatHaze = new Color(HeatColor.r, HeatColor.g, HeatColor.b, 0.5f);

        public const float TracerSpeed = 70f;
        public const int BusyFx = 400;

        /// <summary>맞은 쪽의 반응. 효과는 유닛과 본부를 모르므로 MonsterView, MechView, HqView가 채운다.</summary>
        public System.Action<Enemy, Vector3, float> HitMonster;
        public System.Action<Mech, Vector3, float> HitMech;
        public System.Action<Vector3, float> HitHq;

        readonly List<Fx> fxLive = new List<Fx>();
        readonly List<Fx> fxFree = new List<Fx>();

        public int Live => fxLive.Count;

        public FxPool(ViewStage stage, AirFx air)
        {
            this.stage = stage;
            this.air = air;
        }

        /// <summary>총력전 동안에만 보이는 뜨거운 불빛.</summary>
        public void Flare(Vector3 at, float size, float life)
        {
            if (stage.Heat > 0f) air.Glow(at, Vector3.zero, size * stage.Heat, life, HeatHaze);
        }

        static float FlareSize(Fx f) => f.kind == FxKind.Shell ? 5f : 1.8f + 0.5f * f.size;

        /// <summary>총력전 동안 몸에서 새는 열기. 켠 순간에는 크게 터지고 그 뒤로는 맥박처럼 뛴다. 매 프레임 부른다.</summary>
        public void Overheat(Vector3 at, float size, float seed)
        {
            if (stage.Heat <= 0f) return;
            if (stage.Ignited)
            {
                Flare(at, size * 1.5f, 0.5f);
                for (int i = 0; i < 6; i++) air.Glow(at, Quaternion.Euler(0f, 60f * i, 0f) * Vector3.forward * size + Vector3.up * 4f, 0.8f, 0.5f, TracerColor);
            }
            if (Every(0.2f, seed)) Flare(at, size, 0.4f);
            // 불티가 파티클 자리를 다 채우면 폭발이 나오지 못한다
            if (Every(0.22f, seed) && air.GlowCount < 900) air.Glow(at + Random.insideUnitSphere * (size * 0.2f), Vector3.up * Random.Range(2.5f, 4.5f), 0.6f * stage.Heat, 0.6f, TracerColor);
        }

        public Fx Shoot(FxKind kind, Vector3 from, Vector3 to, float speed, Enemy target, Color color, float size)
        {
            // 적을 겨눈 탄은 모두 총력전에 강해지는 포탑, 메카, 본부포가 쏜 것이다
            float heat = target != null ? stage.Heat : 0f;
            var f = Spawn(kind, from, Mathf.Max(0.04f, Vector3.Distance(from, to) / speed), size, heat > 0f ? HotShot : color);
            f.from = from;
            f.to = to;
            f.target = target;
            if (kind == FxKind.Tracer)
            {
                f.t.rotation = Quaternion.LookRotation(to - from);
                float thick = 0.13f * (1f + 0.6f * heat);
                f.t.localScale = new Vector3(thick, thick, 1.1f) * size;
            }
            else if (kind == FxKind.Shell) f.t.localScale *= 1f + 0.6f * heat;
            if (heat > 0f) Flare(from, FlareSize(f), 0.12f);
            return f;
        }

        public void Sparks(Vector3 at, int count, float speed, Color color, Vector3 push = default)
        {
            if (fxLive.Count > BusyFx) count = Mathf.Min(count, 1);
            for (int i = 0; i < count; i++)
            {
                var f = Spawn(FxKind.Spark, at, Random.Range(0.35f, 0.6f), Random.Range(0.16f, 0.3f), color);
                f.velocity = (Random.onUnitSphere + Vector3.up * 1.2f).normalized * speed * Random.Range(0.5f, 1f) + push;
                f.t.rotation = Random.rotation;
            }
        }

        public Fx Spawn(FxKind kind, Vector3 at, float life, float size, Color color)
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
                var shape = kind == FxKind.Tracer || kind == FxKind.Spark || kind == FxKind.Ore ? PrimitiveType.Cube : kind == FxKind.Puddle || kind == FxKind.Missile ? PrimitiveType.Cylinder : PrimitiveType.Sphere;
                var go = Prim(shape, stage.Surface, at, Vector3.one, color);
                go.name = kind.ToString();
                Kill(go.GetComponent<Collider>());
                var r = go.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                f = new Fx { kind = kind, t = go.transform, r = r };
            }
            f.t.gameObject.SetActive(true);
            f.r.sharedMaterial = Recolored(PlainMaterial(), color);
            f.color = color;
            f.t.position = f.from = f.to = at;
            f.t.localScale = Vector3.one * size;
            f.velocity = Vector3.zero;
            f.target = null;
            f.mech = null;
            f.hq = false;
            f.age = 0f;
            f.life = life;
            f.size = size;
            fxLive.Add(f);
            return f;
        }

        public void Update()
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
                    case FxKind.Missile:
                        // velocity는 여러 발이 부채처럼 벌어졌다가 모이는 폭이다
                        var bulge = Vector3.up * Mathf.Min(Vector3.Distance(f.from, f.to) * 2.4f, 56f) + f.velocity;
                        f.t.position = Vector3.Lerp(f.from, f.to, u) + bulge * (u * (1f - u));
                        f.t.rotation = Quaternion.FromToRotation(Vector3.up, f.to - f.from + bulge * (1f - 2f * u));
                        f.t.localScale = new Vector3(0.34f, 0.75f, 0.34f) * f.size;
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
                Spawn(FxKind.Flash, f.to, 0.07f, 0.35f + 0.2f * f.size, FlashColor);
                Sparks(f.to, 2, 5f, f.target != null ? GooColor : TracerColor);
            }
            else if (f.kind == FxKind.Shell)
            {
                Spawn(FxKind.Flash, f.to, 0.18f, 1.5f, f.color);
                Sparks(f.to, 6, 7f, f.color);
                if (f.target != null) SoundManager.Play(Sfx.ShellHit);
            }
            else
            {
                if (f.kind == FxKind.Ore) Sparks(f.to, 2, 2.5f, f.color);
                return;
            }
            float power = f.kind == FxKind.Shell ? 1f : 0.3f * f.size;
            if (f.target != null)
            {
                HitMonster(f.target, f.from, power * (1f + 0.6f * stage.Heat));
                Flare(f.to, FlareSize(f), 0.18f);
            }
            if (f.mech != null) HitMech(f.mech, f.from, 0.6f);
            if (f.hq) HitHq(f.from, 0.5f);
        }
    }
}
