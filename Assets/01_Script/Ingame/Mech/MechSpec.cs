using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    /// <summary>메카 한 종류의 스펙 에셋. Play 중에 고친 값도 바로 적용되고 Play를 멈춰도 남는다.</summary>
    [CreateAssetMenu(menuName = "DeepColony/Mech Spec")]
    public sealed class MechSpec : ScriptableObject
    {
        public MechType type;
        public MechStats stats = new MechStats();
    }
}
