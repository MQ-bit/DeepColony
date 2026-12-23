using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    public enum BuildingType { Gun, Solar, Cooler, Radar, RepairBay, Depot, LandingPad, Battery, Relay, Hq }

    [Serializable]
    public class Building
    {
        public int id;
        public int gx, gy;
        public BuildingType type;
        public int level = 1;
        /// <summary>몬스터에게 받은 피해. 전투가 아닐 때 회복한다.</summary>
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
        public bool builder;
        public float walk;
        public int order;

        public bool Built => build <= 1e-3f;
        public bool Active => Built && enabled && linked;
    }
}
