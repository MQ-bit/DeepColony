using System;

namespace DeepColony.Core
{
    /// <summary>본부의 수치.</summary>
    [Serializable]
    public class HqStats
    {
        public float hp;
        /// <summary>제 몫을 쓰고 남아 둘레에 나눠 주는 전력. 추가 본부도 하나마다 같은 양을 준다.</summary>
        public int power;
        public float powerRange;
        public float dps;
        public float range;
    }
}
