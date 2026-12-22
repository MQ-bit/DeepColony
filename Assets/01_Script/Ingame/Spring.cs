using UnityEngine;

namespace DeepColony.Game
{
    // 밀렸다가 살짝 지나쳐 제자리로 돌아오는 값. 맞고 쏘는 반응을 다른 동작 위에 겹칠 때 쓴다.
    public struct Spring
    {
        const float Stiffness = 320f, Damping = 17f;
        public Vector3 value;
        Vector3 velocity;

        /// <summary>reach는 가장 멀리 밀리는 거리에 가깝다.</summary>
        public void Kick(Vector3 reach) => velocity += reach * 28f;

        public void Step(float dt)
        {
            // 프레임이 길 때 한 번에 계산하면 덜 밀리거나 발산해서 잘게 나눈다
            dt = Mathf.Min(dt, 0.1f);
            int steps = Mathf.CeilToInt(dt * 120f);
            for (int i = 0; i < steps; i++)
            {
                velocity += (-Stiffness * value - Damping * velocity) * (dt / steps);
                value += velocity * (dt / steps);
            }
        }
    }
}
