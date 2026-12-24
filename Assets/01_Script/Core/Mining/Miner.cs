using System;

namespace DeepColony.Core
{
    [Serializable]
    public class Miner
    {
        public int id;
        public int region, gx, gy;
        public int level = 1;
        /// <summary>몬스터에게 받은 피해. 전투가 아닐 때 회복한다.</summary>
        public float harm;
        /// <summary>제노 결정맥 위에 서 있다. 깊이 파면 결정을 빨리 캔다.</summary>
        public bool crystal;
        public bool onVein;
        public bool enabled;
        /// <summary>전력 영역 안에 있다. 매 틱 PowerGrid.LinkPower가 정한다.</summary>
        public bool linked;
        public float build;
        public float spent;
        public float crystalProgress;
        public float alarmActive;
        /// <summary>전력·인원 부족으로 꺼졌다. 여유가 생기면 저절로 다시 켜진다.</summary>
        public bool starved;
        /// <summary>건설을 맡은 작업 로봇이 있다. walk는 현장까지 남은 이동 시간.</summary>
        public bool builder;
        public float walk;
        /// <summary>건설·강화를 주문한 순서. 작업 로봇은 작은 값부터 맡는다.</summary>
        public int order;

        public bool Built => build <= 1e-3f;
        public bool Active => Built && enabled && linked;
    }
}
