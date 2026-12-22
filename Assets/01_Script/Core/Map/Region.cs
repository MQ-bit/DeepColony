using System;

namespace DeepColony.Core
{
    [Serializable]
    public class Region
    {
        public int x, y;
        public int tier;
        public bool claimed;
    }
}
