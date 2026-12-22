using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    /// <summary>본부의 스펙 에셋. Play 중에 고친 값도 바로 적용되고 Play를 멈춰도 남는다.</summary>
    [CreateAssetMenu(menuName = "DeepColony/HQ Spec")]
    public sealed class HqSpec : ScriptableObject
    {
        public HqStats stats = new HqStats();
    }
}
