using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewKit;

namespace DeepColony.Game
{
    // 레이저포의 조준과 광선. 피해는 규칙이 주므로 여기서는 보이는 것만 다룬다
    public class LaserView
    {
        const float TurnSpeed = 300f, ReachSpeed = 40f, Aimed = 6f, RiseTime = 0.15f, FadeTime = 0.2f;
        static readonly Color HaloColor = new Color(0.35f, 0.85f, 1f, 0.8f), CoreColor = new Color(0.9f, 1f, 1f, 0.95f);
        static readonly Color SparkColor = new Color(0.6f, 2f, 2.8f), SmokeColor = new Color(0.35f, 0.33f, 0.36f, 0.35f);

        class Beam
        {
            public LineRenderer line;
            public float power, reach, height;
            public Vector3 hit;
        }

        readonly ViewStage stage;
        readonly FxPool fx;
        readonly AirFx air;
        readonly MonsterView monsters;
        readonly Dictionary<Building, Beam> beams = new Dictionary<Building, Beam>();

        public LaserView(ViewStage stage, FxPool fx, AirFx air, MonsterView monsters)
        {
            this.stage = stage;
            this.fx = fx;
            this.air = air;
            this.monsters = monsters;
        }

        public void Sync(Building b, Transform head, Enemy target)
        {
            if (!Application.isPlaying) return;
            if (!beams.TryGetValue(b, out var beam)) beams[b] = beam = new Beam { line = CreateLine() };
            float dt = Time.deltaTime;
            bool aimed = false;
            if (target != null)
            {
                var goal = monsters.AimPoint(target);
                var flat = V(goal.x - head.position.x, goal.z - head.position.z);
                var facing = Quaternion.LookRotation(flat);
                head.rotation = Quaternion.RotateTowards(head.rotation, facing, TurnSpeed * dt);
                aimed = Quaternion.Angle(head.rotation, facing) < Aimed;
                bool lit = beam.power > 0f;
                beam.reach = lit ? Mathf.MoveTowards(beam.reach, flat.magnitude, ReachSpeed * dt) : flat.magnitude;
                beam.height = lit ? Mathf.MoveTowards(beam.height, goal.y, ReachSpeed * dt) : goal.y;
            }
            // 켜진 채 표적이 바뀌면 끄지 않고 다음 적까지 훑는다
            bool firing = target != null && MonsterBattle.CanBeam(b) && (aimed || beam.power > 0f);
            beam.power = Mathf.MoveTowards(beam.power, firing ? 1f : 0f, dt / (firing ? RiseTime : FadeTime));
            beam.line.enabled = beam.power > 0f;
            if (beam.power <= 0f) return;

            var muzzle = head.TransformPoint(BuildingModels.LaserMuzzle);
            if (firing)
            {
                beam.hit = head.position + head.forward * beam.reach;
                beam.hit.y = beam.height;
            }
            bool strong = b.level > 1;
            float width = (strong ? 2.1f : 1.4f) * beam.power;
            beam.line.SetPosition(0, muzzle);
            beam.line.SetPosition(1, beam.hit);
            beam.line.widthMultiplier = width;
            beam.line.startColor = beam.line.endColor = new Color(1f, 1f, 1f, beam.power);
            if (!firing) return;

            float seed = b.id * 0.037f;
            if (Every(0.05f, seed))
            {
                air.Glow(muzzle, Vector3.zero, width * 1.1f, 0.16f, HaloColor);
                air.Glow(beam.hit, Vector3.zero, width * 1.4f, 0.18f, HaloColor);
                air.Glow(beam.hit, Vector3.zero, width * 0.8f, 0.14f, CoreColor);
            }
            if (Every(0.1f, seed)) fx.Sparks(beam.hit, strong ? 3 : 2, 7f, SparkColor, (muzzle - beam.hit).normalized * 3f);
            if (Every(0.18f, seed))
            {
                SoundManager.Play(Sfx.Kestrel);
                if (aimed) fx.HitMonster(target, muzzle, 0.15f);
            }
            if (Every(0.22f, seed)) air.Smoke(beam.hit, Vector3.up * 1.6f, 1.1f, 0.9f, SmokeColor);
        }

        public void Forget(System.Predicate<Building> gone)
        {
            foreach (var b in new List<Building>(beams.Keys))
                if (gone(b)) { Kill(beams[b].line.gameObject); beams.Remove(b); }
        }

        LineRenderer CreateLine()
        {
            var line = new GameObject("Beam").AddComponent<LineRenderer>();
            line.transform.SetParent(stage.Surface, false);
            line.sharedMaterial = Resources.Load<Material>("Beam");
            line.textureMode = LineTextureMode.Tile;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }
    }
}
