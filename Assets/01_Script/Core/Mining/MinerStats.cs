using System;

namespace DeepColony.Core
{
    /// <summary>채굴기 한 종류의 수치.</summary>
    [Serializable]
    public class MinerStats
    {
        public float ore;
        public int power;
        public float hp;
        public float buildTime;
        /// <summary>깊이 판 뒤 결정을 하나씩 얻는 간격(초).</summary>
        public float crystalInterval;

        // 깊이 파기
        public float upgradeOre;
        public int upgradePower;
        public float upgradeOutputMul;
        public float upgradeNoiseMul;
    }
}
