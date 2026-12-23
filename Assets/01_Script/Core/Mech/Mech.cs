using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    public enum MechType { Kestrel, Bastion, Cinder }

    [Serializable]
    public class Mech
    {
        public int id;
        public MechType type;
        public float x, z;
        public float hp, maxHp;
        public bool enabled = true;
        public bool starved;
        /// <summary>이동 명령의 칸 경로(마지막은 목적지 칸)와 최종 지점.</summary>
        public List<int> path = new List<int>();
        public float tx, tz;
        public bool moving;
        /// <summary>지나가는 메카에게 자리를 비켜 준 상태. 돌아갈 자리는 tx, tz에 둔다.</summary>
        public bool displaced;
        /// <summary>공격 명령을 받은 적의 id(없으면 0)와, 마지막으로 길을 찾은 적의 칸.</summary>
        public int attackId;
        public int chaseCell;
        /// <summary>명령 없이 스스로 싸우는 중이면 자리에서 나가는 거리, 아니면 0. 끝나면 postX, postZ로 돌아간다.</summary>
        public float guard;
        public float postX, postZ;
        /// <summary>해체하러 메카 공장으로 가는 중.</summary>
        public bool dismantling;

        public bool Active => enabled && hp > 0f;
    }
}
