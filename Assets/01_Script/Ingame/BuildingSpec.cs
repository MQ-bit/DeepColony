using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    /// <summary>건물 한 종류의 스펙 에셋. 그 건물에 없는 능력은 0으로 둔다. Play 중에 고친 값도 바로 적용되고 Play를 멈춰도 남는다.</summary>
    [CreateAssetMenu(menuName = "DeepColony/Building Spec")]
    public sealed class BuildingSpec : ScriptableObject
    {
        public BuildingType type;
        public BuildingStats stats = new BuildingStats();
    }
}
