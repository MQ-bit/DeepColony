using UnityEngine;

namespace DeepColony.Game
{
    public sealed class MechRig : MonoBehaviour
    {
        public enum Role { Rifle, Shield, Flame }
        public enum Motion { Idle, Move, Attack, Hit, Death }
        public Role role;
        public Transform turret, cabin, port, starboard;
        public Transform[] legs, effects, links;
        Vector3 bodyRest, headRest, leftRest, rightRest;
        Quaternion leftAngle, rightAngle;
        Vector3[] feet;
        float cycle, elapsed, gait;
        readonly float[] recoil = new float[2];
        Spring jolt;
        bool live;
        int steps;
        public Motion Current { get; private set; }
        public bool Acting => Current != Motion.Idle;
        /// <summary>게임에서 실제로 걸은 거리. walking이면 데모 왕복 대신 이 값으로 다리와 궤도를 움직인다.</summary>
        public bool walking;
        public float odometer;
        /// <summary>다리가 보는 쪽에서 상체가 돌아간 각도(도). 시연에서는 0이다.</summary>
        public float aim;
        Quaternion Yaw => Quaternion.Euler(0, aim, 0);
        /// <summary>총력전으로 달아오른 정도(0~1). 총구 불꽃과 화염이 그만큼 굵어진다.</summary>
        public float heat;

        void Awake()
        {
            bodyRest = turret.localPosition;
            headRest = cabin.localPosition;
            leftRest = port.localPosition;
            rightRest = starboard.localPosition;
            leftAngle = port.localRotation;
            rightAngle = starboard.localRotation;
            feet = new Vector3[legs.Length];
            for (int i = 0; i < feet.Length; i++) feet[i] = legs[i].localPosition;
        }

        /// <summary>실제로 쏜 순간의 반동. 게임에서 부르면 시연용 반복 반동 대신 이것만 쓴다.</summary>
        public void Recoil(int side)
        {
            live = true;
            recoil[side] = 1f;
        }

        /// <summary>push(로컬) 쪽으로 몸이 밀렸다 돌아온다. 사격이나 걷기 위에 겹친다.</summary>
        public void Jolt(Vector3 push) => jolt.Kick(push * 0.3f);

        /// <summary>발을 디딘 순간 한 번만 true.</summary>
        public bool TakeStep()
        {
            int now = (int)(odometer / transform.localScale.x / 0.84f);
            bool landed = now != steps;
            steps = now;
            return landed && walking;
        }

        public void Demonstrate() => Play(Motion.Attack);

        public void Play(Motion motion)
        {
            Current = motion;
            elapsed = 0;
            if (links != null) Roll(links, 0);
            Pose();
        }

        public static float Duration(Motion motion) => motion switch
        {
            Motion.Move => 2.6f,
            Motion.Attack => 2,
            Motion.Hit => 0.86f,
            Motion.Death => 2.25f,
            _ => 0
        };

        // 시연용 왕복 거리. 실제 이동은 루트의 소유자가 처리한다.
        public static float Travel(float seconds) =>
            0.45f * (1 - Mathf.Cos(Mathf.Clamp01(seconds / Duration(Motion.Move)) * 2 * Mathf.PI));

        void Update()
        {
            cycle += Time.deltaTime;
            elapsed += Time.deltaTime;
            gait = Mathf.MoveTowards(gait, walking ? 1f : 0f, Time.deltaTime * 5f);
            jolt.Step(Time.deltaTime);
            // 여럿에게 한꺼번에 맞아도 상체가 뒤집히지 않게 한다
            jolt.value = Vector3.ClampMagnitude(jolt.value, 0.35f);
            for (int i = 0; i < 2; i++) recoil[i] = Mathf.MoveTowards(recoil[i], 0f, Time.deltaTime * (role == Role.Shield ? 3.5f : 5.5f));
            if (Acting && Current != Motion.Death && elapsed >= Duration(Current)) { Play(Motion.Idle); return; }
            Pose();
        }

        // 직선 두 구간과 반원 두 개를 같은 선속도로 순환한다.
        public static void Roll(Transform[] track, float distance)
        {
            const float radius = 0.306f, straight = 1.42f, arc = Mathf.PI * radius;
            const float length = 2 * (straight + arc);
            for (int i = 0; i < track.Length; i++)
            {
                float d = Mathf.Repeat(distance + length * i / track.Length, length);
                bool bottom = d >= straight + arc;
                if (bottom) d -= straight + arc;
                float bend = Mathf.Max(0, d - straight) / radius;
                float z = Mathf.Min(d, straight) - straight / 2 + radius * Mathf.Sin(bend);
                float sign = bottom ? -1 : 1;
                track[i].SetLocalPositionAndRotation(
                    new Vector3(0, 0.375f + sign * radius * Mathf.Cos(bend), sign * z),
                    Quaternion.Euler(bend * Mathf.Rad2Deg + (bottom ? 180 : 0), 0, 0));
            }
        }

        void Pose()
        {
            float t = elapsed;
            bool roaming = gait > 0f, moving = roaming || Current == Motion.Move;
            // 실제 이동은 시연보다 빨라서 보폭을 늘려야 발을 덜덜 구르지 않는다
            float stride = roaming ? 1.68f : 0.84f;
            float travel = roaming ? odometer / transform.localScale.x : moving ? Travel(t) / transform.localScale.x : 0;
            float speed = roaming ? gait : moving ? Mathf.Sin(2 * Mathf.PI * t / Duration(Motion.Move)) : 0;
            float step = travel * 2 * Mathf.PI / stride;
            float sway = Mathf.Sin(step) * Mathf.Abs(speed);
            float idle = Mathf.Sin(cycle * 1.85f);
            float active = Current == Motion.Attack ? Mathf.SmoothStep(0, 1, Mathf.Min(t * 4, (2 - t) * 3)) : 0;
            float hit = Current == Motion.Hit ? Mathf.Sin(t * 22) * Mathf.Exp(-6 * t) : 0;
            float bob = role == Role.Shield ? 0.017f * Mathf.Sin(travel * 9) * Mathf.Abs(speed) : 0.07f * Mathf.Abs(sway);
            float sweep = role == Role.Flame ? 16 * Mathf.Sin(t * 4.7f) * active : 0;
            turret.SetLocalPositionAndRotation(bodyRest + new Vector3(0.045f * sway,
                idle * 0.022f - active * 0.055f + bob - 0.09f * hit, -0.26f * hit) + jolt.value + Yaw * Vector3.back * (role == Role.Shield ? 0.34f * recoil[0] * recoil[0] : 0f),
                // 걷는 기울기와 밀림은 다리 기준이라 상체를 먼저 돌리고 그 위에 기울인다
                Quaternion.Euler(7 * speed - 21 * hit + 70f * jolt.value.z, sweep + 4 * sway, 12 * hit - 4 * sway - 70f * jolt.value.x) * Yaw);
            cabin.SetLocalPositionAndRotation(headRest, Quaternion.Euler(2 * idle - 14 * hit,
                Mathf.Sin(cycle * 1.15f) * 8 * (1 - active), 0));
            if (links != null && links.Length > 0 && moving) Roll(links, travel);
            for (int i = 0; i < feet.Length; i++)
            {
                var foot = feet[i];
                foot.x += Mathf.Sign(foot.x) * 0.11f * active;
                // 4족은 대각선 두 다리를 한 쌍으로 묶는다.
                int pair = (i ^ (i >> 1)) & 1;
                float phase = Mathf.Repeat(travel / stride + pair * 0.5f + 0.25f, 1);
                float lift = Mathf.Max(0, Mathf.Sin((phase - 0.5f) * 2 * Mathf.PI));
                foot.z += (Mathf.Abs(phase - 0.5f) - 0.25f) * stride;
                foot.y += moving ? 0.165f * lift : 0;
                legs[i].localPosition = Vector3.Lerp(feet[i], foot, moving ? Mathf.Clamp01(Mathf.Abs(speed) * 4) : 1);
            }
            for (int i = 0; i < 2; i++)
            {
                var arm = i == 0 ? port : starboard;
                var rest = i == 0 ? leftRest : rightRest;
                var angle = i == 0 ? leftAngle : rightAngle;
                float phase = Mathf.Repeat(t * 3.8f + i * 0.5f, 1);
                if (role == Role.Shield)
                {
                    arm.localPosition = rest + new Vector3((i == 0 ? 1 : -1) * 0.053f, -0.205f, 0.22f) * active;
                    arm.localRotation = Quaternion.Slerp(angle, Quaternion.identity, active);
                    continue;
                }
                float kick = role != Role.Rifle ? 0 : live ? 2f * recoil[i] * recoil[i] : active * Mathf.Pow(1 - phase, 4);
                arm.localPosition = rest - Vector3.forward * (kick * 0.19f);
                arm.localRotation = angle * Quaternion.Euler(3 * idle * (1 - active) - kick * 6
                    + (i == 0 ? 1 : -1) * 10 * sway, 0, 0);
                bool lit = active > 0.15f && (live ? recoil[i] > (role == Role.Flame ? 0f : 0.65f) : role == Role.Flame || phase < 0.25f);
                var effect = effects[i];
                if (effect.gameObject.activeSelf != lit) effect.gameObject.SetActive(lit);
                if (lit) effect.localScale = new Vector3(1 + 0.6f * heat, 1 + 0.6f * heat, active * (1 + 0.22f * Mathf.Sin(cycle * 47 + i)));
            }
            if (Current == Motion.Death) BreakApart(t);
        }

        void BreakApart(float t)
        {
            float drop = Mathf.Clamp01(t / 0.49f);
            turret.SetLocalPositionAndRotation(bodyRest + Yaw * new Vector3(0, -0.29f, -0.21f) * (drop * drop),
                Yaw * Quaternion.Euler(-19 * drop, 0, 15 * drop));
            Toss(cabin, headRest, new Vector3(-0.55f, 0.36f, -1.23f), 1.02f, 95, t);
            float reach = role == Role.Shield ? 1.24f : 1.42f;
            float floor = role == Role.Shield ? 0.66f : 0.43f;
            Toss(port, leftRest, new Vector3(-reach, floor, 0.22f), 0.73f, 90, t);
            Toss(starboard, rightRest, new Vector3(reach, floor, -0.18f), 0.87f, -90, t);
        }

        void Toss(Transform part, Vector3 rest, Vector3 end, float duration, float roll, float t)
        {
            float u = Mathf.Clamp01(t / duration);
            float bounce = Mathf.Clamp01((t - duration) / 0.29f);
            Vector3 p = Vector3.Lerp(bodyRest + rest, end, u);
            p.y += 3.1f * u * (1 - u) + 0.47f * bounce * (1 - bounce);
            part.SetPositionAndRotation(transform.TransformPoint(Yaw * p),
                transform.rotation * Yaw * Quaternion.Euler(0, -0.18f * roll * u, roll * u));
        }
    }
}
