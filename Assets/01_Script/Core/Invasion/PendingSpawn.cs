using System;

namespace DeepColony.Core
{
    [Serializable]
    public class PendingSpawn
    {
        public MonsterType type;
        public int dir;
        public float offset;
        public float hp;
        public float at;
        public int stage;
        public bool elite;
    }
}
