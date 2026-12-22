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
        public int targetBlock = -1;
        public int damage;
    }
}
