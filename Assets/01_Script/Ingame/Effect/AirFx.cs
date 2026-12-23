using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewKit;

namespace DeepColony.Game
{
    // 연기와 불빛 파티클. 시설마다 파티클을 두면 드로우콜이 시설 수만큼 늘어서 한 덩어리씩으로 모은다
    public class AirFx
    {
        readonly ViewStage stage;

        readonly ParticleSystem smoke, glow, flame;

        public AirFx(ViewStage stage)
        {
            this.stage = stage;
            if (!Application.isPlaying) return;
            smoke = Create("Smoke", 0.45f, 1.5f, 0f);
            glow = Create("Glow", 1f, 0.25f, -50f);
            // 불길은 날아가며 부풀어야 하고, 많이 뿜어도 다른 불빛의 자리를 뺏지 않아야 한다
            flame = Create("Flame", 0.4f, 1.6f, -40f);
        }

        /// <summary>편집 모드 미리보기에는 파티클이 없다.</summary>
        public bool Ready => smoke != null;
        public int GlowCount => glow.particleCount;
        public int FlameCount => flame.particleCount;

        public void Smoke(Vector3 at, Vector3 velocity, float size, float life, Color color)
        {
            // 파티클은 조명을 받지 않아 밤에 연기만 하얗게 뜬다
            color = Color.Lerp(new Color(0.08f, 0.09f, 0.14f, color.a), color, Mathf.Lerp(0.3f, 1f, Sky.Daylight));
            Blow(smoke, at, velocity, size, life, color);
        }

        public void Glow(Vector3 at, Vector3 velocity, float size, float life, Color color) => Blow(glow, at, velocity, size, life, color);

        public void Flame(Vector3 at, Vector3 velocity, float size, float life, Color color) => Blow(flame, at, velocity, size, life, color);

        static void Blow(ParticleSystem air, Vector3 at, Vector3 velocity, float size, float life, Color color)
        {
            air.Emit(new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = size,
                startLifetime = life,
                startColor = color,
                rotation = Random.Range(0f, 360f),
            }, 1);
        }

        public ParticleSystem Create(string name, float sizeFrom, float sizeTo, float sortingFudge)
        {
            var go = new GameObject(name);
            go.transform.SetParent(stage.Root, false);
            var air = go.AddComponent<ParticleSystem>();
            var main = air.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            var emission = air.emission;
            emission.enabled = false;
            var shape = air.shape;
            shape.enabled = false;
            var sizes = air.sizeOverLifetime;
            sizes.enabled = true;
            sizes.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, sizeFrom, 1f, sizeTo));
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            var colors = air.colorOverLifetime;
            colors.enabled = true;
            colors.color = fade;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GlowMaterial;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.sortingFudge = sortingFudge;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return air;
        }
    }
}
