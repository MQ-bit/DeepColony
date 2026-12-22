using System;

namespace DeepColony.Core
{
    /// <summary>메카 한 종류의 수치.</summary>
    [Serializable]
    public class MechStats
    {
        public float ore;
        public int crystal;
        /// <summary>태우는 작업 로봇 수.</summary>
        public int crew;
        public int power;
        public float buildTime;
        public float hp;
        public float dps;
        public float range;
        /// <summary>맞은 적 둘레로 피해가 퍼지는 반경. 0이면 한 마리만 맞는다.</summary>
        public float splash;
        /// <summary>이 거리 안의 적을 붙잡아 세운다. 0이면 붙잡지 않는다.</summary>
        public float block;
        /// <summary>모든 메카가 같아야 함께 걷는 동안 대형이 유지된다.</summary>
        public float speed;
        /// <summary>몸통 반지름. 시설과 다른 메카에서 이만큼 떨어져 선다. 칸 폭의 절반(1.25)보다 작아야 한다.</summary>
        public float radius;
    }
}
