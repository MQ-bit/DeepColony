using System;

namespace DeepColony.Core
{
    // 본부 연구. 사는 즉시 적용되고 단계 상한이 없다
    public partial class GameSession
    {
        public static string NameOf(Research r) => r switch
        {
            Research.Mining => "채굴량",
            Research.Turret => "포탑 피해",
            Research.Mech => "메카 체력·피해",
            _ => "본부·시설 내구도"
        };

        public int LevelOf(Research r) => State.research[(int)r];
        public float BonusOf(Research r) => 1f + Config.researchStep * LevelOf(r);
        public float CostOf(Research r) => (float)Math.Round(Config.researchCost * Math.Pow(Config.researchCostMul, LevelOf(r)));
        public int CrystalsOf(Research r) => Math.Max(0, LevelOf(r) + 1 - Config.researchFreeLevels) * Config.researchCrystalStep;

        public string BuyResearch(Research r)
        {
            if (Over) return "게임이 끝났습니다";
            if (!HasHq) return "본부가 부서졌습니다";
            float cost = CostOf(r);
            int crystals = CrystalsOf(r);
            if (State.ore < cost) return $"광물 {Math.Ceiling(cost - State.ore)} 부족";
            if (State.crystals < crystals) return $"결정 {crystals - State.crystals}개 부족";
            State.ore -= cost;
            State.crystals -= crystals;
            float hqBefore = HqMaxHp;
            State.research[(int)r]++;
            // 늘어난 최대치만큼 지금 체력도 채워 준다
            if (!State.hqLost) State.hp += HqMaxHp - hqBefore;
            foreach (var m in State.mechs)
            {
                float max = MaxHpOf(m.type);
                m.hp += max - m.maxHp;
                m.maxHp = max;
            }
            Notices.Add($"{NameOf(r)} 연구 {LevelOf(r)}단계 완료");
            return null;
        }

        // 1.2배 같은 소수 오차가 체력 표시를 1 올리지 않도록 반올림한다
        public float HqMaxHp => (float)Math.Round(Config.hq.hp * BonusOf(Research.Armor));
        public float MaxHpOf(Miner m) => (float)Math.Round(Config.Of(m).hp * BonusOf(Research.Armor));
        public float MaxHpOf(Building b) => (float)Math.Round(Config.Of(b.type).hp * BonusOf(Research.Armor));
        public float MaxHpOf(MechType t) => (float)Math.Round(Config.mechs[(int)t].hp * BonusOf(Research.Mech));

        public float GunDps(int level) => (level > 1 ? Config.Of(BuildingType.Gun).upgradeDps : Config.Of(BuildingType.Gun).dps) * BonusOf(Research.Turret);
        public float HqCannonDps => Config.hq.dps * BonusOf(Research.Turret);
        public float EmergencyDamage => Config.emergencyDamage * BonusOf(Research.Turret);
    }
}
