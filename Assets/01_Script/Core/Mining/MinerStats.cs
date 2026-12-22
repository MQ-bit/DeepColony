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
        /// <summary>결정을 하나씩 얻는 간격(초). 일반 채굴기는 깊이 판 뒤부터 얻는다.</summary>
        public float crystalInterval;

        // 깊이 파기. 결정 채굴기는 할 수 없다
        public float upgradeOre;
        public int upgradePower;
        public float upgradeOutputMul;
        public float upgradeNoiseMul;
        /// <summary>깊이 파면 같은 땅에서 이만큼 더 얻는다.</summary>
        public float upgradeYieldMul;
    }
}
