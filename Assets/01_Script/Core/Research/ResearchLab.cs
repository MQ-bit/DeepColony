using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    // 본부 연구와, 연구가 곱해진 체력·피해. 사는 즉시 적용되고 단계 상한이 없다
    public class ResearchLab
    {
        readonly GameConfig config;
        readonly GameState state;
        readonly List<string> notices;

        internal ResearchLab(GameConfig config, GameState state, List<string> notices)
        {
            this.config = config;
            this.state = state;
            this.notices = notices;
        }

        public int LevelOf(Research r) => state.research[(int)r];
        public float BonusOf(Research r) => 1f + config.researchStep * LevelOf(r);
        public float CostOf(Research r) => (float)Math.Round(config.researchCost * Math.Pow(config.researchCostMul, LevelOf(r)));
        public int CrystalsOf(Research r) => Math.Max(0, LevelOf(r) + 1 - config.researchFreeLevels) * config.researchCrystalStep;

        public string BuyResearch(Research r)
        {
            if (state.Over) return "게임이 끝났습니다";
            if (!state.HasHq) return "본부가 부서졌습니다";
            float cost = CostOf(r);
            int crystals = CrystalsOf(r);
            if (state.ore < cost) return $"광물 {Math.Ceiling(cost - state.ore)} 부족";
            if (state.crystals < crystals) return $"결정 {crystals - state.crystals}개 부족";
            state.ore -= cost;
            state.crystals -= crystals;
            float hqBefore = HqMaxHp;
            state.research[(int)r]++;
            // 늘어난 최대치만큼 지금 체력도 채워 준다
            if (!state.hqLost) state.hp += HqMaxHp - hqBefore;
            foreach (var m in state.mechs)
            {
                float max = MaxHpOf(m.type);
                m.hp += max - m.maxHp;
                m.maxHp = max;
            }
            notices.Add($"{Names.Of(r)} 연구 {LevelOf(r)}단계 완료");
            return null;
        }

        // 1.2배 같은 소수 오차가 체력 표시를 1 올리지 않도록 반올림한다
        public float HqMaxHp => (float)Math.Round(config.hq.hp * BonusOf(Research.Armor));
        public float MaxHpOf(Miner m) => (float)Math.Round(config.Of(m).hp * BonusOf(Research.Armor));
        public float MaxHpOf(Building b) => (float)Math.Round(config.Of(b.type).hp * BonusOf(Research.Armor));
        public float MaxHpOf(MechType t) => (float)Math.Round(config.mechs[(int)t].hp * BonusOf(Research.Mech));

        public float GunDps(int level) => (level > 1 ? config.Of(BuildingType.Gun).upgradeDps : config.Of(BuildingType.Gun).dps) * BonusOf(Research.Turret);
        public float HqCannonDps => config.hq.dps * BonusOf(Research.Turret);
        public float EmergencyDamage => config.emergencyDamage * BonusOf(Research.Turret);
    }
}
