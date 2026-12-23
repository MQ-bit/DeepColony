using System;

namespace DeepColony.Core
{
    /// <summary>건물 한 종류의 수치. 그 건물에 없는 능력은 0이다.</summary>
    [Serializable]
    public class BuildingStats
    {
        public float ore;
        /// <summary>쓰는 전력.</summary>
        public int power;
        public float hp;
        /// <summary>짓는 시간(초). 강화에도 같은 시간이 든다.</summary>
        public float buildTime;

        public float upgradeOre;
        public int upgradeCrystal;
        /// <summary>강화하면 더 쓰는 전력.</summary>
        public int upgradePower;

        /// <summary>전력을 나눠 주는 반경. 건물이 원 안에 완전히 들어가야 켜진다.</summary>
        public float powerRange;
        /// <summary>능력이 닿는 거리. 기관포 사거리, 레이더 탐지, 메카 공장 수리에 쓴다.</summary>
        public float range;

        public float dps;
        public float upgradeDps;
        /// <summary>박격포탄이 터지는 반경. 0이면 한 마리만 맞힌다.</summary>
        public float splash;
        /// <summary>한 발을 쏘고 다음 발까지 걸리는 초. 한 발의 피해는 dps에 이 값을 곱한 것이다.</summary>
        public float reload;
        /// <summary>이보다 가까운 적은 겨누지 못한다.</summary>
        public float minRange;
        /// <summary>레이저포가 모아 두는 전력. 저장소와 따로 쌓이고 쏘는 데만 쓴다.</summary>
        public float chargeCapacity;
        /// <summary>쏘는 동안 1초에 쓰는 충전.</summary>
        public float chargeUse;
        public int solarDay;
        public int solarNight;
        public float batteryCapacity;
        public int batteryOutput;
        /// <summary>하나마다 남은 진동에서 이 비율을 줄인다. 아무리 많이 지어도 0이 되지 않는다.</summary>
        public float noiseCut;
        /// <summary>경보에 더하는 시간(초). 여러 개여도 한 번만 더한다. 쌓이면 경보 단계만 끝없이 늘릴 수 있다.</summary>
        public float alarmBonus;
        /// <summary>가까운 메카를 1초에 고치는 체력.</summary>
        public float repairHps;
        /// <summary>늘려 주는 인구(작업 로봇과 메카에 탄 로봇) 상한.</summary>
        public int crewCap;
        /// <summary>결정 하나를 만드는 데 쓰는 광물.</summary>
        public float crystalOre;
        /// <summary>결정 하나를 만드는 시간(초). 강화하면 절반이 된다.</summary>
        public float crystalInterval;
    }
}
