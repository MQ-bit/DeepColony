using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    public enum BuildingType { Gun, Solar, Cooler, Radar, RepairBay, Depot, LandingPad, Battery, Relay, Hq, Mortar, Laser }

    [Serializable]
    public class Building
    {
        public int id;
        public int gx, gy;
        public BuildingType type;
        public int level = 1;
        public const int DepotMaxLevel = 4;
        public int MaxLevel => type == BuildingType.Depot ? DepotMaxLevel : Construction.CanUpgrade(type) ? 2 : 1;
        public bool IsTower => type is BuildingType.Gun or BuildingType.Mortar or BuildingType.Laser;
        /// <summary>몬스터에게 받은 피해. 작업 로봇이 고친다.</summary>
        public float harm;
        public bool enabled;
        /// <summary>전력 영역 안에 있다. 매 틱 PowerGrid.LinkPower가 정한다.</summary>
        public bool linked;
        public float build;
        public float spent;
        /// <summary>전력 부족으로 꺼졌다. 여유가 생기면 저절로 다시 켜진다.</summary>
        public bool starved;
        /// <summary>생산 대기열. 맨 앞을 produce초째 만드는 중이다. 정제소는 대기열 없이 produce만 쓴다.</summary>
        public List<MechType> queue = new List<MechType>();
        public float produce;
        /// <summary>박격포가 다음 발을 쏠 때까지 남은 초.</summary>
        public float cooldown;
        /// <summary>레이저포에 모인 전력.</summary>
        public float charge;
        /// <summary>레이저포가 충전을 다 써서 다시 쏠 만큼 찰 때까지 쉬는 중이다.</summary>
        public bool drained;
        public bool builder;
        public float walk;
        public int order;

        public bool Built => build <= 1e-3f;
        public bool Active => Built && enabled && linked;
    }
}
