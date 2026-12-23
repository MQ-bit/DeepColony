using System;

namespace DeepColony.Core
{
    /// <summary>날아가는 박격포탄. x, z는 떨어질 자리다.</summary>
    [Serializable]
    public class Shell
    {
        public Building from;
        public float x, z;
        public float left;
    }
}
