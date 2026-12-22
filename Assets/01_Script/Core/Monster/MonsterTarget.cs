namespace DeepColony.Core
{
    /// <summary>몬스터가 멈춰 서서 공격하는 대상과 그 중심. 셋 다 null이면 본부다.</summary>
    public struct MonsterTarget
    {
        public Mech mech;
        public Building building;
        public Miner miner;
        public float x, z;
    }
}
