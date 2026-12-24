using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 전장 위로 떠오르는 숫자의 움직임. 톡 튀어나와 옆으로 흩어지며 뜬다
    public static class FloatMotion
    {
        const float Pop = 0.07f, Settle = 0.12f, Overshoot = 1.45f, FadeFrom = 0.6f;

        /// <summary>age는 태어난 뒤 지난 초, drift는 옆으로 흩어지는 픽셀.</summary>
        public static void Pose(VisualElement e, Vector2 at, float age, float life, float rise, float drift = 0f, float size = 1f)
        {
            float u = age / life, glide = 1f - (1f - u) * (1f - u) * (1f - u);
            float pop = age < Pop ? Mathf.Lerp(0.4f, Overshoot, age / Pop) : Mathf.Lerp(Overshoot, 1f, (age - Pop) / Settle);
            e.style.opacity = 1f - Mathf.InverseLerp(FadeFrom, 1f, u);
            e.style.translate = new Translate(at.x + drift * glide, at.y - rise * glide);
            e.style.scale = new Scale(Vector2.one * (pop * size));
        }
    }
}
