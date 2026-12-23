using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 몬스터 절차적 동작. 로컬 +Z가 정면이고, 발 위치가 원점이다.
    public sealed class MonsterRig : MonoBehaviour
    {
        public enum Motion { Idle, Attack, Death }

        public MonsterType kind;
        public Transform pivot, body, head, jaw, eyes;
        public Transform[] arms, legs;
        [Tooltip("침이나 물기가 나가는 자리")]
        public Transform mouth;
        [Tooltip("등껍질까지의 높이. 죽을 때 뒤집힌 채 바닥에 닿게 한다. Flapper는 떨어지는 높이다")]
        public float height = 1f;

        // 인덱스 = MonsterType
        static readonly float[] AttackTime = { 0.5f, 1.1f, 1.3f, 0.9f };
        static readonly float[] Stride = { 0.7f, 0.75f, 1.6f, 2.4f };
        static readonly float[] Hop = { 0.16f, 0.1f, 0.06f, 0f };
        static readonly float[] Reach = { 0.24f, 0.14f, 0.3f, 0.3f };
        // 맞았을 때 밀리는 정도와 죽을 때 날아가는 거리
        static readonly float[] Lightness = { 1f, 0.6f, 0.2f, 0.9f };
        public static readonly float[] FlingReach = { 1.7f, 1f, 0.3f, 1.4f };
        const float StrikeAt = 0.55f;
        public const float DeathTime = 1.5f;

        public Motion Current { get; private set; }
        /// <summary>걸은 거리로 다리를 움직여 발이 미끄러지지 않게 한다.</summary>
        public bool walking;
        public float odometer;

        Vector3 bodyRest, eyesRest, jawScale;
        Quaternion jawRest;
        Quaternion[] armRest;
        Vector3[] feet;
        float cycle, elapsed, gait, flinch;
        bool struck, strike;
        Spring knock;
        Vector3 fling;
        float lift;
        float hold;
        int steps;

        void Awake()
        {
            bodyRest = body.localPosition;
            eyesRest = eyes.localScale;
            jawRest = jaw.localRotation;
            jawScale = jaw.localScale;
            armRest = System.Array.ConvertAll(arms, a => a.localRotation);
            feet = System.Array.ConvertAll(legs, l => l.localPosition);
            // 같은 종이 한 몸처럼 숨 쉬고 깜박이지 않게 한다
            cycle = Random.value * 10f;
        }

        public void Play(Motion motion)
        {
            Current = motion;
            elapsed = 0f;
            struck = strike = false;
            if (motion == Motion.Death) flinch = 1f;
            pivot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            pivot.localScale = Vector3.one;
        }

        /// <summary>맞았을 때 몸을 움찔한다. 다른 동작 위에 겹친다.</summary>
        public void Flinch() => flinch = 1f;

        /// <summary>push(로컬) 쪽으로 밀렸다 돌아온다. 무거운 종은 덜 밀린다.</summary>
        public void Knock(Vector3 push)
        {
            knock.Kick(push * (0.7f * Lightness[(int)kind]));
            if (push.sqrMagnitude > 0.5f) Hold(0.05f);
        }

        /// <summary>이 개체의 동작만 잠깐 멈춰 충격을 강조한다.</summary>
        public void Hold(float seconds) => hold = Mathf.Max(hold, seconds);

        /// <summary>죽으면서 travel(로컬)만큼 날아간다. blasted면 멀리 갈수록 높이 솟는다.</summary>
        public void Fling(Vector3 travel, bool blasted)
        {
            fling = travel;
            lift = blasted ? 0.5f * new Vector2(travel.x, travel.z).magnitude : 0f;
        }

        /// <summary>발을 디딘 순간 한 번만 true.</summary>
        public bool TakeStep()
        {
            int now = (int)(odometer / Stride[(int)kind]);
            bool landed = now != steps;
            steps = now;
            return landed && walking;
        }

        /// <summary>공격이 닿는 순간 한 번만 true.</summary>
        public bool TakeStrike()
        {
            bool hit = strike;
            strike = false;
            return hit;
        }

        void Update() => Step(Time.deltaTime);

        public void Step(float dt)
        {
            if (hold > 0f && Current != Motion.Death)
            {
                hold -= dt;
                return;
            }
            cycle += dt;
            elapsed += dt;
            knock.Step(dt);
            // 집중 사격을 받아도 규칙 위치에서 멀리 떨어져 보이지 않게 한다
            knock.value = Vector3.ClampMagnitude(knock.value, 0.7f * Lightness[(int)kind]);
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 5f);
            gait = Mathf.MoveTowards(gait, walking && Current != Motion.Death ? 1f : 0f, dt * 6f);
            if (Current == Motion.Attack)
            {
                float u = elapsed / AttackTime[(int)kind];
                if (!struck && u >= StrikeAt) struck = strike = true;
                if (u >= 1f) Current = Motion.Idle;
            }
            Pose();
        }

        // 뒤로 젖혔다가(-1) 순식간에 앞으로 뻗고(1) 천천히 돌아온다
        static float Lunge(float u)
        {
            if (u < 0.42f) return -Mathf.SmoothStep(0f, 1f, u / 0.42f);
            if (u < StrikeAt) return Mathf.Lerp(-1f, 1f, (u - 0.42f) / (StrikeAt - 0.42f));
            return 1f - Mathf.SmoothStep(0f, 1f, (u - StrikeAt) / (1f - StrikeAt));
        }

        void Pose()
        {
            int k = (int)kind;
            float phase = odometer / Stride[k] * Mathf.PI;
            float sway = Mathf.Sin(phase) * gait, hop = Mathf.Abs(Mathf.Sin(phase)) * gait;
            float breath = Mathf.Sin(cycle * 3.4f);
            float lunge = Current == Motion.Attack ? Lunge(elapsed / AttackTime[k]) : 0f;
            float windup = Mathf.Max(0f, -lunge), thrust = Mathf.Max(0f, lunge);
            // 내려다보는 화면에서는 키보다 폭이 잘 보여서, 맞는 순간 눌려 옆으로 퍼지게 한다
            float squash = (0.15f + 0.2f * Lightness[k]) * flinch * Mathf.Cos((1f - flinch) * 9f);

            // 부피를 지키며 늘었다 눌렸다 해야 말랑해 보인다
            float stretch = Mathf.Max(0.55f, 1f + 0.035f * breath + 0.14f * (hop - 0.5f * gait) + 0.16f * windup - 0.2f * thrust - squash);
            float wide = 1f / Mathf.Sqrt(stretch);
            body.localScale = new Vector3(wide, stretch, wide);
            body.localPosition = bodyRest + new Vector3(0f, Hop[k] * hop, Reach[k] * (thrust - 0.6f * windup));
            float tilt = kind == MonsterType.Stomper ? 13f : 20f;
            body.localRotation = Quaternion.Euler(tilt * lunge, 0f, 7f * sway);
            head.localRotation = Quaternion.Euler(3f * breath - 0.6f * tilt * lunge,
                10f * Mathf.Sin(cycle * 0.9f) * (1f - gait) * (1f - windup - thrust), -9f * sway);

            // 스피터의 jaw는 주둥이라 벌리지 않고 부풀렸다 쏜다
            if (kind == MonsterType.Spitter) jaw.localScale = jawScale * (1f + 0.4f * windup - 0.25f * thrust);
            else jaw.localRotation = jawRest * Quaternion.Euler(38f * windup + 9f * hop + 2f * (1f + breath), 0f, 0f);

            if (kind == MonsterType.Flapper) Flap(windup, thrust);
            else for (int i = 0; i < arms.Length; i++)
            {
                float side = i == 0 ? -1f : 1f;
                float swing = kind == MonsterType.Stomper ? -75f * windup + 30f * thrust : -50f * windup + 25f * thrust;
                arms[i].localRotation = armRest[i] * Quaternion.Euler(swing + 14f * side * sway + 4f * breath, 0f, 0f);
            }

            bool blink = Mathf.Repeat(cycle, 3.3f) < 0.13f || flinch > 0.5f;
            float open = Current == Motion.Death ? 0.16f : blink ? 0.12f : 1f + 0.18f * windup;
            eyes.localScale = new Vector3(eyesRest.x, eyesRest.y * open, eyesRest.z);

            for (int i = 0; i < legs.Length; i++)
            {
                // 네 다리는 대각선끼리, 두 다리는 번갈아 딛는다
                float a = phase + ((i ^ (i >> 1)) & 1) * Mathf.PI;
                legs[i].localPosition = feet[i] + new Vector3(0f,
                    Stride[k] * 0.22f * Mathf.Max(0f, Mathf.Sin(a)), -Stride[k] * 0.25f * Mathf.Cos(a)) * gait;
                legs[i].localRotation = Quaternion.identity;
            }
            if (Current != Motion.Death)
            {
                pivot.localPosition = new Vector3(knock.value.x, 0f, knock.value.z);
                pivot.localRotation = Quaternion.Euler(45f * knock.value.z, 0f, -45f * knock.value.x);
                return;
            }
            if (kind == MonsterType.Flapper) Crash(elapsed / DeathTime);
            else Topple(elapsed / DeathTime);
            float air = Mathf.Clamp01(elapsed / (0.55f + 0.15f * lift)), rest = 1f - air;
            pivot.localPosition += fling * (1f - rest * rest) + Vector3.up * (4f * lift * air * rest);
            // Flapper는 Crash에서 이미 돌며 떨어진다
            if (lift > 1f && kind != MonsterType.Flapper)
                pivot.RotateAround(pivot.TransformPoint(Vector3.up * (0.5f * height)), transform.TransformDirection(Vector3.Cross(Vector3.up, fling)), 360f * air);
        }

        // arms가 날개다. 날개를 내리칠 때 몸이 떠오르고, 나아갈 때는 앞으로 기운다
        void Flap(float windup, float thrust)
        {
            float beat = cycle * 10f;
            body.localPosition += Vector3.up * (0.1f * Mathf.Sin(beat + 2.4f));
            body.localRotation *= Quaternion.Euler(14f * gait, 0f, 0f);
            for (int i = 0; i < arms.Length; i++)
                arms[i].localRotation = armRest[i] * Quaternion.Euler(0f, 0f, (i == 0 ? -1f : 1f) * (34f * Mathf.Sin(beat) + 8f + 30f * windup - 40f * thrust));
        }

        // 힘이 풀려 빙글 돌며 떨어진 뒤 납작해진다
        void Crash(float u)
        {
            float fall = Mathf.Clamp01(u / 0.4f);
            fall *= fall;
            float flat = Mathf.SmoothStep(0f, 1f, (u - 0.8f) / 0.2f), squash = 1f - 0.94f * flat;
            pivot.localScale = new Vector3(1f + 0.35f * flat, squash, 1f + 0.35f * flat);
            pivot.localPosition = Vector3.down * (height * fall * squash);
            body.localRotation = Quaternion.Euler(0f, 0f, 540f * fall);
            for (int i = 0; i < arms.Length; i++)
                arms[i].localRotation = armRest[i] * Quaternion.Euler(0f, 0f, (i == 0 ? -1f : 1f) * Mathf.Lerp(50f, -12f, fall));
        }

        // 튀어 올라 뒤집힌 뒤 다리를 버둥거리다 납작해진다
        void Topple(float u)
        {
            float flip = Mathf.SmoothStep(0f, 1f, u / 0.32f);
            float flat = Mathf.SmoothStep(0f, 1f, (u - 0.8f) / 0.2f);
            pivot.localRotation = Quaternion.Euler(0f, 0f, 180f * flip);
            pivot.localPosition = Vector3.up * (height * (flip + 0.7f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u / 0.32f))) * (1f - 0.94f * flat));
            pivot.localScale = new Vector3(1f + 0.35f * flat, 1f - 0.94f * flat, 1f + 0.35f * flat);
            float kick = flip * (1f - Mathf.Clamp01((u - 0.5f) / 0.25f));
            for (int i = 0; i < legs.Length; i++)
                legs[i].localRotation = Quaternion.Euler(35f * kick * Mathf.Sin(elapsed * 26f + i * 1.9f), 0f, 0f);
        }
    }
}
