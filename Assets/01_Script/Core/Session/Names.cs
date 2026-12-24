namespace DeepColony.Core
{
    /// <summary>화면에 보이는 이름. 프리팹과 스펙 에셋은 enum 이름을 그대로 쓴다.</summary>
    public static class Names
    {
        public static string Of(BuildingType type) => type switch
        {
            BuildingType.Gun => "기관포",
            BuildingType.Mortar => "박격포",
            BuildingType.Laser => "레이저포",
            BuildingType.Solar => "태양광 패널",
            BuildingType.Battery => "전력 저장소",
            BuildingType.Relay => "전력 중계기",
            BuildingType.Cooler => "진동 흡수기",
            BuildingType.Radar => "레이더 탑",
            BuildingType.RepairBay => "메카 공장",
            BuildingType.Depot => "결정 정제소",
            BuildingType.Hq => "추가 본부",
            _ => "격납고"
        };

        public static string Of(MechType type) => type switch
        {
            MechType.Bastion => "가디언",
            MechType.Cinder => "인페르노",
            _ => "레인저"
        };

        public static string Of(MonsterType type) => type switch
        {
            MonsterType.Spitter => "스피터",
            MonsterType.Stomper => "브루트",
            MonsterType.Flapper => "글라이더",
            _ => "러너"
        };

        public static string Of(Research r) => r switch
        {
            Research.Mining => "채굴량",
            Research.Turret => "모든 포탑 피해",
            Research.Mech => "메카 체력, 피해",
            Research.Armor => "본부, 시설 내구도",
            Research.Work => "엔지니어 강화",
            Research.Solar => "태양광 발전량",
            Research.Barrage => "궤도 폭격 피해",
            _ => "방어 보상"
        };
    }
}
