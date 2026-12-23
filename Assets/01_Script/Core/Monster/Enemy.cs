using System;

namespace DeepColony.Core
{
    public enum MonsterType { Nibbler, Spitter, Stomper, Flapper }

    [Serializable]
    public class Enemy
    {
        public int id;
        public MonsterType type;
        public int dir;
        public float x, z;
        public float hp;
        public float maxHp;
        public float speed;
        /// <summary>지난 틱에 움직인 속도. 박격포가 앞질러 쏘는 데 쓴다.</summary>
        public float vx, vz;
        public int targetBlock = -1;
        public int damage;
        /// <summary>집결을 마치고 달려드는 중. waited는 집결지에서 기다린 초.</summary>
        public bool charging;
        public float waited;
        /// <summary>함께 돌격하려고 무리의 가장 느린 몬스터에 맞춘 속도 비율.</summary>
        public float pace = 1f;
        /// <summary>범위 피해를 맞아 길 폭만큼 벌어져 걷는다.</summary>
        public bool scattered;
        /// <summary>글라이더가 끊으러 가는 전력 시설.</summary>
        public Building prey;
        /// <summary>나올 때의 무리 단계. 전투가 길어지면 앞 침공의 적과 섞이므로 적마다 갖는다.</summary>
        public int stage;
        public bool elite;
    }
}
