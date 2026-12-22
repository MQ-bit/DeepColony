using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    /// <summary>채굴기 한 종류의 스펙 에셋. Play 중에 고친 값도 바로 적용되고 Play를 멈춰도 남는다.</summary>
    [CreateAssetMenu(menuName = "DeepColony/Miner Spec")]
    public sealed class MinerSpec : ScriptableObject
    {
        public MinerStats stats = new MinerStats();
    }
}
