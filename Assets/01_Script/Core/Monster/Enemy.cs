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
    }
}
